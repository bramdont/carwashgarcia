using System.Text.Json;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CarwashGarcia.Web.Services;

/// <summary>Solicitud pendiente con los datos de su factura, para la lista del administrador.</summary>
public record SolicitudPendiente(int Id, int FacturaId, int FacturaNumero, string Cliente, decimal Total, string Solicitante, DateTime FechaUtc)
{
    public string NumeroFormato => FacturaNumero.ToString("D8");
}

/// <summary>Datos de la casilla «Cancelar y descontar del pago siguiente»: las lavadas ya pagadas de la factura y si está marcada.</summary>
public record CasillaDescuento(List<FacturaLavada> Pagadas, bool Marcada);

/// <summary>
/// Cancelación de facturas (EP-06). El cajero solicita y el administrador aprueba o rechaza; el administrador también puede
/// cancelar directamente (RN-22). Una factura de un cierre pendiente o aprobado no se cancela (RF-56).
/// Cancelar y aprobar aplican exactamente los mismos efectos (HU-39 criterio 2).
/// Si alguna lavada de la factura ya se pagó al lavador, la cancelación se bloquea salvo que se marque «Cancelar y descontar
/// del pago siguiente»; con la casilla se crea un descuento pendiente por el valor de pago congelado de cada lavada pagada (HU-41).
/// </summary>
public class CancelacionService(AppDbContext db, TimeProvider clock)
{
    public const string SoloCajero = "Solo el cajero solicita cancelaciones; el administrador cancela directamente.";
    public const string SoloAdministrador = "Solo el administrador puede cancelar facturas o resolver solicitudes.";
    public const string SinPermisoSolicitar = "Su rol no puede solicitar cancelaciones.";
    public const string MotivoObligatorio = "El motivo de la cancelación es obligatorio.";
    public const string LavadasPagadas = "Esta factura tiene lavadas que ya se pagaron al lavador. Para cancelarla marque «Cancelar y descontar del pago siguiente»: el valor de esas lavadas se restará del próximo pago del lavador.";
    public const int MaxMotivo = 300;
    private const int MaxIntentos = 5;

    // ---------- Consulta ----------
    public Task<Cancelacion?> ObtenerCancelacionAsync(int facturaId) =>
        db.Cancelaciones.AsNoTracking().FirstOrDefaultAsync(c => c.FacturaId == facturaId);

    public Task<SolicitudCancelacion?> SolicitudPendienteAsync(int facturaId) =>
        db.SolicitudesCancelacion.AsNoTracking().FirstOrDefaultAsync(s => s.FacturaId == facturaId && s.Estado == EstadoSolicitud.Pendiente);

    /// <summary>Solicitudes pendientes, de la más antigua a la más reciente, para el administrador (HU-37 criterio 1).</summary>
    public async Task<List<SolicitudPendiente>> PendientesAsync() =>
        (await (from s in db.SolicitudesCancelacion.AsNoTracking()
                where s.Estado == EstadoSolicitud.Pendiente
                join f in db.Facturas.AsNoTracking() on s.FacturaId equals f.Id
                select new { s.Id, s.FacturaId, f.Numero, f.Cliente, f.Total, s.Solicitante, s.FechaUtc }).ToListAsync())
        .OrderBy(x => x.FechaUtc).ThenBy(x => x.Id)
        .Select(x => new SolicitudPendiente(x.Id, x.FacturaId, x.Numero, x.Cliente, x.Total, x.Solicitante, x.FechaUtc))
        .ToList();

    /// <summary>Lavadas de la factura que están en un pago vigente (ya se pagaron al lavador). Un pago revertido las libera.</summary>
    public Task<List<FacturaLavada>> LavadasPagadasAsync(int facturaId) =>
        db.FacturaLavadas.AsNoTracking()
            .Where(l => l.FacturaId == facturaId && db.PagoLavadorLavadas.Any(d => d.FacturaLavadaId == l.Id && d.Vigente))
            .OrderBy(l => l.Id).ToListAsync();

    public Task<int> ContarPendientesAsync() => db.SolicitudesCancelacion.CountAsync(s => s.Estado == EstadoSolicitud.Pendiente);

    // ---------- Solicitar (HU-37) ----------
    public Task<Resultado> SolicitarAsync(int facturaId, string actor, Rol rol, bool descontarPagadas = false) => ConReintentosAsync(async tx =>
    {
        var r = new Resultado();
        if (rol == Rol.Administrador) return r.Error("General", SoloCajero);
        if (rol != Rol.Cajero) return r.Error("General", SinPermisoSolicitar);

        var f = await db.Facturas.FirstOrDefaultAsync(x => x.Id == facturaId);
        if (f is null) return r.Error("General", "La factura no existe.");
        if (EstadoInvalido(f) is { } estado) return r.Error("General", estado);
        if (await BloqueoDeCierreAsync(f.AperturaId) is { } bloqueo) return r.Error("General", bloqueo); // CL-09
        if (!descontarPagadas && (await LavadasPagadasAsync(f.Id)).Count > 0) return r.Error("General", LavadasPagadas); // CL-11

        var ahora = clock.GetUtcNow().UtcDateTime;
        db.SolicitudesCancelacion.Add(new SolicitudCancelacion { FacturaId = f.Id, Solicitante = actor, FechaUtc = ahora, DescontarPagadas = descontarPagadas });
        f.Estado = EstadoFactura.CancelacionSolicitada; // HU-37 criterio 2
        db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Factura.SolicitarCancelacion", "Factura", f.Id.ToString(),
            Estado(EstadoFactura.Generada), Estado(EstadoFactura.CancelacionSolicitada)));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    // ---------- Aprobar o rechazar (HU-38) ----------
    /// <param name="descontarPagadas">
    /// La casilla «Cancelar y descontar del pago siguiente» tal como la dejó el administrador. Si es nulo vale lo que marcó el
    /// cajero al solicitar. Solo cuenta al aprobar.
    /// </param>
    public Task<Resultado> ResolverAsync(int solicitudId, bool aprobar, string? motivo, string actor, Rol rol, bool? descontarPagadas = null) => ConReintentosAsync(async tx =>
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return r.Error("General", SoloAdministrador);
        var texto = LimpiarMotivo(motivo, obligatorio: aprobar, r);
        if (!r.Ok) return r;

        var s = await db.SolicitudesCancelacion.FirstOrDefaultAsync(x => x.Id == solicitudId);
        if (s is null) return r.Error("General", "La solicitud no existe.");
        if (s.Estado != EstadoSolicitud.Pendiente) return r.Error("General", "La solicitud ya fue resuelta.");
        var f = await db.Facturas.Include(x => x.Productos).FirstAsync(x => x.Id == s.FacturaId);
        var ahora = clock.GetUtcNow().UtcDateTime;

        if (!aprobar)
        {
            s.Estado = EstadoSolicitud.Rechazada;
            s.ResueltaPor = actor;
            s.FechaResolucionUtc = ahora;
            s.Motivo = texto;
            f.Estado = EstadoFactura.Generada; // vuelve a Generada y sigue en su cierre (HU-37 criterio 3, CL-14)
            db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Factura.RechazarCancelacion", "Factura", f.Id.ToString(),
                Estado(EstadoFactura.CancelacionSolicitada), JsonSerializer.Serialize(new { estado = nameof(EstadoFactura.Generada), solicito = s.Solicitante, rechazo = actor, motivo = texto })));
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return r;
        }

        if (await BloqueoDeCierreAsync(f.AperturaId) is { } bloqueo) return r.Error("General", bloqueo); // la solicitud queda pendiente
        // Una lavada pudo pagarse después de la solicitud: sin la casilla la solicitud queda pendiente (CL-11).
        var pagadas = await LavadasPagadasAsync(f.Id);
        var descontar = descontarPagadas ?? s.DescontarPagadas;
        if (pagadas.Count > 0 && !descontar) return r.Error("General", LavadasPagadas);
        s.Estado = EstadoSolicitud.Aprobada;
        s.ResueltaPor = actor;
        s.FechaResolucionUtc = ahora;
        s.Motivo = texto;
        await AplicarCancelacionAsync(f, texto!, s.Solicitante, actor, ahora, descontar ? pagadas : []);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    // ---------- Cancelar directamente (HU-39) ----------
    public Task<Resultado> CancelarDirectamenteAsync(int facturaId, string? motivo, string actor, Rol rol, bool descontarPagadas = false) => ConReintentosAsync(async tx =>
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return r.Error("General", SoloAdministrador);
        var texto = LimpiarMotivo(motivo, obligatorio: true, r);
        if (!r.Ok) return r;

        var f = await db.Facturas.Include(x => x.Productos).FirstOrDefaultAsync(x => x.Id == facturaId);
        if (f is null) return r.Error("General", "La factura no existe.");
        if (f.Estado == EstadoFactura.CancelacionSolicitada)
            return r.Error("General", "Esta factura tiene una solicitud de cancelación pendiente: apruébela o recházela.");
        if (EstadoInvalido(f) is { } estado) return r.Error("General", estado);
        if (await BloqueoDeCierreAsync(f.AperturaId) is { } bloqueo) return r.Error("General", bloqueo);
        var pagadas = await LavadasPagadasAsync(f.Id);
        if (pagadas.Count > 0 && !descontarPagadas) return r.Error("General", LavadasPagadas); // CL-11

        await AplicarCancelacionAsync(f, texto!, solicitadaPor: null, actor, clock.GetUtcNow().UtcDateTime, descontarPagadas ? pagadas : []);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    // ---------- Efectos de la cancelación (HU-42) ----------
    /// <summary>
    /// Aplica todos los efectos de cancelar una factura. Debe llamarse dentro de una transacción y guardar después.
    /// Regresa los productos al almacén con un movimiento de entrada por cada uno, conserva la factura con su estado, motivo,
    /// solicitante y autorizador, y la deja fuera de los cierres y de los pendientes de pago (ver FacturaService.LavadasVigentes
    /// y FacturasDelCierre, que excluyen las facturas canceladas). Por cada lavada de <paramref name="lavadasADescontar"/> (las ya
    /// pagadas, cuando se marcó la casilla) crea un descuento pendiente al lavador por su valor de pago congelado (HU-41).
    /// Los pagos no escriben en facturas, así que dos administradores que cancelen y paguen exactamente a la vez no se serializan
    /// entre sí; la reversión del pago (HU-60) corrige un descuento que se hubiera perdido en ese caso.
    /// </summary>
    private async Task AplicarCancelacionAsync(Factura f, string motivo, string? solicitadaPor, string autorizador, DateTime ahora, IReadOnlyList<FacturaLavada> lavadasADescontar)
    {
        var ids = f.Productos.Select(p => p.ProductoId).Distinct().ToList();
        var productos = await db.Productos.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id); // con seguimiento
        foreach (var linea in f.Productos)
        {
            productos[linea.ProductoId].Existencias += linea.Cantidad; // RF-58, aunque el producto esté dado de baja
            db.Movimientos.Add(new MovimientoInventario
            {
                ProductoId = linea.ProductoId, Tipo = TipoMovimiento.Entrada, Cantidad = linea.Cantidad,
                Motivo = $"Cancelación factura {f.NumeroFormato}", Origen = OrigenMovimiento.Cancelacion, FacturaId = f.Id,
                Usuario = autorizador, FechaUtc = ahora,
            });
        }

        foreach (var lavada in lavadasADescontar) db.DescuentosPendientes.Add(DescuentoPendiente.PorCancelacion(lavada, ahora));

        var anterior = f.Estado;
        f.Estado = EstadoFactura.Cancelada;
        db.Cancelaciones.Add(new Cancelacion { FacturaId = f.Id, Motivo = motivo, SolicitadaPor = solicitadaPor, AutorizadaPor = autorizador, FechaUtc = ahora });
        db.AuditLogs.Add(AuditLog.Nuevo(ahora, autorizador, "Factura.Cancelar", "Factura", f.Id.ToString(), Estado(anterior),
            JsonSerializer.Serialize(new
            {
                estado = nameof(EstadoFactura.Cancelada), numero = f.NumeroFormato, motivo, solicito = solicitadaPor, autorizo = autorizador,
                descuentos = lavadasADescontar.Select(l => new { lavada = l.Id, lavador = l.LavadorId, monto = l.ValorPago }),
            })));
    }

    // ---------- Soporte ----------
    private static string Estado(EstadoFactura e) => JsonSerializer.Serialize(new { estado = e.ToString() });

    private static string? EstadoInvalido(Factura f) => f.Estado switch
    {
        EstadoFactura.Generada => null,
        EstadoFactura.CancelacionSolicitada => "Esta factura ya tiene una solicitud de cancelación pendiente.",
        _ => "Esta factura ya está cancelada.",
    };

    private static string? LimpiarMotivo(string? motivo, bool obligatorio, Resultado r)
    {
        var t = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        if (t is null && obligatorio) r.Error("Motivo", MotivoObligatorio);
        else if (t?.Length > MaxMotivo) r.Error("Motivo", $"El motivo no puede pasar de {MaxMotivo} caracteres.");
        return t;
    }

    /// <summary>
    /// No se cancela una factura de una apertura con cierre pendiente de aprobación o ya aprobado (RF-56, CL-09).
    /// Cuando el cierre se rechaza la apertura deja de estar en esos estados y la factura queda libre (CL-10).
    /// </summary>
    private async Task<string?> BloqueoDeCierreAsync(int aperturaId)
    {
        // Con el bloqueo, si alguien envía el cierre a la vez, uno espera al otro: el cierre no suma una factura que se está cancelando.
        await FacturaService.EsperarFacturasEnCursoAsync(db);
        var estado = await db.Aperturas.AsNoTracking().Where(a => a.Id == aperturaId).Select(a => a.Estado).FirstAsync();
        return estado switch
        {
            EstadoApertura.CierreEnviado => "La factura pertenece a un cierre de caja pendiente de aprobación y no se puede cancelar.",
            EstadoApertura.Cerrada => "La factura pertenece a un cierre de caja ya aprobado y no se puede cancelar.",
            _ => null,
        };
    }

    /// <summary>
    /// Ejecuta la operación en una transacción. Reintenta si otro usuario movió las mismas existencias; si dos resuelven lo
    /// mismo a la vez, gana uno solo.
    /// </summary>
    private async Task<Resultado> ConReintentosAsync(Func<IDbContextTransaction, Task<Resultado>> operacion)
    {
        for (var intento = 1; ; intento++)
        {
            db.ChangeTracker.Clear();
            try { return await db.EnTransaccionAsync(operacion); }
            catch (DbUpdateConcurrencyException) when (intento < MaxIntentos) { await BaseDatos.EsperarReintentoAsync(intento); }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                return new Resultado().Error("General", "La factura cambió mientras se procesaba la operación. Recargue la página y revise su estado.");
            }
        }
    }
}
