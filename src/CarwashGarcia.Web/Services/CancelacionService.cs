using System.Text.Json;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

/// <summary>Solicitud pendiente con los datos de su factura, para la lista del administrador.</summary>
public record SolicitudPendiente(int Id, int FacturaId, int FacturaNumero, string Cliente, decimal Total, string Solicitante, DateTime FechaUtc)
{
    public string NumeroFormato => FacturaNumero.ToString("D8");
}

/// <summary>
/// Cancelación de facturas (EP-06). El cajero solicita y el administrador aprueba o rechaza; el administrador también puede
/// cancelar directamente (RN-22). Una factura de un cierre pendiente o aprobado no se cancela (RF-56).
/// Cancelar y aprobar aplican exactamente los mismos efectos (HU-39 criterio 2).
/// </summary>
public class CancelacionService(AppDbContext db, TimeProvider clock)
{
    public const string SoloCajero = "Solo el cajero solicita cancelaciones; el administrador cancela directamente.";
    public const string SoloAdministrador = "Solo el administrador puede cancelar facturas o resolver solicitudes.";
    public const string SinPermisoSolicitar = "Su rol no puede solicitar cancelaciones.";
    public const string MotivoObligatorio = "El motivo de la cancelación es obligatorio.";
    public const int MaxMotivo = 300;
    private const int MaxIntentos = 3;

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

    public Task<int> ContarPendientesAsync() => db.SolicitudesCancelacion.CountAsync(s => s.Estado == EstadoSolicitud.Pendiente);

    // ---------- Solicitar (HU-37) ----------
    public Task<Resultado> SolicitarAsync(int facturaId, string actor, Rol rol) => ConReintentosAsync(async () =>
    {
        var r = new Resultado();
        if (rol == Rol.Administrador) return r.Error("General", SoloCajero);
        if (rol != Rol.Cajero) return r.Error("General", SinPermisoSolicitar);

        await using var tx = await db.Database.BeginTransactionAsync();
        var f = await db.Facturas.FirstOrDefaultAsync(x => x.Id == facturaId);
        if (f is null) return r.Error("General", "La factura no existe.");
        if (EstadoInvalido(f) is { } estado) return r.Error("General", estado);
        if (await BloqueoDeCierreAsync(f.AperturaId) is { } bloqueo) return r.Error("General", bloqueo); // CL-09

        var ahora = clock.GetUtcNow().UtcDateTime;
        db.SolicitudesCancelacion.Add(new SolicitudCancelacion { FacturaId = f.Id, Solicitante = actor, FechaUtc = ahora });
        f.Estado = EstadoFactura.CancelacionSolicitada; // HU-37 criterio 2
        db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Factura.SolicitarCancelacion", "Factura", f.Id.ToString(),
            Estado(EstadoFactura.Generada), Estado(EstadoFactura.CancelacionSolicitada)));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    // ---------- Aprobar o rechazar (HU-38) ----------
    public Task<Resultado> ResolverAsync(int solicitudId, bool aprobar, string? motivo, string actor, Rol rol) => ConReintentosAsync(async () =>
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return r.Error("General", SoloAdministrador);
        var texto = LimpiarMotivo(motivo, obligatorio: aprobar, r);
        if (!r.Ok) return r;

        await using var tx = await db.Database.BeginTransactionAsync();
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
        s.Estado = EstadoSolicitud.Aprobada;
        s.ResueltaPor = actor;
        s.FechaResolucionUtc = ahora;
        s.Motivo = texto;
        await AplicarCancelacionAsync(f, texto!, s.Solicitante, actor, ahora);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    // ---------- Cancelar directamente (HU-39) ----------
    public Task<Resultado> CancelarDirectamenteAsync(int facturaId, string? motivo, string actor, Rol rol) => ConReintentosAsync(async () =>
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return r.Error("General", SoloAdministrador);
        var texto = LimpiarMotivo(motivo, obligatorio: true, r);
        if (!r.Ok) return r;

        await using var tx = await db.Database.BeginTransactionAsync();
        var f = await db.Facturas.Include(x => x.Productos).FirstOrDefaultAsync(x => x.Id == facturaId);
        if (f is null) return r.Error("General", "La factura no existe.");
        if (f.Estado == EstadoFactura.CancelacionSolicitada)
            return r.Error("General", "Esta factura tiene una solicitud de cancelación pendiente: apruébela o recházela.");
        if (EstadoInvalido(f) is { } estado) return r.Error("General", estado);
        if (await BloqueoDeCierreAsync(f.AperturaId) is { } bloqueo) return r.Error("General", bloqueo);

        await AplicarCancelacionAsync(f, texto!, solicitadaPor: null, actor, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    // ---------- Efectos de la cancelación (HU-42) ----------
    /// <summary>
    /// Aplica todos los efectos de cancelar una factura. Debe llamarse dentro de una transacción y guardar después.
    /// Regresa los productos al almacén con un movimiento de entrada por cada uno, conserva la factura con su estado, motivo,
    /// solicitante y autorizador, y la deja fuera de los cierres y de los pendientes de pago (ver FacturaService.LavadasVigentes
    /// y FacturasDelCierre, que excluyen las facturas canceladas).
    /// </summary>
    private async Task AplicarCancelacionAsync(Factura f, string motivo, string? solicitadaPor, string autorizador, DateTime ahora)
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

        var anterior = f.Estado;
        f.Estado = EstadoFactura.Cancelada;
        db.Cancelaciones.Add(new Cancelacion { FacturaId = f.Id, Motivo = motivo, SolicitadaPor = solicitadaPor, AutorizadaPor = autorizador, FechaUtc = ahora });
        db.AuditLogs.Add(AuditLog.Nuevo(ahora, autorizador, "Factura.Cancelar", "Factura", f.Id.ToString(), Estado(anterior),
            JsonSerializer.Serialize(new { estado = nameof(EstadoFactura.Cancelada), numero = f.NumeroFormato, motivo, solicito = solicitadaPor, autorizo = autorizador })));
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
        var estado = await db.Aperturas.AsNoTracking().Where(a => a.Id == aperturaId).Select(a => a.Estado).FirstAsync();
        return estado switch
        {
            EstadoApertura.CierreEnviado => "La factura pertenece a un cierre de caja pendiente de aprobación y no se puede cancelar.",
            EstadoApertura.Cerrada => "La factura pertenece a un cierre de caja ya aprobado y no se puede cancelar.",
            _ => null,
        };
    }

    /// <summary>Reintenta si otro usuario movió las mismas existencias; si dos resuelven lo mismo a la vez, gana uno solo.</summary>
    private async Task<Resultado> ConReintentosAsync(Func<Task<Resultado>> operacion)
    {
        for (var intento = 1; ; intento++)
        {
            db.ChangeTracker.Clear();
            try { return await operacion(); }
            catch (DbUpdateConcurrencyException) when (intento < MaxIntentos) { }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                return new Resultado().Error("General", "La factura cambió mientras se procesaba la operación. Recargue la página y revise su estado.");
            }
        }
    }
}
