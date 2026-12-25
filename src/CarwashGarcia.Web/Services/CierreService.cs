using System.Text.Json;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CarwashGarcia.Web.Services;

/// <summary>Totales de las facturas no canceladas de una apertura, calculados en el momento (RF-68, RF-69, RF-70, RF-120).</summary>
public record ResumenCierre(int AperturaId, DateTime AperturaFechaUtc, string AperturaUsuario, EstadoApertura EstadoApertura,
    decimal FondoInicial, int Facturas, decimal Efectivo, decimal Tarjeta, decimal Transferencia, decimal Credito, decimal PagadoLavadores, TotalesCobros Cobros)
{
    /// <summary>Ventas netas del turno, al contado y a crédito: lo mismo que cuenta el dashboard (RN-70).</summary>
    public decimal TotalGeneral => Efectivo + Tarjeta + Transferencia + Credito;
    /// <summary>
    /// Fondo inicial + ventas en efectivo + cobros de deudas en efectivo − lo pagado a lavadores con dinero de la caja (RF-122, RF-209,
    /// RF-237). Las tarjetas, las transferencias y lo vendido a crédito no entran en el cuadre (S-34).
    /// </summary>
    public decimal EfectivoEsperado => FondoInicial + Efectivo + Cobros.Efectivo - PagadoLavadores;
}

/// <summary>Cierre pendiente para la bandeja del administrador, en el orden en que debe aprobarse.</summary>
public record CierrePendiente(int CierreId, int AperturaId, Turno Turno, string Cajero, DateTime FechaEnvioUtc, decimal TotalGeneral, decimal Diferencia, bool Atrasado);

public record CierreFila(int CierreId, int AperturaId, Turno Turno, EstadoCierre Estado, string Cajero, DateTime FechaEnvioUtc,
    decimal TotalGeneral, decimal Diferencia, bool Atrasado, string? ResueltoPor, DateTime? FechaResolucionUtc);

/// <summary>
/// Los cierres de los turnos de un día, del más reciente al más antiguo (RF-179). Los rechazados se ven, pero no suman; por eso
/// <see cref="SinCierre"/> cuenta los turnos del día que aún no tienen un cierre pendiente o aprobado.
/// </summary>
public record DiaCierres(DateOnly Dia, List<CierreFila> Cierres, int Turnos, int SinCierre)
{
    private IEnumerable<CierreFila> Vigentes => Cierres.Where(c => c.Estado != EstadoCierre.Rechazado);
    public decimal Total => Vigentes.Sum(c => c.TotalGeneral);
    public decimal Faltantes => -Vigentes.Where(c => c.Diferencia < 0).Sum(c => c.Diferencia);
    public decimal Sobrantes => Vigentes.Where(c => c.Diferencia > 0).Sum(c => c.Diferencia);
}

/// <summary>
/// Lo que muestra el panel de cierre de una apertura: los totales (los del cierre activo si lo hay, si no los calculados ahora),
/// el cierre pendiente o aprobado, el historial con los rechazados, lo cobrado por cada persona y los valores que el usuario escribió en los formularios.
/// </summary>
public record PanelCierre(ResumenCierre Resumen, Turno Turno, CierreCaja? Activo, List<CierreCaja> Historial, bool EsAdmin, List<VentasPersona> PorPersona,
    List<MovimientoCaja> Movimientos,
    string? FormConteo = null, string? FormComentario = null, string? FormFondo = null)
{
    public decimal Fondo => Activo?.FondoInicial ?? Resumen.FondoInicial;
    public decimal Efectivo => Activo?.TotalEfectivo ?? Resumen.Efectivo;
    public decimal Tarjeta => Activo?.TotalTarjeta ?? Resumen.Tarjeta;
    public decimal Transferencia => Activo?.TotalTransferencia ?? Resumen.Transferencia;
    public decimal Credito => Activo?.TotalCredito ?? Resumen.Credito;
    public decimal TotalGeneral => Activo?.TotalGeneral ?? Resumen.TotalGeneral;
    public TotalesCobros Cobros => Activo is { } a ? new(a.CobrosEfectivo, a.CobrosTarjeta, a.CobrosTransferencia) : Resumen.Cobros;
    public List<MovimientoCaja> MovimientosLavadores => Movimientos.Where(m => !CobroService.EsDeCobro(m)).ToList();
    public List<MovimientoCaja> MovimientosCobros => Movimientos.Where(CobroService.EsDeCobro).ToList();
    public decimal PagadoLavadores => Activo?.PagadoLavadores ?? Resumen.PagadoLavadores;
    public decimal EfectivoEsperado => Activo?.EfectivoEsperado ?? Resumen.EfectivoEsperado;
    public bool Rechazado => Activo is null && Resumen.EstadoApertura == EstadoApertura.CierreRechazado;
    /// <summary>Se puede enviar el cierre cuando la apertura está abierta o su cierre fue rechazado.</summary>
    public bool PuedeEnviar => Activo is null && Resumen.EstadoApertura is EstadoApertura.Abierta or EstadoApertura.CierreRechazado;
}

/// <summary>
/// Cierre de caja (EP-07). El cajero cierra una apertura: el sistema calcula los totales, el cajero cuenta el efectivo y envía el
/// cierre; el administrador lo aprueba o lo rechaza, uno por uno y en orden. Cada apertura es un turno, y un día puede tener
/// varios (HU-90). El cierre pertenece a su apertura, así que las
/// facturas nuevas (de la apertura siguiente) nunca se mezclan con él (RF-72, CL-16, CL-36).
/// </summary>
public class CierreService(AppDbContext db, TimeProvider clock)
{
    public const string SinPermiso = "Su rol no puede enviar cierres de caja.";
    public const string SoloAdministrador = "Solo el administrador puede aprobar o rechazar cierres.";
    public const string MensajeConteo = "Escriba el conteo físico del efectivo en RD$: 0 o más, de hasta RD$9,999,999.99 y con máximo 2 decimales.";
    public const string MensajeFondo = "Escriba el fondo inicial en RD$: 0 o más, de hasta RD$9,999,999.99 y con máximo 2 decimales.";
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
        // Mismo cálculo que el dashboard: el servicio único de ventas (HU-77, RNF-33).
        var t = await new VentasService(db).TotalesDeAperturaAsync(aperturaId);
        var movimientos = await MovimientosAsync(aperturaId);
        return new ResumenCierre(a.Id, a.FechaUtc, a.Usuario, a.Estado, a.FondoInicial, t.Facturas, t.Efectivo, t.Tarjeta, t.Transferencia, t.Credito,
            -movimientos.Where(m => !CobroService.EsDeCobro(m)).Sum(m => m.Efecto), await CobroService.DeAperturaAsync(db, aperturaId, movimientos));
    }

    /// <summary>El efectivo que salió o entró a la caja sin ser una venta, en orden (HU-102, HU-108).</summary>
    public Task<List<MovimientoCaja>> MovimientosAsync(int aperturaId) =>
        db.MovimientosCaja.AsNoTracking().Where(m => m.AperturaId == aperturaId).OrderBy(m => m.Id).ToListAsync();

    /// <summary>El panel de cierre de una apertura, o null si no existe.</summary>
    public async Task<PanelCierre?> PanelAsync(int aperturaId, bool esAdmin)
    {
        var resumen = await ResumenAsync(aperturaId);
        if (resumen is null) return null;
        var historial = await CierresDeAperturaAsync(aperturaId);
        return new PanelCierre(resumen, await TurnoAsync(aperturaId), historial.FirstOrDefault(c => c.Estado is EstadoCierre.Pendiente or EstadoCierre.Aprobado), historial, esAdmin,
            await new VentasService(db).PorPersonaDeAperturaAsync(aperturaId), await MovimientosAsync(aperturaId));
    }

    /// <summary>Todos los cierres de la apertura, del más reciente al más antiguo; los rechazados se conservan (HU-48 criterio 4).</summary>
    public Task<List<CierreCaja>> CierresDeAperturaAsync(int aperturaId) =>
        db.Cierres.AsNoTracking().Where(c => c.AperturaId == aperturaId).OrderByDescending(c => c.Id).ToListAsync();

    public Task<CierreCaja?> ObtenerAsync(int cierreId) => db.Cierres.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cierreId);

    /// <summary>Cierres pendientes en el orden en que se aprueban, con la marca de atrasado (HU-49). No hay aprobación masiva (RF-140).</summary>
    public async Task<List<CierrePendiente>> PendientesAsync()
    {
        var ahora = clock.GetUtcNow().UtcDateTime;
        var pendientes = await db.Cierres.AsNoTracking().Where(c => c.Estado == EstadoCierre.Pendiente).OrderBy(c => c.AperturaId).ToListAsync();
        var turnos = await Turnos.DeAsync(db, pendientes.Select(c => c.AperturaId).ToHashSet());
        return pendientes
            .Select(c => new CierrePendiente(c.Id, c.AperturaId, turnos[c.AperturaId], c.Cajero, c.FechaEnvioUtc, c.TotalGeneral, c.Diferencia, EsAtrasado(c.PrimerEnvioUtc, ahora)))
            .ToList();
    }

    public Task<int> ContarPendientesAsync() => db.Cierres.CountAsync(c => c.Estado == EstadoCierre.Pendiente);

    /// <summary>Los cierres más recientes de todas las aperturas (DSH-10).</summary>
    public async Task<List<CierreFila>> RecientesAsync(int cantidad = 20)
    {
        var cierres = await db.Cierres.AsNoTracking().OrderByDescending(c => c.Id).Take(cantidad).ToListAsync();
        return Filas(cierres, await Turnos.DeAsync(db, cierres.Select(c => c.AperturaId).ToHashSet()));
    }

    /// <summary>
    /// Los cierres de los últimos <paramref name="dias"/> días con cierres, agrupados por el día de su turno (RF-179). Cada día
    /// sale completo, aunque alguno de sus cierres se haya enviado mucho después.
    /// </summary>
    public async Task<List<DiaCierres>> PorDiaAsync(int dias = 7)
    {
        // Las aperturas con cierre más recientes: basta con las necesarias para reunir los días pedidos.
        var ids = new HashSet<int>();
        var turnos = new Dictionary<int, Turno>();
        var conCierre = db.Aperturas.AsNoTracking().Where(a => db.Cierres.Any(c => c.AperturaId == a.Id)).OrderByDescending(a => a.Id).Select(a => a.Id);
        const int lote = 30;
        for (var saltar = 0; ; saltar += lote)
        {
            var pagina = await conCierre.Skip(saltar).Take(lote).ToListAsync();
            ids.UnionWith(pagina);
            foreach (var (id, turno) in await Turnos.DeAsync(db, pagina)) turnos[id] = turno;
            if (pagina.Count < lote || ids.Select(i => turnos[i].Dia).Distinct().Count() > dias) break;
        }

        var elegidos = ids.Select(i => turnos[i].Dia).Distinct().OrderDescending().Take(dias).ToHashSet();
        var aperturas = turnos.Where(t => elegidos.Contains(t.Value.Dia)).Select(t => t.Key).ToList();
        var cierres = await db.Cierres.AsNoTracking().Where(c => aperturas.Contains(c.AperturaId))
            .OrderByDescending(c => c.AperturaId).ThenByDescending(c => c.Id).ToListAsync();
        return Filas(cierres, turnos).GroupBy(f => f.Turno.Dia).OrderByDescending(g => g.Key)
            .Select(g =>
            {
                var delDia = turnos.Values.Count(t => t.Dia == g.Key);
                var cerrados = g.Where(f => f.Estado != EstadoCierre.Rechazado).Select(f => f.AperturaId).Distinct().Count();
                return new DiaCierres(g.Key, g.ToList(), delDia, delDia - cerrados);
            })
            .ToList();
    }

    private List<CierreFila> Filas(List<CierreCaja> cierres, Dictionary<int, Turno> turnos)
    {
        var ahora = clock.GetUtcNow().UtcDateTime;
        return cierres.Select(c => new CierreFila(c.Id, c.AperturaId, turnos[c.AperturaId], c.Estado, c.Cajero, c.FechaEnvioUtc, c.TotalGeneral, c.Diferencia,
                c.Estado == EstadoCierre.Pendiente && EsAtrasado(c.PrimerEnvioUtc, ahora), c.ResueltoPor, c.FechaResolucionUtc))
            .ToList();
    }

    private async Task<Turno> TurnoAsync(int aperturaId) => (await Turnos.DeAsync(db, [aperturaId]))[aperturaId];

    /// <summary>
    /// Advertencias al abrir el módulo (HU-50, CL-17): una apertura que lleva días sin cierre aprobado, o cierres de turnos de
    /// días anteriores que siguen pendientes o rechazados. Vacío si no hay nada atrasado. Los turnos de hoy no cuentan (RF-182).
    /// </summary>
    public async Task<List<string>> AdvertenciasAsync()
    {
        var hoy = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime.ToLocalTime());
        var lista = new List<string>();
        foreach (var a in await db.Aperturas.AsNoTracking().Where(x => x.Estado != EstadoApertura.Cerrada).OrderBy(x => x.Id).ToListAsync())
        {
            var abierta = DateOnly.FromDateTime(a.FechaUtc.ToLocalTime());
            var dias = hoy.DayNumber - abierta.DayNumber;
            if (dias < 1) continue;
            switch (a.Estado)
            {
                case EstadoApertura.Abierta:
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

    /// <summary>Los turnos de hoy cuyo cierre se rechazó: el cajero debe rehacerlos aunque ya haya otro turno abierto (RF-182).</summary>
    public async Task<List<string>> PorRehacerHoyAsync()
    {
        var hoy = VentasService.DiaLocal(clock.GetUtcNow().UtcDateTime);
        var rechazadas = await db.Aperturas.AsNoTracking().Where(a => a.Estado == EstadoApertura.CierreRechazado).OrderBy(a => a.Id).Select(a => a.Id).ToListAsync();
        var turnos = await Turnos.DeAsync(db, rechazadas);
        return rechazadas.Where(id => turnos[id].Dia == hoy)
            .Select(id => $"El cierre del turno {turnos[id].Numero} (apertura n.º {id}) fue rechazado: rehágalo y envíelo de nuevo.").ToList();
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

        // Primero el bloqueo y después las lecturas: ninguna factura ni cancelación se cuela entre los totales y el cambio de estado.
        await FacturaService.EsperarFacturasEnCursoAsync(db);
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
            TotalCredito = resumen.Credito, CobrosEfectivo = resumen.Cobros.Efectivo, CobrosTarjeta = resumen.Cobros.Tarjeta, CobrosTransferencia = resumen.Cobros.Transferencia,
            PagadoLavadores = resumen.PagadoLavadores, EfectivoEsperado = resumen.EfectivoEsperado, Diferencia = diferencia, Estado = EstadoCierre.Pendiente,
        };
        db.Cierres.Add(cierre);
        a.Estado = EstadoApertura.CierreEnviado; // desde aquí se permite la apertura siguiente (HU-45 criterio 3)
        await db.SaveChangesAsync();
        db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Cierre.Enviar", "Cierre", cierre.Id.ToString(), null, JsonSerializer.Serialize(new
        {
            apertura = aperturaId, cajero = actor, total = cierre.TotalGeneral, efectivo = cierre.TotalEfectivo, tarjeta = cierre.TotalTarjeta,
            transferencia = cierre.TotalTransferencia, credito = cierre.TotalCredito, cobrosEfectivo = cierre.CobrosEfectivo, cobrosTarjeta = cierre.CobrosTarjeta,
            cobrosTransferencia = cierre.CobrosTransferencia, pagadoLavadores = cierre.PagadoLavadores, efectivoEsperado = cierre.EfectivoEsperado, conteoFisico = conteo, diferencia, comentario = texto,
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

        var esperado = fondo + c.TotalEfectivo + c.CobrosEfectivo - c.PagadoLavadores; // lo cobrado y lo pagado a lavadores quedaron fijos al enviar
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
    /// Aprueba un cierre. Se aprueban uno por uno y en orden: ninguno con uno anterior pendiente o rechazado (CL-39). El mismo día
    /// se pueden aprobar los de varios turnos y los atrasados (RF-71, CL-15, CL-40).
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
            return r.Error("General", $"Antes de aprobar este cierre debe resolver el de la apertura n.º {anterior.Id} ({(await TurnoAsync(anterior.Id)).Etiqueta}), que está {EstadoTexto(anterior.Estado)}: los cierres se aprueban en orden.");

        var ahora = clock.GetUtcNow().UtcDateTime;
        var atrasado = EsAtrasado(c.PrimerEnvioUtc, ahora);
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
