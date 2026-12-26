using System.Text.Json;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CarwashGarcia.Web.Services;

public record LavadorOpcion(int Id, string Nombre, string Usuario, bool Activo);

/// <summary>Modelo del filtro del historial de pagos y de los pagos revertidos.</summary>
public record FiltroPagos(List<LavadorOpcion> Lavadores, int? LavadorId, DateOnly? Desde, DateOnly? Hasta, string EtiquetaFechas);

/// <summary>Una lavada que entra en un pago (o que ya está en uno), con los datos de su factura.</summary>
public record LavadaDePago(int FacturaLavadaId, int FacturaId, int FacturaNumero, DateTime FechaUtc, string Lavado, string Vehiculo,
    string? Placa, decimal ValorPago, EstadoFactura EstadoFactura)
{
    /// <summary>Su factura es a crédito y el cliente todavía debe. No impide el pago: solo se avisa (RF-240).</summary>
    public bool SinCobrar { get; init; }
    public string FacturaFormato => FacturaNumero.ToString("D8");
}

/// <summary>Lo que hay por pagar a un lavador, sin importar el periodo (HU-95). La suma de todos es DSH-04.</summary>
public record PendienteLavador(int LavadorId, string Nombre, bool Activo, int Lavadas, decimal Bruto, decimal Descuentos, decimal Reintegros, DateTime? PrimeraUtc);

public enum TipoAjuste { Descuento, Reintegro }

/// <summary>Un descuento o un reintegro del lavador, con una descripción de su origen.</summary>
public record AjusteVista(TipoAjuste Tipo, int Id, decimal Monto, EstadoAjuste Estado, DateTime FechaUtc, string Origen);

/// <summary>
/// El cálculo del pago de un lavador en un periodo (HU-55): lavadas pendientes de la factura dentro del periodo, y todos sus
/// descuentos y reintegros pendientes. La firma identifica exactamente qué se calculó, para que al confirmar se registre lo
/// mismo que el administrador vio (si algo cambió entretanto, el registro se rechaza).
/// </summary>
public record CalculoPago(LavadorOpcion Lavador, Periodo Periodo, List<LavadaDePago> Lavadas, List<AjusteVista> Descuentos, List<AjusteVista> Reintegros)
{
    public decimal MontoBruto => Lavadas.Sum(l => l.ValorPago);
    public decimal TotalDescuentos => Descuentos.Sum(d => d.Monto);
    public decimal TotalReintegros => Reintegros.Sum(r => r.Monto);
    /// <summary>Bruto − descuentos pendientes + reintegros pendientes (RF-126).</summary>
    public decimal MontoNeto => MontoBruto - TotalDescuentos + TotalReintegros;

    public string Firma =>
        $"L:{string.Join(',', Lavadas.Select(l => l.FacturaLavadaId).Order())}|D:{string.Join(',', Descuentos.Select(d => d.Id).Order())}|R:{string.Join(',', Reintegros.Select(r => r.Id).Order())}";

    /// <summary>Por qué no se puede registrar el pago, o null si se puede.</summary>
    public string? Impedimento => Lavadas.Count == 0
        ? (Descuentos.Count == 0 && Reintegros.Count == 0 ? PagoService.SinNadaQuePagar : PagoService.SinLavadas)
        : MontoNeto < 0 ? PagoService.NetoNegativo(-MontoNeto) : null;

    public bool PuedeRegistrar => Impedimento is null;
}

public record PagoResumen(int Id, int LavadorId, string LavadorNombre, DateTime FechaUtc, DateOnly Desde, DateOnly Hasta, int Lavadas,
    decimal MontoBruto, decimal DescuentosAplicados, decimal ReintegrosAplicados, decimal MontoNeto, string RegistradoPor, OrigenPago? Origen)
{
    public string OrigenTexto => PagoService.TextoOrigen(Origen, MontoNeto);
    public string PeriodoTexto => new Periodo(Desde, Hasta).Texto;
}

/// <summary>Una salida o entrada de caja de un pago, con el turno en que ocurrió.</summary>
public record TurnoMovimiento(TipoMovimientoCaja Tipo, Turno Turno);

/// <summary>Un pago con todo su detalle (HU-58 criterio 2) y, si se revirtió, la reversión y los ajustes que produjo.</summary>
public record DetallePago(PagoLavador Pago, List<LavadaDePago> Lavadas, List<AjusteVista> DescuentosAplicados, List<AjusteVista> ReintegrosAplicados,
    PagoRevertido? Reversion, List<AjusteVista> AjustesCreadosAlRevertir, List<AjusteVista> AjustesAnuladosAlRevertir, List<TurnoMovimiento> Caja)
{
    /// <summary>El turno del que salió el dinero, o null si no salió de la caja.</summary>
    public Turno? TurnoSalida => Caja.FirstOrDefault(m => m.Tipo == TipoMovimientoCaja.Salida)?.Turno;
    /// <summary>El turno al que volvió el dinero al revertir, o null si no volvió.</summary>
    public Turno? TurnoEntrada => Caja.FirstOrDefault(m => m.Tipo == TipoMovimientoCaja.Entrada)?.Turno;
    public string PeriodoTexto => new Periodo(Pago.Desde, Pago.Hasta).Texto;
}

/// <summary>La caja abierta y el efectivo que debe haber en ella, para pagar con ese dinero (HU-102).</summary>
public record CajaParaPagar(int AperturaId, Turno Turno, decimal Efectivo);

/// <summary>
/// Pago a lavadores (EP-09), exclusivo del administrador (RF-75, RN-36). Calcula el pago de un lavador por periodo, lo registra
/// sin pagar dos veces ninguna lavada, lo lista en el historial y lo revierte corrigiendo descuentos y reintegros (RN-37, RN-49).
/// Un pago con dinero de la caja abierta se resta de su efectivo esperado con un <see cref="MovimientoCaja"/>; uno con dinero de
/// fuera no toca el cierre (RN-32, RN-60). En ningún caso cambian las facturas ni los cierres ya enviados.
/// </summary>
public class PagoService(AppDbContext db, TimeProvider clock)
{
    public const string SoloAdministrador = "Solo el administrador puede realizar y revertir pagos a lavadores.";
    public const string LavadorNoDisponible = "El lavador no existe o no está activo: solo se paga a lavadores activos.";
    public const string SinNadaQuePagar = "El lavador no tiene lavadas pendientes de pago en el periodo ni descuentos o reintegros pendientes: el monto es RD$0.00 y no se registra ningún pago.";
    public const string SinLavadas = "No hay lavadas pendientes de pago en el periodo: no se registra un pago con monto bruto RD$0.00. Los descuentos y reintegros siguen pendientes.";
    public const string CalculoCambio = "El cálculo cambió mientras se registraba el pago (otra persona pagó o revirtió algo de este lavador). Revise el cálculo actualizado y confírmelo de nuevo.";
    public const string YaRevertido = "Este pago ya fue revertido.";
    public const string FaltaOrigen = "Elija de dónde sale el dinero del pago: de la caja abierta o de fuera de la caja.";
    public const string SinCajaParaPagar = "No hay una caja abierta: el pago solo se puede registrar con dinero de fuera de la caja.";
    public const string FaltaDestino = "Indique si el dinero de este pago volvió a la caja.";
    public const string SinCajaParaDevolver = "No hay una caja abierta para recibir el dinero. Si el dinero volvió, abra la caja y después revierta el pago.";
    private const int MaxIntentos = 5;

    public static string CajaInsuficiente(decimal hay, decimal neto) =>
        $"En la caja debe haber {Dinero.FormatoDiferencia(hay)} en efectivo y el pago es de {Dinero.Formato(neto)}: solo se puede registrar con dinero de fuera de la caja.";

    /// <summary>Cómo se muestra el origen de un pago. Los anteriores a la HU-102 no lo guardaron.</summary>
    public static string TextoOrigen(OrigenPago? origen, decimal neto) => origen switch
    {
        OrigenPago.Caja => "Caja",
        OrigenPago.Fuera => "Fuera de la caja",
        _ => neto == 0 ? "Sin dinero" : "Sin registrar",
    };

    public static string NetoNegativo(decimal falta) =>
        $"El monto neto es negativo: faltan {Dinero.Formato(falta)} en lavadas para cubrir los descuentos. No se registra el pago; las lavadas, los descuentos y los reintegros siguen pendientes hasta que el lavador acumule lavadas suficientes.";

    // ---------- Consultas de apoyo ----------
    /// <summary>Lavadores que se pueden pagar: solo los activos (RF-76, CL-27).</summary>
    public Task<List<LavadorOpcion>> LavadoresActivosAsync() =>
        db.Usuarios.AsNoTracking().Where(u => u.Rol == Rol.Lavador && u.Activo).OrderBy(u => u.Nombre)
            .Select(u => new LavadorOpcion(u.Id, u.Nombre, u.NombreUsuario, u.Activo)).ToListAsync();

    /// <summary>Todos los lavadores, también los inactivos, para filtrar el historial.</summary>
    public Task<List<LavadorOpcion>> LavadoresAsync() =>
        db.Usuarios.AsNoTracking().Where(u => u.Rol == Rol.Lavador).OrderBy(u => u.Nombre)
            .Select(u => new LavadorOpcion(u.Id, u.Nombre, u.NombreUsuario, u.Activo)).ToListAsync();

    /// <summary>Lavadas que están en un pago vigente. Una lavada que no está aquí y cuya factura no está cancelada está pendiente de pago.</summary>
    public IQueryable<FacturaLavada> LavadasPagadas() =>
        db.FacturaLavadas.Where(l => db.PagoLavadorLavadas.Any(d => d.FacturaLavadaId == l.Id && d.Vigente));

    // ---------- HU-95 ----------
    /// <summary>Lo pendiente de pago de cada lavador, de más a menos (HU-95). Los inactivos aparecen aunque no se les pueda pagar.</summary>
    public async Task<List<PendienteLavador>> PendientesPorLavadorAsync()
    {
        var lavadas = await (from l in db.FacturaLavadas.AsNoTracking()
                             join f in db.Facturas.AsNoTracking() on l.FacturaId equals f.Id
                             where f.Estado != EstadoFactura.Cancelada && !db.PagoLavadorLavadas.Any(d => d.FacturaLavadaId == l.Id && d.Vigente)
                             select new { l.LavadorId, l.ValorPago, f.FechaUtc }).ToListAsync();
        var descuentos = await db.DescuentosPendientes.AsNoTracking().Where(d => d.Estado == EstadoAjuste.Pendiente).Select(d => new { d.LavadorId, d.Monto }).ToListAsync();
        var reintegros = await db.ReintegrosPendientes.AsNoTracking().Where(x => x.Estado == EstadoAjuste.Pendiente).Select(x => new { x.LavadorId, x.Monto }).ToListAsync();
        var ids = lavadas.Select(x => x.LavadorId).Concat(descuentos.Select(x => x.LavadorId)).Concat(reintegros.Select(x => x.LavadorId)).Distinct().ToList();
        var lavadores = await db.Usuarios.AsNoTracking().Where(u => ids.Contains(u.Id)).Select(u => new { u.Id, u.Nombre, u.Activo }).ToListAsync();
        return lavadores.Select(u =>
        {
            var suyas = lavadas.Where(x => x.LavadorId == u.Id).ToList();
            return new PendienteLavador(u.Id, u.Nombre, u.Activo, suyas.Count, suyas.Sum(x => x.ValorPago),
                descuentos.Where(x => x.LavadorId == u.Id).Sum(x => x.Monto), reintegros.Where(x => x.LavadorId == u.Id).Sum(x => x.Monto),
                suyas.Count == 0 ? null : suyas.Min(x => x.FechaUtc));
        }).OrderByDescending(x => x.Bruto).ThenBy(x => x.Nombre).ToList();
    }

    // ---------- Calcular (HU-54, HU-55, HU-56) ----------
    public async Task<(Resultado Resultado, CalculoPago? Calculo)> CalcularAsync(int lavadorId, Periodo periodo, Rol rol)
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return (r.Error("General", SoloAdministrador), null);
        if (!periodo.Valido) return (r.Error("Periodo", Periodo.RangoInvalido), null); // CL-22
        var lavador = await LavadorActivoAsync(lavadorId);
        if (lavador is null) return (r.Error("LavadorId", LavadorNoDisponible), null);
        return (r, await CalcularParaAsync(lavador, periodo));
    }

    // ---------- Origen del dinero (HU-102) ----------
    /// <summary>La caja abierta con su efectivo esperado, el mismo del cierre (RF-122), o null si no hay ninguna.</summary>
    public async Task<CajaParaPagar?> CajaAsync()
    {
        var a = await db.Aperturas.AsNoTracking().FirstOrDefaultAsync(x => x.Estado == EstadoApertura.Abierta);
        if (a is null) return null;
        var resumen = (await new CierreService(db, clock).ResumenAsync(a.Id))!;
        return new CajaParaPagar(a.Id, (await Turnos.DeAsync(db, [a.Id]))[a.Id], resumen.EfectivoEsperado);
    }

    /// <summary>Por qué no se puede pagar ese neto con la caja, o null si se puede (RF-207).</summary>
    public static string? ImpedimentoCaja(CajaParaPagar? caja, decimal neto) =>
        caja is null ? SinCajaParaPagar : caja.Efectivo < neto ? CajaInsuficiente(caja.Efectivo, neto) : null;

    // ---------- Registrar (HU-57) ----------
    /// <summary>
    /// Registra el pago que el administrador confirmó. Se vuelve a calcular dentro de la transacción y, si no coincide con
    /// <paramref name="firma"/> (lo que el administrador vio), no se registra nada. El <paramref name="origen"/> del dinero es
    /// obligatorio, salvo con neto RD$0.00; si es la caja, su efectivo esperado debe alcanzar (RF-207).
    /// </summary>
    public async Task<(Resultado Resultado, int? PagoId)> RegistrarAsync(int lavadorId, Periodo periodo, string? firma, string actor, Rol rol, OrigenPago? origen)
    {
        int? pagoId = null;
        var resultado = await ConReintentosAsync(async tx =>
        {
            var r = new Resultado();
            if (rol != Rol.Administrador) return r.Error("General", SoloAdministrador);
            if (!periodo.Valido) return r.Error("Periodo", Periodo.RangoInvalido);
            var lavador = await LavadorActivoAsync(lavadorId);
            if (lavador is null) return r.Error("LavadorId", LavadorNoDisponible);

            // Con dinero de la caja, primero el bloqueo y después las lecturas: ni un cierre ni otro pago se cuelan entre el efectivo que se lee y la salida.
            if (origen == OrigenPago.Caja) await FacturaService.EsperarFacturasEnCursoAsync(db);
            var c = await CalcularParaAsync(lavador, periodo);
            if (c.Firma != firma) return r.Error("General", CalculoCambio);
            if (c.Impedimento is { } impedimento) return r.Error("General", impedimento); // CL-12, CL-23, S-16
            var sinDinero = c.MontoNeto == 0;
            if (!sinDinero && origen is not (OrigenPago.Caja or OrigenPago.Fuera)) return r.Error("Origen", FaltaOrigen);
            var caja = !sinDinero && origen == OrigenPago.Caja ? await CajaAsync() : null;
            if (!sinDinero && origen == OrigenPago.Caja && ImpedimentoCaja(caja, c.MontoNeto) is { } sinCaja) return r.Error("Origen", sinCaja);

            // Los ajustes se aplican solo si siguen pendientes; si otro pago los tomó entretanto, no se registra nada.
            var idsDescuentos = c.Descuentos.Select(d => d.Id).ToList();
            var idsReintegros = c.Reintegros.Select(x => x.Id).ToList();
            var descuentos = await db.DescuentosPendientes.Where(d => idsDescuentos.Contains(d.Id)).ToListAsync();
            var reintegros = await db.ReintegrosPendientes.Where(x => idsReintegros.Contains(x.Id)).ToListAsync();
            if (descuentos.Count != idsDescuentos.Count || reintegros.Count != idsReintegros.Count
                || descuentos.Any(d => d.Estado != EstadoAjuste.Pendiente) || reintegros.Any(x => x.Estado != EstadoAjuste.Pendiente))
                return r.Error("General", CalculoCambio);

            var ahora = clock.GetUtcNow().UtcDateTime;
            var pago = new PagoLavador
            {
                LavadorId = lavador.Id, LavadorNombre = lavador.Nombre, FechaUtc = ahora, Desde = periodo.Desde, Hasta = periodo.Hasta,
                MontoBruto = c.MontoBruto, DescuentosAplicados = c.TotalDescuentos, ReintegrosAplicados = c.TotalReintegros, MontoNeto = c.MontoNeto,
                RegistradoPor = actor, Origen = sinDinero ? null : origen,
                Lavadas = c.Lavadas.Select(l => new PagoLavadorLavada { FacturaLavadaId = l.FacturaLavadaId, FacturaId = l.FacturaId, ValorPago = l.ValorPago }).ToList(),
            };
            db.PagosLavador.Add(pago);
            await db.SaveChangesAsync(); // el índice único de lavadas vigentes impide pagar una lavada dos veces

            if (caja is not null)
                db.MovimientosCaja.Add(new MovimientoCaja
                {
                    AperturaId = caja.AperturaId, Tipo = TipoMovimientoCaja.Salida, Concepto = ConceptoMovimientoCaja.PagoLavador, Monto = pago.MontoNeto,
                    PagoId = pago.Id, Detalle = lavador.Nombre, Usuario = actor, FechaUtc = ahora,
                });
            foreach (var d in descuentos) { d.Estado = EstadoAjuste.Aplicado; d.PagoAplicadoId = pago.Id; }
            foreach (var x in reintegros) { x.Estado = EstadoAjuste.Aplicado; x.PagoAplicadoId = pago.Id; }

            db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Pago.Registrar", "PagoLavador", pago.Id.ToString(), null, JsonSerializer.Serialize(new
            {
                lavador = lavador.Id, nombre = lavador.Nombre, desde = periodo.Desde.ToString("yyyy-MM-dd"), hasta = periodo.Hasta.ToString("yyyy-MM-dd"),
                bruto = pago.MontoBruto, descuentos = pago.DescuentosAplicados, reintegros = pago.ReintegrosAplicados, neto = pago.MontoNeto,
                origen = pago.Origen?.ToString(), apertura = caja?.AperturaId,
                lavadas = c.Lavadas.Select(l => new { lavada = l.FacturaLavadaId, factura = l.FacturaFormato, valor = l.ValorPago }),
                descuentosAplicados = descuentos.Select(d => d.Id), reintegrosAplicados = reintegros.Select(x => x.Id),
            })));
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            pagoId = pago.Id;
            return r;
        }, "Otra persona registró un pago con estas lavadas al mismo tiempo. Revise el cálculo actualizado.");
        return (resultado, resultado.Ok ? pagoId : null);
    }

    // ---------- Historial (HU-58) ----------
    /// <summary>Pagos vigentes, del más reciente al más antiguo, por lavador y por fecha del pago. Los revertidos se consultan aparte.</summary>
    public async Task<List<PagoResumen>> HistorialAsync(int? lavadorId, DateOnly? desde, DateOnly? hasta)
    {
        var q = db.PagosLavador.AsNoTracking().Where(p => p.Estado == EstadoPago.Vigente);
        if (lavadorId is { } id) q = q.Where(p => p.LavadorId == id);
        if (desde is { } d) { var u = new Periodo(d, d).DesdeUtc; q = q.Where(p => p.FechaUtc >= u); }
        if (hasta is { } h) { var u = new Periodo(h, h).HastaExclusivoUtc; q = q.Where(p => p.FechaUtc < u); }
        return await q.OrderByDescending(p => p.FechaUtc).ThenByDescending(p => p.Id)
            .Select(p => new PagoResumen(p.Id, p.LavadorId, p.LavadorNombre, p.FechaUtc, p.Desde, p.Hasta, p.Lavadas.Count,
                p.MontoBruto, p.DescuentosAplicados, p.ReintegrosAplicados, p.MontoNeto, p.RegistradoPor, p.Origen))
            .ToListAsync();
    }

    /// <summary>Pagos revertidos (la tabla aparte, RF-86), por lavador y por fecha de la reversión.</summary>
    public async Task<List<PagoRevertido>> RevertidosAsync(int? lavadorId, DateOnly? desde, DateOnly? hasta)
    {
        var q = db.PagosRevertidos.AsNoTracking().AsQueryable();
        if (lavadorId is { } id) q = q.Where(p => p.LavadorId == id);
        if (desde is { } d) { var u = new Periodo(d, d).DesdeUtc; q = q.Where(p => p.FechaReversionUtc >= u); }
        if (hasta is { } h) { var u = new Periodo(h, h).HastaExclusivoUtc; q = q.Where(p => p.FechaReversionUtc < u); }
        return await q.OrderByDescending(p => p.FechaReversionUtc).ThenByDescending(p => p.Id).ToListAsync();
    }

    public async Task<DetallePago?> DetalleAsync(int pagoId)
    {
        var pago = await db.PagosLavador.AsNoTracking().FirstOrDefaultAsync(p => p.Id == pagoId);
        if (pago is null) return null;
        var lavadas = await (from d in db.PagoLavadorLavadas.AsNoTracking()
                             where d.PagoId == pagoId
                             join l in db.FacturaLavadas.AsNoTracking() on d.FacturaLavadaId equals l.Id
                             join f in db.Facturas.AsNoTracking() on l.FacturaId equals f.Id
                             orderby f.FechaUtc, l.Id
                             select new LavadaDePago(l.Id, f.Id, f.Numero, f.FechaUtc, l.Lavado, l.Vehiculo, l.Placa, d.ValorPago, f.Estado)).ToListAsync();
        var descuentos = await DescuentosAsync(db.DescuentosPendientes.Where(d => d.PagoAplicadoId == pagoId));
        var reintegros = await ReintegrosAsync(db.ReintegrosPendientes.Where(x => x.PagoAplicadoId == pagoId));
        var reversion = await db.PagosRevertidos.AsNoTracking().FirstOrDefaultAsync(p => p.PagoId == pagoId);
        var creados = (await DescuentosAsync(db.DescuentosPendientes.Where(d => d.PagoRevertidoOrigenId == pagoId)))
            .Concat(await ReintegrosAsync(db.ReintegrosPendientes.Where(x => x.PagoRevertidoOrigenId == pagoId))).OrderBy(a => a.FechaUtc).ToList();
        var anulados = (await DescuentosAsync(db.DescuentosPendientes.Where(d => d.PagoRevertidoAnuloId == pagoId)))
            .Concat(await ReintegrosAsync(db.ReintegrosPendientes.Where(x => x.PagoRevertidoAnuloId == pagoId))).OrderBy(a => a.FechaUtc).ToList();
        var movimientos = await db.MovimientosCaja.AsNoTracking().Where(m => m.PagoId == pagoId).Select(m => new { m.Tipo, m.AperturaId }).ToListAsync();
        var turnos = await Turnos.DeAsync(db, movimientos.Select(m => m.AperturaId).ToHashSet());
        return new DetallePago(pago, lavadas, descuentos, reintegros, reversion, creados, anulados,
            movimientos.Select(m => new TurnoMovimiento(m.Tipo, turnos[m.AperturaId])).ToList());
    }

    // ---------- Revertir (HU-59, HU-60) ----------
    /// <summary>
    /// Revierte un pago (RN-37). El pago pasa a la tabla de revertidos; sus lavadas de facturas no canceladas vuelven a pendientes;
    /// los descuentos y reintegros que aplicó vuelven a pendientes si siguen teniendo razón. Los ajustes que la reversión deja sin
    /// razón se anulan si siguen pendientes o, si ya se aplicaron en otro pago, se compensan con un ajuste contrario por el mismo
    /// monto (RF-142, RF-143, RN-49, CL-25, CL-42, CL-43). Las anulaciones son lógicas. Si el pago salió de la caja hay que decir si
    /// el dinero volvió (<paramref name="volvio"/>): si volvió entra a la caja abierta ahora, y el cierre del pago no cambia (RF-211).
    /// </summary>
    public Task<Resultado> RevertirAsync(int pagoId, string actor, Rol rol, bool? volvio = null) => ConReintentosAsync(async tx =>
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return r.Error("General", SoloAdministrador);
        if (volvio == true) await FacturaService.EsperarFacturasEnCursoAsync(db); // antes de leer, para que la caja no se cierre entretanto
        var pago = await db.PagosLavador.Include(p => p.Lavadas).FirstOrDefaultAsync(p => p.Id == pagoId);
        if (pago is null) return r.Error("General", "El pago no existe.");
        if (pago.Estado == EstadoPago.Revertido) return r.Error("General", YaRevertido);

        AperturaCaja? caja = null;
        if (pago.Origen != OrigenPago.Caja) volvio = null;
        else if (volvio is null) return r.Error("Volvio", FaltaDestino);
        else if (volvio == true)
        {
            caja = await db.Aperturas.AsNoTracking().FirstOrDefaultAsync(a => a.Estado == EstadoApertura.Abierta);
            if (caja is null) return r.Error("Volvio", SinCajaParaDevolver);
        }

        var ahora = clock.GetUtcNow().UtcDateTime;
        var efectos = new Efectos(pago.Id, ahora);
        pago.Estado = EstadoPago.Revertido;
        foreach (var l in pago.Lavadas) l.Vigente = false; // las lavadas de facturas no canceladas vuelven a pendientes
        db.PagosRevertidos.Add(new PagoRevertido
        {
            PagoId = pago.Id, LavadorId = pago.LavadorId, LavadorNombre = pago.LavadorNombre, FechaPagoUtc = pago.FechaUtc, Desde = pago.Desde, Hasta = pago.Hasta,
            MontoBruto = pago.MontoBruto, DescuentosAplicados = pago.DescuentosAplicados, ReintegrosAplicados = pago.ReintegrosAplicados, MontoNeto = pago.MontoNeto,
            RegistradoPor = pago.RegistradoPor, FechaReversionUtc = ahora, RevertidoPor = actor, VolvioALaCaja = volvio,
        });
        if (caja is not null)
            db.MovimientosCaja.Add(new MovimientoCaja
            {
                AperturaId = caja.Id, Tipo = TipoMovimientoCaja.Entrada, Concepto = ConceptoMovimientoCaja.ReversionPago, Monto = pago.MontoNeto,
                PagoId = pago.Id, Detalle = pago.LavadorNombre, Usuario = actor, FechaUtc = ahora,
            });
        await db.SaveChangesAsync(); // a partir de aquí las consultas ven el pago como revertido

        // 1. Lavadas del pago cuya factura se canceló después (HU-60): el descuento que originaron ya no tiene razón.
        var lavadaIds = pago.Lavadas.Select(l => l.FacturaLavadaId).ToList();
        var canceladas = await db.FacturaLavadas.AsNoTracking()
            .Where(l => lavadaIds.Contains(l.Id) && db.Facturas.Any(f => f.Id == l.FacturaId && f.Estado == EstadoFactura.Cancelada))
            .Select(l => l.Id).ToListAsync();
        foreach (var d in await db.DescuentosPendientes.Where(d => d.OrigenFacturaLavadaId != null && canceladas.Contains(d.OrigenFacturaLavadaId.Value)).ToListAsync())
            await InvalidarAsync(d, efectos);

        // 2. Descuentos y reintegros que este pago aplicó (HU-59 criterio 3).
        foreach (var d in await db.DescuentosPendientes.Where(d => d.PagoAplicadoId == pago.Id).ToListAsync())
            await DesaplicarAsync(d, efectos);
        foreach (var x in await db.ReintegrosPendientes.Where(x => x.PagoAplicadoId == pago.Id).ToListAsync())
            await DesaplicarAsync(x, efectos);
        await db.SaveChangesAsync();

        db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Pago.Revertir", "PagoLavador", pago.Id.ToString(),
            JsonSerializer.Serialize(new { estado = nameof(EstadoPago.Vigente) }),
            JsonSerializer.Serialize(new
            {
                estado = nameof(EstadoPago.Revertido), lavador = pago.LavadorId, nombre = pago.LavadorNombre, bruto = pago.MontoBruto,
                descuentos = pago.DescuentosAplicados, reintegros = pago.ReintegrosAplicados, neto = pago.MontoNeto,
                origen = pago.Origen?.ToString(), volvioALaCaja = volvio, apertura = caja?.Id,
                lavadasAPendientes = lavadaIds.Except(canceladas), lavadasCanceladas = canceladas,
                vueltosAPendiente = efectos.VueltosAPendiente, anulados = efectos.Anulados,
                creados = efectos.Creados.Select(a => new { tipo = a is DescuentoPendiente ? "Descuento" : "Reintegro", id = Id(a), monto = Monto(a) }),
            })));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    /// <summary>Lo que hizo una reversión con los ajustes, para la bitácora.</summary>
    private sealed class Efectos(int pagoId, DateTime ahora)
    {
        public int PagoId { get; } = pagoId;
        public DateTime Ahora { get; } = ahora;
        public List<string> VueltosAPendiente { get; } = [];
        public List<string> Anulados { get; } = [];
        public List<object> Creados { get; } = [];
    }

    private static string Clave(object a) => a is DescuentoPendiente d ? $"D{d.Id}" : $"R{((ReintegroPendiente)a).Id}";
    private static int Id(object a) => a is DescuentoPendiente d ? d.Id : ((ReintegroPendiente)a).Id;
    private static decimal Monto(object a) => a is DescuentoPendiente d ? d.Monto : ((ReintegroPendiente)a).Monto;

    /// <summary>
    /// Un ajuste que perdió su razón: si sigue pendiente se anula (CL-25); si ya se aplicó en otro pago se crea uno contrario por
    /// el mismo monto para el pago siguiente (CL-42, CL-43, RN-49). Si ya estaba anulado no hay nada que hacer.
    /// </summary>
    private async Task InvalidarAsync(object ajuste, Efectos e)
    {
        switch (ajuste)
        {
            case DescuentoPendiente { Estado: EstadoAjuste.Pendiente } d:
                d.Estado = EstadoAjuste.Anulado; d.PagoRevertidoAnuloId = e.PagoId; e.Anulados.Add(Clave(d));
                break;
            case ReintegroPendiente { Estado: EstadoAjuste.Pendiente } x:
                x.Estado = EstadoAjuste.Anulado; x.PagoRevertidoAnuloId = e.PagoId; e.Anulados.Add(Clave(x));
                break;
            case DescuentoPendiente { Estado: EstadoAjuste.Aplicado } d:
                var reintegro = new ReintegroPendiente { LavadorId = d.LavadorId, Monto = d.Monto, FechaUtc = e.Ahora, OrigenDescuentoId = d.Id, PagoRevertidoOrigenId = e.PagoId };
                db.ReintegrosPendientes.Add(reintegro);
                await db.SaveChangesAsync();
                e.Creados.Add(reintegro);
                break;
            case ReintegroPendiente { Estado: EstadoAjuste.Aplicado } x:
                var descuento = new DescuentoPendiente { LavadorId = x.LavadorId, Monto = x.Monto, FechaUtc = e.Ahora, OrigenReintegroId = x.Id, PagoRevertidoOrigenId = e.PagoId };
                db.DescuentosPendientes.Add(descuento);
                await db.SaveChangesAsync();
                e.Creados.Add(descuento);
                break;
        }
    }

    /// <summary>
    /// Un ajuste que aplicó el pago que se revierte: vuelve a pendiente si sigue teniendo razón (S-28) y si no se anula (CL-43).
    /// En los dos casos deja de estar aplicado, así que los ajustes contrarios que nacieron de él pierden su razón.
    /// </summary>
    private async Task DesaplicarAsync(object ajuste, Efectos e)
    {
        var vigente = await TieneRazonAsync(ajuste);
        switch (ajuste)
        {
            case DescuentoPendiente d:
                d.PagoAplicadoId = null;
                d.Estado = vigente ? EstadoAjuste.Pendiente : EstadoAjuste.Anulado;
                if (!vigente) d.PagoRevertidoAnuloId = e.PagoId;
                foreach (var hijo in await db.ReintegrosPendientes.Where(x => x.OrigenDescuentoId == d.Id && x.Estado != EstadoAjuste.Anulado).ToListAsync())
                    await InvalidarAsync(hijo, e);
                break;
            case ReintegroPendiente x:
                x.PagoAplicadoId = null;
                x.Estado = vigente ? EstadoAjuste.Pendiente : EstadoAjuste.Anulado;
                if (!vigente) x.PagoRevertidoAnuloId = e.PagoId;
                foreach (var hijo in await db.DescuentosPendientes.Where(d => d.OrigenReintegroId == x.Id && d.Estado != EstadoAjuste.Anulado).ToListAsync())
                    await InvalidarAsync(hijo, e);
                break;
        }
        (vigente ? e.VueltosAPendiente : e.Anulados).Add(Clave(ajuste));
    }

    /// <summary>
    /// Si un ajuste sigue teniendo razón. El descuento de una lavada cancelada la tiene mientras la lavada siga pagada en un pago
    /// vigente; un ajuste contrario la tiene mientras el ajuste del que nació siga aplicado. Un descuento sin origen registrado
    /// conserva su razón y vuelve a pendiente, como pide S-28.
    /// </summary>
    private async Task<bool> TieneRazonAsync(object ajuste) => ajuste switch
    {
        DescuentoPendiente { OrigenFacturaLavadaId: { } lavadaId } => await db.PagoLavadorLavadas.AnyAsync(l => l.FacturaLavadaId == lavadaId && l.Vigente),
        DescuentoPendiente { OrigenReintegroId: { } reintegroId } => (await db.ReintegrosPendientes.FirstAsync(x => x.Id == reintegroId)).Estado == EstadoAjuste.Aplicado,
        ReintegroPendiente x => (await db.DescuentosPendientes.FirstAsync(d => d.Id == x.OrigenDescuentoId)).Estado == EstadoAjuste.Aplicado,
        _ => true,
    };

    // ---------- Soporte ----------
    private Task<LavadorOpcion?> LavadorActivoAsync(int lavadorId) =>
        db.Usuarios.AsNoTracking().Where(u => u.Id == lavadorId && u.Rol == Rol.Lavador && u.Activo)
            .Select(u => new LavadorOpcion(u.Id, u.Nombre, u.NombreUsuario, u.Activo)).FirstOrDefaultAsync();

    /// <summary>
    /// Lavadas del lavador con factura dentro del periodo, no pagadas y no canceladas (RF-79, CL-24), y todos sus descuentos y
    /// reintegros pendientes (RF-126). La fecha de una lavada es la de su factura (S-14).
    /// </summary>
    private async Task<CalculoPago> CalcularParaAsync(LavadorOpcion lavador, Periodo periodo)
    {
        var (desde, hasta) = (periodo.DesdeUtc, periodo.HastaExclusivoUtc);
        var lavadas = await (from l in db.FacturaLavadas.AsNoTracking()
                             where l.LavadorId == lavador.Id
                             join f in db.Facturas.AsNoTracking() on l.FacturaId equals f.Id
                             where f.Estado != EstadoFactura.Cancelada && f.FechaUtc >= desde && f.FechaUtc < hasta
                                   && !db.PagoLavadorLavadas.Any(d => d.FacturaLavadaId == l.Id && d.Vigente)
                             orderby f.FechaUtc, l.Id
                             select new LavadaDePago(l.Id, f.Id, f.Numero, f.FechaUtc, l.Lavado, l.Vehiculo, l.Placa, l.ValorPago, f.Estado)).ToListAsync();
        var descuentos = await DescuentosAsync(db.DescuentosPendientes.Where(d => d.LavadorId == lavador.Id && d.Estado == EstadoAjuste.Pendiente));
        var reintegros = await ReintegrosAsync(db.ReintegrosPendientes.Where(x => x.LavadorId == lavador.Id && x.Estado == EstadoAjuste.Pendiente));
        var creditos = await CobroService.DeFacturasAsync(db, lavadas.Select(l => l.FacturaId).Distinct().ToList());
        lavadas = lavadas.Select(l => l with { SinCobrar = creditos.GetValueOrDefault(l.FacturaId) is { } c && (c.Saldo > 0 || c.EsIncobrable) }).ToList();
        return new CalculoPago(lavador, periodo, lavadas, descuentos, reintegros);
    }

    private async Task<List<AjusteVista>> DescuentosAsync(IQueryable<DescuentoPendiente> q) =>
        (await (from d in q.AsNoTracking()
                join l in db.FacturaLavadas.AsNoTracking() on d.OrigenFacturaLavadaId equals (int?)l.Id into ls
                from l in ls.DefaultIfEmpty()
                join f in db.Facturas.AsNoTracking() on (int?)l.FacturaId equals (int?)f.Id into fs
                from f in fs.DefaultIfEmpty()
                orderby d.FechaUtc, d.Id
                select new { d.Id, d.Monto, d.Estado, d.FechaUtc, d.OrigenReintegroId, d.PagoRevertidoOrigenId, Numero = (int?)f.Numero, Lavado = l.Lavado, Vehiculo = l.Vehiculo })
            .ToListAsync())
        .Select(d => new AjusteVista(TipoAjuste.Descuento, d.Id, d.Monto, d.Estado, d.FechaUtc, d.Numero is { } n
            ? $"Lavada ya pagada de la factura cancelada {n:D8} ({d.Lavado} × {d.Vehiculo})"
            : $"Reverso del reintegro n.º {d.OrigenReintegroId}, que ya se había sumado (pago n.º {d.PagoRevertidoOrigenId} revertido)"))
        .ToList();

    private static async Task<List<AjusteVista>> ReintegrosAsync(IQueryable<ReintegroPendiente> q) =>
        (await q.AsNoTracking().OrderBy(x => x.FechaUtc).ThenBy(x => x.Id).ToListAsync())
        .Select(x => new AjusteVista(TipoAjuste.Reintegro, x.Id, x.Monto, x.Estado, x.FechaUtc,
            $"Devolución del descuento n.º {x.OrigenDescuentoId}, que ya se había restado (pago n.º {x.PagoRevertidoOrigenId} revertido)"))
        .ToList();

    /// <summary>
    /// Ejecuta la operación en una transacción (con la estrategia de reintentos del proveedor). Si dos administradores tocan a la
    /// vez el mismo pago o los mismos ajustes, se reintenta con los datos nuevos; el registro entonces detecta que el cálculo
    /// cambió y no registra nada. Si la base rechaza la operación (una lavada ya pagada), se informa sin dejar nada a medias.
    /// </summary>
    private async Task<Resultado> ConReintentosAsync(Func<IDbContextTransaction, Task<Resultado>> operacion, string conflicto = "El pago cambió mientras se procesaba la operación. Recargue la página y revise su estado.")
    {
        for (var intento = 1; ; intento++)
        {
            db.ChangeTracker.Clear();
            try
            {
                var r = await db.EnTransaccionAsync(operacion);
                if (!r.Ok) db.ChangeTracker.Clear(); // lo que se alcanzó a guardar se revirtió con la transacción
                return r;
            }
            catch (DbUpdateConcurrencyException) when (intento < MaxIntentos) { await BaseDatos.EsperarReintentoAsync(intento); }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                return new Resultado().Error("General", conflicto);
            }
        }
    }
}
