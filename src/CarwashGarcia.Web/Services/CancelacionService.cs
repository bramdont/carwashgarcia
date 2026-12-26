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
/// <param name="DeLaUnida">Número de la factura unida a la que pertenecen, si no son de la que se cancela (HU-106).</param>
public record CasillaDescuento(List<FacturaLavada> Pagadas, bool Marcada, string? DeLaUnida = null);

/// <summary>Datos de la casilla «Cancelar también la factura unida» (HU-106): las unidas que siguen vigentes y si está marcada.</summary>
public record CasillaUnidas(List<Factura> Unidas, bool Marcada, bool ResuelveSolicitud = false);

/// <summary>
/// Cancelación de facturas (EP-06). El cajero solicita y el administrador aprueba o rechaza; el administrador también puede
/// cancelar directamente (RN-22). Una factura de un cierre pendiente o aprobado no se cancela (RF-56).
/// Cancelar y aprobar aplican exactamente los mismos efectos (HU-39 criterio 2).
/// Si alguna lavada de la factura ya se pagó al lavador, la cancelación se bloquea salvo que se marque «Cancelar y descontar
/// del pago siguiente»; con la casilla se crea un descuento pendiente por el valor de pago congelado de cada lavada pagada (HU-41).
/// Las facturas unidas (HU-106) se cancelan cada una por su lado; con «Cancelar también la factura unida» se cancelan todas las del
/// grupo en la misma transacción: si una no se puede, no se cancela ninguna (RN-66).
/// </summary>
public class CancelacionService(AppDbContext db, TimeProvider clock)
{
    public const string SoloCajero = "Solo el cajero solicita cancelaciones; el administrador cancela directamente.";
    public const string SoloAdministrador = "Solo el administrador puede cancelar facturas o resolver solicitudes.";
    public const string SinPermisoSolicitar = "Su rol no puede solicitar cancelaciones.";
    public const string MotivoObligatorio = "El motivo de la cancelación es obligatorio.";
    public const string LavadasPagadas = "Esta factura tiene lavadas que ya se pagaron al lavador. Para cancelarla marque «Cancelar y descontar del pago siguiente»: el valor de esas lavadas se restará del próximo pago del lavador.";
    public static string ConCobros(DeudaFactura d, bool unida) =>
        $"{(unida ? "La factura unida" : "La factura")} {d.NumeroFormato} es a crédito y tiene {Dinero.Formato(d.Cobrado)} cobrados: el administrador debe revertir esos cobros antes de cancelarla.";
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
    public Task<Resultado> SolicitarAsync(int facturaId, string actor, Rol rol, bool descontarPagadas = false, bool incluirUnidas = false) => ConReintentosAsync(async tx =>
    {
        var r = new Resultado();
        if (rol == Rol.Administrador) return r.Error("General", SoloCajero);
        if (rol != Rol.Cajero) return r.Error("General", SinPermisoSolicitar);

        var f = await db.Facturas.FirstOrDefaultAsync(x => x.Id == facturaId);
        if (f is null) return r.Error("General", "La factura no existe.");
        if (EstadoInvalido(f) is { } estado) return r.Error("General", estado);
        if (await BloqueoDeCierreAsync(f.AperturaId) is { } bloqueo) return r.Error("General", bloqueo); // CL-09
        List<Factura> facturas = [f, .. incluirUnidas ? await UnidasVigentesAsync(f) : []];
        if (facturas.Find(x => x.Estado == EstadoFactura.CancelacionSolicitada) is { } solicitada) return r.Error("General", UnidaConSolicitud(solicitada));
        if (await CobrosVigentesAsync(facturas, f) is { } cobros) return r.Error("General", cobros);
        foreach (var x in facturas)
            if (!descontarPagadas && (await LavadasPagadasAsync(x.Id)).Count > 0) return r.Error("General", LavadasPagadasDe(x, f)); // CL-11

        var ahora = clock.GetUtcNow().UtcDateTime;
        foreach (var x in facturas)
        {
            db.SolicitudesCancelacion.Add(new SolicitudCancelacion
            {
                FacturaId = x.Id, Solicitante = actor, FechaUtc = ahora, DescontarPagadas = descontarPagadas, IncluirUnidas = facturas.Count > 1,
            });
            x.Estado = EstadoFactura.CancelacionSolicitada; // HU-37 criterio 2
            db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Factura.SolicitarCancelacion", "Factura", x.Id.ToString(),
                Estado(EstadoFactura.Generada), Estado(EstadoFactura.CancelacionSolicitada)));
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    // ---------- Aprobar o rechazar (HU-38) ----------
    /// <param name="descontarPagadas">
    /// La casilla «Cancelar y descontar del pago siguiente» tal como la dejó el administrador. Si es nulo vale lo que marcó el
    /// cajero al solicitar. Solo cuenta al aprobar.
    /// </param>
    /// <param name="incluirUnidas">
    /// La casilla de las facturas unidas (HU-106); si es nulo vale lo que marcó el cajero. Al aprobar se cancelan todas juntas, tengan o
    /// no su propia solicitud; al rechazar, se rechazan también las solicitudes que se hicieron junto con esta.
    /// </param>
    public Task<Resultado> ResolverAsync(int solicitudId, bool aprobar, string? motivo, string actor, Rol rol, bool? descontarPagadas = null, bool? incluirUnidas = null) => ConReintentosAsync(async tx =>
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return r.Error("General", SoloAdministrador);
        var texto = LimpiarMotivo(motivo, obligatorio: aprobar, r);
        if (!r.Ok) return r;

        var s = await db.SolicitudesCancelacion.FirstOrDefaultAsync(x => x.Id == solicitudId);
        if (s is null) return r.Error("General", "La solicitud no existe.");
        if (s.Estado != EstadoSolicitud.Pendiente) return r.Error("General", "La solicitud ya fue resuelta.");
        var f = await db.Facturas.Include(x => x.Productos).FirstAsync(x => x.Id == s.FacturaId);
        var juntas = incluirUnidas ?? s.IncluirUnidas;
        var ahora = clock.GetUtcNow().UtcDateTime;

        if (!aprobar)
        {
            var unidas = juntas ? await UnidasVigentesAsync(f) : [];
            var deLasUnidas = await SolicitudesPendientesDeAsync(unidas);
            foreach (var (x, sol) in new[] { (f, s) }.Concat(unidas.Join(deLasUnidas.Where(q => q.IncluirUnidas), u => u.Id, q => q.FacturaId, (u, q) => (u, q))))
            {
                sol.Estado = EstadoSolicitud.Rechazada;
                sol.ResueltaPor = actor;
                sol.FechaResolucionUtc = ahora;
                sol.Motivo = texto;
                x.Estado = EstadoFactura.Generada; // vuelve a Generada y sigue en su cierre (HU-37 criterio 3, CL-14)
                db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Factura.RechazarCancelacion", "Factura", x.Id.ToString(),
                    Estado(EstadoFactura.CancelacionSolicitada), JsonSerializer.Serialize(new { estado = nameof(EstadoFactura.Generada), solicito = sol.Solicitante, rechazo = actor, motivo = texto })));
            }
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return r;
        }

        if (await BloqueoDeCierreAsync(f.AperturaId) is { } bloqueo) return r.Error("General", bloqueo); // la solicitud queda pendiente
        List<Factura> facturas = [f, .. juntas ? await UnidasVigentesAsync(f) : []];
        if (await CobrosVigentesAsync(facturas, f) is { } cobros) return r.Error("General", cobros); // la solicitud queda pendiente
        var solicitudes = await SolicitudesPendientesDeAsync(facturas);
        var descontar = descontarPagadas ?? s.DescontarPagadas;
        foreach (var x in facturas)
        {
            // Una lavada pudo pagarse después de la solicitud: sin la casilla la solicitud queda pendiente (CL-11).
            var pagadas = await LavadasPagadasAsync(x.Id);
            if (pagadas.Count > 0 && !descontar) return r.Error("General", LavadasPagadasDe(x, f));
            var solicitud = solicitudes.Find(q => q.FacturaId == x.Id);
            if (solicitud is not null)
            {
                solicitud.Estado = EstadoSolicitud.Aprobada;
                solicitud.ResueltaPor = actor;
                solicitud.FechaResolucionUtc = ahora;
                solicitud.Motivo = texto;
            }
            await AplicarCancelacionAsync(x, texto!, solicitud?.Solicitante, actor, ahora, pagadas);
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    // ---------- Cancelar directamente (HU-39) ----------
    public Task<Resultado> CancelarDirectamenteAsync(int facturaId, string? motivo, string actor, Rol rol, bool descontarPagadas = false, bool incluirUnidas = false) => ConReintentosAsync(async tx =>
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
        List<Factura> facturas = [f, .. incluirUnidas ? await UnidasVigentesAsync(f) : []];
        if (facturas.Find(x => x.Estado == EstadoFactura.CancelacionSolicitada) is { } solicitada) return r.Error("General", UnidaConSolicitud(solicitada));
        if (await CobrosVigentesAsync(facturas, f) is { } cobros) return r.Error("General", cobros);

        var ahora = clock.GetUtcNow().UtcDateTime;
        foreach (var x in facturas)
        {
            var pagadas = await LavadasPagadasAsync(x.Id);
            if (pagadas.Count > 0 && !descontarPagadas) return r.Error("General", LavadasPagadasDe(x, f)); // CL-11: no se guarda nada, tampoco lo de las demás
            await AplicarCancelacionAsync(x, texto!, solicitadaPor: null, actor, ahora, pagadas);
        }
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

    // ---------- Facturas unidas (HU-106) ----------
    /// <summary>
    /// Las demás facturas del grupo que no están canceladas, con seguimiento. Dentro de una transacción debe llamarse con el bloqueo ya
    /// tomado (BloqueoDeCierreAsync): así ve también unos productos que se estuvieran agregando a la vez.
    /// </summary>
    private Task<List<Factura>> UnidasVigentesAsync(Factura f)
    {
        var primera = f.FacturaOrigenId ?? f.Id;
        return db.Facturas.Include(x => x.Productos)
            .Where(x => x.Id != f.Id && (x.Id == primera || x.FacturaOrigenId == primera) && x.Estado != EstadoFactura.Cancelada)
            .OrderBy(x => x.Numero).ToListAsync();
    }

    private Task<List<SolicitudCancelacion>> SolicitudesPendientesDeAsync(List<Factura> facturas)
    {
        var ids = facturas.Select(f => f.Id).ToList();
        return db.SolicitudesCancelacion.Where(s => ids.Contains(s.FacturaId) && s.Estado == EstadoSolicitud.Pendiente).ToListAsync();
    }

    /// <summary>
    /// Una factura a crédito con cobros vigentes no se cancela: el dinero del cliente quedaría sin factura (RN-71). Se comprueba con el
    /// bloqueo tomado (BloqueoDeCierreAsync), así que un cobro simultáneo ya terminó o va a encontrarla cancelada.
    /// </summary>
    private async Task<string?> CobrosVigentesAsync(List<Factura> facturas, Factura elegida)
    {
        var deudas = await CobroService.DeFacturasAsync(db, facturas.Select(x => x.Id).ToList());
        return deudas.Values.OrderBy(d => d.FacturaId != elegida.Id).FirstOrDefault(d => d.Cobrado > 0) is { } d ? ConCobros(d, d.FacturaId != elegida.Id) : null;
    }

    private static string LavadasPagadasDe(Factura f, Factura elegida) =>
        f.Id == elegida.Id ? LavadasPagadas : LavadasPagadas.Replace("Esta factura tiene", $"La factura unida {f.NumeroFormato} tiene").Replace("Para cancelarla", "Para cancelarlas juntas");

    private static string UnidaConSolicitud(Factura f) =>
        $"La factura unida {f.NumeroFormato} tiene una solicitud de cancelación pendiente: resuélvala antes o cancele solo esta.";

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
