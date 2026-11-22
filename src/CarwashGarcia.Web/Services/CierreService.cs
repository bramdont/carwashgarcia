using System.Text.Json;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CarwashGarcia.Web.Services;

/// <summary>Totales de las facturas no canceladas de una apertura, calculados en el momento (RF-68, RF-69, RF-70, RF-120).</summary>
public record ResumenCierre(int AperturaId, DateTime AperturaFechaUtc, string AperturaUsuario, EstadoApertura EstadoApertura,
    decimal FondoInicial, int Facturas, decimal Efectivo, decimal Tarjeta, decimal Transferencia)
{
    public decimal TotalGeneral => Efectivo + Tarjeta + Transferencia;
    /// <summary>Fondo inicial + ventas en efectivo (RF-122). Las tarjetas y transferencias no entran en el cuadre (S-34).</summary>
    public decimal EfectivoEsperado => FondoInicial + Efectivo;
}

/// <summary>Cierre pendiente para la bandeja del administrador, en el orden en que debe aprobarse.</summary>
public record CierrePendiente(int CierreId, int AperturaId, string Cajero, DateTime FechaEnvioUtc, decimal TotalGeneral, decimal Diferencia, bool Atrasado);

public record CierreFila(int CierreId, int AperturaId, EstadoCierre Estado, string Cajero, DateTime FechaEnvioUtc,
    decimal TotalGeneral, decimal Diferencia, bool Atrasado, string? ResueltoPor, DateTime? FechaResolucionUtc);

/// <summary>
/// Lo que muestra el panel de cierre de una apertura: los totales (los del cierre activo si lo hay, si no los calculados ahora),
/// el cierre pendiente o aprobado, el historial con los rechazados y los valores que el usuario escribió en los formularios.
/// </summary>
public record PanelCierre(ResumenCierre Resumen, CierreCaja? Activo, List<CierreCaja> Historial, bool EsAdmin,
    string? FormConteo = null, string? FormComentario = null, string? FormFondo = null)
{
    public decimal Fondo => Activo?.FondoInicial ?? Resumen.FondoInicial;
    public decimal Efectivo => Activo?.TotalEfectivo ?? Resumen.Efectivo;
    public decimal Tarjeta => Activo?.TotalTarjeta ?? Resumen.Tarjeta;
    public decimal Transferencia => Activo?.TotalTransferencia ?? Resumen.Transferencia;
    public decimal TotalGeneral => Activo?.TotalGeneral ?? Resumen.TotalGeneral;
    public decimal EfectivoEsperado => Activo?.EfectivoEsperado ?? Resumen.EfectivoEsperado;
    public bool Rechazado => Activo is null && Resumen.EstadoApertura == EstadoApertura.CierreRechazado;
    /// <summary>Se puede enviar el cierre cuando la apertura está abierta o su cierre fue rechazado.</summary>
    public bool PuedeEnviar => Activo is null && Resumen.EstadoApertura is EstadoApertura.Abierta or EstadoApertura.CierreRechazado;
}

/// <summary>
/// Cierre de caja (EP-07). El cajero cierra una apertura: el sistema calcula los totales, el cajero cuenta el efectivo y envía el
/// cierre; el administrador lo aprueba o lo rechaza, uno por uno y en orden. El cierre pertenece a su apertura, así que las
/// facturas nuevas (de la apertura siguiente) nunca se mezclan con él (RF-72, CL-16, CL-36).
/// </summary>
public class CierreService(AppDbContext db, TimeProvider clock)
{
    public const string SinPermiso = "Su rol no puede enviar cierres de caja.";
    public const string SoloAdministrador = "Solo el administrador puede aprobar o rechazar cierres.";
    public const string MensajeConteo = "Escriba el conteo físico del efectivo en RD$: 0 o más, de hasta RD$ 9,999,999.99 y con máximo 2 decimales.";
    public const string MensajeFondo = "Escriba el fondo inicial en RD$: 0 o más, de hasta RD$ 9,999,999.99 y con máximo 2 decimales.";
    public const int MaxComentario = 300;
    private const int MaxIntentos = 3;

    /// <summary>Un cierre es atrasado cuando lleva más de 1 día sin aprobarse desde su primer envío (RN-48, S-49).</summary>
    public static readonly TimeSpan PlazoAtraso = TimeSpan.FromHours(24);
    public static bool EsAtrasado(DateTime primerEnvioUtc, DateTime ahoraUtc) => ahoraUtc - primerEnvioUtc > PlazoAtraso;

    private static bool PuedeOperar(Rol rol) => rol is Rol.Administrador or Rol.Cajero;

    // ---------- Consulta ----------
    /// <summary>Totales calculados ahora de la apertura, o null si no existe (HU-43).</summary>
    public async Task<ResumenCierre?> ResumenAsync(int aperturaId)
    {
        var a = await db.Aperturas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == aperturaId);
        if (a is null) return null;
        // Se suma en memoria: SQLite no suma decimales en la base. Una apertura tiene pocas facturas.
        var filas = await db.Facturas.AsNoTracking().Where(f => f.AperturaId == aperturaId && f.Estado != EstadoFactura.Cancelada)
            .Select(f => new { f.MetodoPago, f.Total }).ToListAsync();
        decimal Suma(MetodoPago m) => filas.Where(f => f.MetodoPago == m).Sum(f => f.Total);
        return new ResumenCierre(a.Id, a.FechaUtc, a.Usuario, a.Estado, a.FondoInicial, filas.Count,
            Suma(MetodoPago.Efectivo), Suma(MetodoPago.Tarjeta), Suma(MetodoPago.Transferencia));
    }

    /// <summary>El panel de cierre de una apertura, o null si no existe.</summary>
    public async Task<PanelCierre?> PanelAsync(int aperturaId, bool esAdmin)
    {
        var resumen = await ResumenAsync(aperturaId);
        if (resumen is null) return null;
        var historial = await CierresDeAperturaAsync(aperturaId);
        return new PanelCierre(resumen, historial.FirstOrDefault(c => c.Estado is EstadoCierre.Pendiente or EstadoCierre.Aprobado), historial, esAdmin);
    }

    /// <summary>Todos los cierres de la apertura, del más reciente al más antiguo; los rechazados se conservan (HU-48 criterio 4).</summary>
    public Task<List<CierreCaja>> CierresDeAperturaAsync(int aperturaId) =>
        db.Cierres.AsNoTracking().Where(c => c.AperturaId == aperturaId).OrderByDescending(c => c.Id).ToListAsync();

    public Task<CierreCaja?> ObtenerAsync(int cierreId) => db.Cierres.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cierreId);

    /// <summary>Cierres pendientes en el orden en que se aprueban, con la marca de atrasado (HU-49). No hay aprobación masiva (RF-140).</summary>
    public async Task<List<CierrePendiente>> PendientesAsync()
    {
        var ahora = clock.GetUtcNow().UtcDateTime;
        return (await db.Cierres.AsNoTracking().Where(c => c.Estado == EstadoCierre.Pendiente).OrderBy(c => c.AperturaId).ToListAsync())
            .Select(c => new CierrePendiente(c.Id, c.AperturaId, c.Cajero, c.FechaEnvioUtc, c.TotalGeneral, c.Diferencia, EsAtrasado(c.PrimerEnvioUtc, ahora)))
            .ToList();
    }

    public Task<int> ContarPendientesAsync() => db.Cierres.CountAsync(c => c.Estado == EstadoCierre.Pendiente);

    /// <summary>Los cierres más recientes de todas las aperturas, para el módulo de cierre.</summary>
    public async Task<List<CierreFila>> RecientesAsync(int cantidad = 20)
    {
        var ahora = clock.GetUtcNow().UtcDateTime;
        return (await db.Cierres.AsNoTracking().OrderByDescending(c => c.Id).Take(cantidad).ToListAsync())
            .Select(c => new CierreFila(c.Id, c.AperturaId, c.Estado, c.Cajero, c.FechaEnvioUtc, c.TotalGeneral, c.Diferencia,
                c.Estado == EstadoCierre.Pendiente && EsAtrasado(c.PrimerEnvioUtc, ahora), c.ResueltoPor, c.FechaResolucionUtc))
            .ToList();
    }

    /// <summary>
    /// Advertencias al abrir el módulo (HU-50, CL-17): una apertura que lleva días sin cierre aprobado, o cierres de aperturas
    /// anteriores que siguen pendientes o rechazados. Vacío si no hay nada atrasado.
    /// </summary>
    public async Task<List<string>> AdvertenciasAsync()
    {
        var hoy = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime.ToLocalTime());
        var lista = new List<string>();
        foreach (var a in await db.Aperturas.AsNoTracking().Where(x => x.Estado != EstadoApertura.Cerrada).OrderBy(x => x.Id).ToListAsync())
        {
            var abierta = DateOnly.FromDateTime(a.FechaUtc.ToLocalTime());
            var dias = hoy.DayNumber - abierta.DayNumber;
            switch (a.Estado)
            {
                case EstadoApertura.Abierta when dias >= 1:
                    lista.Add($"La apertura n.º {a.Id} se abrió el {abierta:dd/MM/yyyy} ({dias} {(dias == 1 ? "día" : "días")}) y no tiene cierre aprobado: su cierre incluye las facturas de todos esos días.");
                    break;
                case EstadoApertura.CierreEnviado:
                    lista.Add($"El cierre de la apertura n.º {a.Id} (abierta el {abierta:dd/MM/yyyy}) sigue pendiente de aprobación.");
                    break;
                case EstadoApertura.CierreRechazado:
                    lista.Add($"El cierre de la apertura n.º {a.Id} (abierta el {abierta:dd/MM/yyyy}) fue rechazado: rehágalo y envíelo de nuevo.");
                    break;
            }
        }
        return lista;
    }

    // ---------- Enviar (HU-44, HU-45) ----------
    /// <summary>Envía el cierre de una apertura abierta o con el cierre rechazado, para que el administrador lo apruebe.</summary>
    public Task<Resultado> EnviarAsync(int aperturaId, string? conteoFisico, string? comentario, string actor, Rol rol) => ConReintentosAsync(async tx =>
    {
        var r = new Resultado();
        if (!PuedeOperar(rol)) return r.Error("General", SinPermiso);
        var texto = LimpiarComentario(comentario, r);
        if (!Dinero.TryParse(conteoFisico, out var conteo, permitirCero: true)) r.Error("ConteoFisico", MensajeConteo);
        if (!r.Ok) return r;

        var a = await db.Aperturas.FirstOrDefaultAsync(x => x.Id == aperturaId);
        if (a is null) return r.Error("General", "La apertura no existe.");
        if (a.Estado == EstadoApertura.CierreEnviado) return r.Error("General", "El cierre de esta apertura ya fue enviado y espera la aprobación del administrador.");
        if (a.Estado == EstadoApertura.Cerrada) return r.Error("General", "El cierre de esta apertura ya fue aprobado y es definitivo.");
        if (await HayCancelacionesPendientesAsync(aperturaId)) // CL-13
            return r.Error("General", "No se puede enviar el cierre: hay solicitudes de cancelación pendientes. El administrador debe resolverlas primero.");

        var resumen = (await ResumenAsync(aperturaId))!;
        var diferencia = conteo - resumen.EfectivoEsperado;
        if (diferencia != 0 && texto is null) return r.Error("Comentario", ComentarioObligatorio(diferencia)); // CL-21

        var ahora = clock.GetUtcNow().UtcDateTime;
        var anteriores = await db.Cierres.AsNoTracking().Where(c => c.AperturaId == aperturaId).OrderBy(c => c.Id).ToListAsync();
        var cierre = new CierreCaja
        {
            AperturaId = aperturaId, Cajero = actor, FechaEnvioUtc = ahora, PrimerEnvioUtc = anteriores.FirstOrDefault()?.PrimerEnvioUtc ?? ahora,
            FondoInicial = a.FondoInicial, ConteoFisico = conteo, Comentario = texto,
            TotalGeneral = resumen.TotalGeneral, TotalEfectivo = resumen.Efectivo, TotalTarjeta = resumen.Tarjeta, TotalTransferencia = resumen.Transferencia,
            EfectivoEsperado = resumen.EfectivoEsperado, Diferencia = diferencia, Estado = EstadoCierre.Pendiente,
        };
        db.Cierres.Add(cierre);
        a.Estado = EstadoApertura.CierreEnviado; // desde aquí se permite la apertura siguiente (HU-45 criterio 3)
        await db.SaveChangesAsync();
        db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Cierre.Enviar", "Cierre", cierre.Id.ToString(), null, JsonSerializer.Serialize(new
        {
            apertura = aperturaId, cajero = actor, total = cierre.TotalGeneral, efectivo = cierre.TotalEfectivo, tarjeta = cierre.TotalTarjeta,
            transferencia = cierre.TotalTransferencia, efectivoEsperado = cierre.EfectivoEsperado, conteoFisico = conteo, diferencia, comentario = texto,
        })));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    // ---------- Corregir un cierre pendiente (HU-46) ----------
    /// <summary>Corrige lo que ingresó el cajero: fondo inicial, conteo físico y comentario. Los totales no se editan; la diferencia se recalcula.</summary>
    public Task<Resultado> CorregirAsync(int cierreId, string? fondoInicial, string? conteoFisico, string? comentario, string actor, Rol rol) => ConReintentosAsync(async tx =>
    {
        var r = new Resultado();
        if (!PuedeOperar(rol)) return r.Error("General", SinPermiso);
        var texto = LimpiarComentario(comentario, r);
        if (!Dinero.TryParse(fondoInicial, out var fondo, permitirCero: true)) r.Error("FondoInicial", MensajeFondo);
        if (!Dinero.TryParse(conteoFisico, out var conteo, permitirCero: true)) r.Error("ConteoFisico", MensajeConteo);
        if (!r.Ok) return r;

        var c = await db.Cierres.FirstOrDefaultAsync(x => x.Id == cierreId);
        if (c is null) return r.Error("General", "El cierre no existe.");
        if (c.Estado != EstadoCierre.Pendiente) return r.Error("General", "Solo se puede corregir un cierre pendiente de aprobación.");

        var esperado = fondo + c.TotalEfectivo;
        var diferencia = conteo - esperado;
        if (diferencia != 0 && texto is null) return r.Error("Comentario", ComentarioObligatorio(diferencia));

        // Se comparan los valores, no su texto: 1450.00 (de la base) y 1450 (escrito) son el mismo monto.
        if (c.FondoInicial == fondo && c.ConteoFisico == conteo && c.Comentario == texto) return r;
        var anterior = Datos(c);
        c.FondoInicial = fondo;
        c.ConteoFisico = conteo;
        c.Comentario = texto;
        c.EfectivoEsperado = esperado;
        c.Diferencia = diferencia;
        var nuevo = Datos(c);

        // El fondo inicial es el de la apertura: se corrige también ahí para que haya un solo dato.
        var a = await db.Aperturas.FirstAsync(x => x.Id == c.AperturaId);
        a.FondoInicial = fondo;
        db.AuditLogs.Add(AuditLog.Nuevo(clock.GetUtcNow().UtcDateTime, actor, "Cierre.Corregir", "Cierre", c.Id.ToString(), anterior, nuevo));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    // ---------- Aprobar o rechazar (HU-47, HU-48) ----------
    /// <summary>
    /// Aprueba un cierre. Se aprueban en orden (ninguno con uno anterior pendiente o rechazado, CL-39) y uno por día,
    /// salvo los atrasados, que se aprueban el mismo día uno por uno para ponerse al día (CL-15, CL-40).
    /// </summary>
    public Task<Resultado> AprobarAsync(int cierreId, string actor, Rol rol) => ConReintentosAsync(async tx =>
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return r.Error("General", SoloAdministrador);

        var c = await db.Cierres.FirstOrDefaultAsync(x => x.Id == cierreId);
        if (c is null) return r.Error("General", "El cierre no existe.");
        if (c.Estado != EstadoCierre.Pendiente) return r.Error("General", "Este cierre ya fue resuelto.");

        var anterior = await db.Aperturas.AsNoTracking().Where(x => x.Id < c.AperturaId && x.Estado != EstadoApertura.Cerrada).OrderBy(x => x.Id).FirstOrDefaultAsync();
        if (anterior is not null)
            return r.Error("General", $"Antes de aprobar este cierre debe resolver el de la apertura n.º {anterior.Id}, que está {EstadoTexto(anterior.Estado)}: los cierres se aprueban en orden.");

        var ahora = clock.GetUtcNow().UtcDateTime;
        var atrasado = EsAtrasado(c.PrimerEnvioUtc, ahora);
        if (!atrasado)
        {
            var (desde, hasta) = DiaLocal(ahora);
            if (await db.Cierres.AnyAsync(x => x.Estado == EstadoCierre.Aprobado && !x.FueAtrasadoAlAprobar && x.FechaResolucionUtc >= desde && x.FechaResolucionUtc < hasta))
                return r.Error("General", "Hoy ya se aprobó un cierre. Solo se aprueba uno por día, salvo los cierres atrasados.");
        }

        c.Estado = EstadoCierre.Aprobado;
        c.ResueltoPor = actor;
        c.FechaResolucionUtc = ahora;
        c.FueAtrasadoAlAprobar = atrasado;
        (await db.Aperturas.FirstAsync(x => x.Id == c.AperturaId)).Estado = EstadoApertura.Cerrada; // definitivo: sus facturas ya no se cancelan
        db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Cierre.Aprobar", "Cierre", c.Id.ToString(),
            JsonSerializer.Serialize(new { estado = nameof(EstadoCierre.Pendiente) }),
            JsonSerializer.Serialize(new { estado = nameof(EstadoCierre.Aprobado), apertura = c.AperturaId, cajero = c.Cajero, aprobo = actor, atrasado, total = c.TotalGeneral, diferencia = c.Diferencia })));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    /// <summary>Rechaza un cierre: sus facturas quedan libres para cancelarse y el cajero lo rehace desde la misma apertura (CL-18).</summary>
    public Task<Resultado> RechazarAsync(int cierreId, string? motivo, string actor, Rol rol) => ConReintentosAsync(async tx =>
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return r.Error("General", SoloAdministrador);
        var texto = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        if (texto?.Length > MaxComentario) return r.Error("Motivo", $"El motivo no puede pasar de {MaxComentario} caracteres.");

        var c = await db.Cierres.FirstOrDefaultAsync(x => x.Id == cierreId);
        if (c is null) return r.Error("General", "El cierre no existe.");
        if (c.Estado != EstadoCierre.Pendiente) return r.Error("General", "Este cierre ya fue resuelto.");

        var ahora = clock.GetUtcNow().UtcDateTime;
        c.Estado = EstadoCierre.Rechazado;
        c.ResueltoPor = actor;
        c.FechaResolucionUtc = ahora;
        c.MotivoRechazo = texto;
        // No vuelve a Abierta: puede haber otra apertura abierta (CL-36). Sus facturas quedan libres y no admite facturas nuevas.
        (await db.Aperturas.FirstAsync(x => x.Id == c.AperturaId)).Estado = EstadoApertura.CierreRechazado;
        db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Cierre.Rechazar", "Cierre", c.Id.ToString(),
            JsonSerializer.Serialize(new { estado = nameof(EstadoCierre.Pendiente) }),
            JsonSerializer.Serialize(new { estado = nameof(EstadoCierre.Rechazado), apertura = c.AperturaId, cajero = c.Cajero, rechazo = actor, motivo = texto })));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    // ---------- Soporte ----------
    public static string Etiqueta(EstadoCierre e) => e switch
    {
        EstadoCierre.Pendiente => "Pendiente de aprobación",
        EstadoCierre.Aprobado => "Aprobado",
        _ => "Rechazado",
    };

    private static string EstadoTexto(EstadoApertura e) => e switch
    {
        EstadoApertura.CierreEnviado => "pendiente de aprobación",
        EstadoApertura.CierreRechazado => "rechazado",
        _ => "sin cierre enviado",
    };

    private static string ComentarioObligatorio(decimal diferencia) =>
        $"Hay una diferencia de {Dinero.FormatoDiferencia(diferencia)} ({(diferencia > 0 ? "sobrante" : "faltante")}): escriba un comentario que la explique.";

    private static string? LimpiarComentario(string? comentario, Resultado r)
    {
        var t = string.IsNullOrWhiteSpace(comentario) ? null : comentario.Trim();
        if (t?.Length > MaxComentario) r.Error("Comentario", $"El comentario no puede pasar de {MaxComentario} caracteres.");
        return t;
    }

    private static string Datos(CierreCaja c) => JsonSerializer.Serialize(new
    {
        fondoInicial = c.FondoInicial, conteoFisico = c.ConteoFisico, comentario = c.Comentario, efectivoEsperado = c.EfectivoEsperado, diferencia = c.Diferencia,
    });

    /// <summary>Límites del día local de <paramref name="utc"/>, expresados en UTC.</summary>
    private static (DateTime Desde, DateTime Hasta) DiaLocal(DateTime utc)
    {
        var dia = DateTime.SpecifyKind(utc.ToLocalTime().Date, DateTimeKind.Local);
        return (dia.ToUniversalTime(), dia.AddDays(1).ToUniversalTime());
    }

    private Task<bool> HayCancelacionesPendientesAsync(int aperturaId) =>
        db.SolicitudesCancelacion.AnyAsync(s => s.Estado == EstadoSolicitud.Pendiente && db.Facturas.Any(f => f.Id == s.FacturaId && f.AperturaId == aperturaId));

    /// <summary>
    /// Ejecuta la operación en una transacción abierta con <see cref="BaseDatos.EnTransaccionAsync{T}"/> (con SQL Server hace falta
    /// la estrategia de ejecución del proveedor). Reintenta si dos usuarios tocan a la vez el mismo cierre; si el conflicto sigue,
    /// avisa que recargue. Cada operación carga lo que necesita dentro de sí, porque un fallo transitorio la repite completa.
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
                return new Resultado().Error("General", "El cierre cambió mientras se procesaba la operación. Recargue la página y revise su estado.");
            }
        }
    }
}
