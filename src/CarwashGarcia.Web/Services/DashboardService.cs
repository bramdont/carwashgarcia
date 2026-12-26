using System.Globalization;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

/// <summary>Opción del selector de periodo del dashboard (RF-146): los días cuentan el de hoy (RN-40).</summary>
public record PeriodoDashboard(string Clave, string Texto, string Etiqueta, int Dias)
{
    public Periodo Aplicar(DateOnly hoy) => new(hoy.AddDays(-(Dias - 1)), hoy);
}

public record LavadasDeTipo(string Tipo, int Cantidad);

/// <summary>DSH-03: la apertura abierta, su fondo inicial y el efectivo esperado (RF-149, RF-122).</summary>
public record CajaActual(int AperturaId, Turno Turno, DateTime AperturaUtc, decimal FondoInicial, decimal EfectivoEsperado);

/// <summary>DSH-04: lo pendiente de pagar a los lavadores; los descuentos y reintegros van aparte, sin restar (RF-150, CL-50).</summary>
public record PorPagarLavadores(decimal Bruto, int Lavadas, decimal Descuentos, decimal Reintegros);

/// <summary>DSH-04: lo pagado a los lavadores en el periodo, sin los pagos revertidos, y cuánto salió de la caja (RF-213).</summary>
public record PagadoLavadores(decimal Total, decimal DeCaja);

/// <summary>DSH-05: solicitudes de cancelación y cierres pendientes; los atrasados son parte de los cierres (RF-151, RF-141).</summary>
public record PendientesAprobacion(int Cancelaciones, int Cierres, int Atrasados)
{
    public int Total => Cancelaciones + Cierres;
}

public record ProductoNegativo(int Id, string Nombre, int Existencias);

/// <summary>DSH-06: cantidad de productos activos en negativo y los 3 más negativos (RF-152).</summary>
public record ExistenciasNegativas(int Cantidad, List<ProductoNegativo> Primeros);

/// <summary>Todo lo que muestra el dashboard. Los elementos de periodo dependen de <see cref="Opcion"/>; los de estado actual no.</summary>
public record DatosDashboard(PeriodoDashboard Opcion, Periodo Periodo, DateOnly Hoy,
    ResumenVentas Ventas, int Lavadas, List<LavadasDeTipo> LavadasPorTipo,
    CajaActual? Caja, PorPagarLavadores PorPagar, PendientesAprobacion Pendientes, ExistenciasNegativas Negativos)
{
    /// <summary>Lo pagado a los lavadores en el periodo, que acompaña a DSH-04 (HU-103).</summary>
    public PagadoLavadores Pagado { get; init; } = new(0, 0);
    /// <summary>DSH-12: lo que deben los clientes ahora (HU-111).</summary>
    public TotalPorCobrar PorCobrar { get; init; } = new(0, 0, 0, 0);
    /// <summary>Lo cobrado de deudas en el periodo, que acompaña a DSH-12. No es venta: se vendió el día de su factura (RN-70).</summary>
    public decimal Cobrado { get; init; }
    /// <summary>Lo que se dio por incobrable en el periodo (HU-114).</summary>
    public decimal Perdido { get; init; }
    /// <summary>Datos de DSH-07 a DSH-11 (HU-82 a HU-85 y HU-92).</summary>
    public GraficosDashboard? Graficos { get; init; }
}

/// <summary>
/// Dashboard del administrador (EP-13, HU-76 a HU-81). Solo consulta y todo se calcula al momento (S-57). Las ventas salen del
/// servicio único <see cref="VentasService"/> (RNF-33); la caja, del mismo cálculo del cierre (RF-122). Exclusivo del administrador:
/// el rol se valida aquí, en cada consulta, además de en la página (RF-158, RNF-29, CL-46).
/// </summary>
public class DashboardService(AppDbContext db, TimeProvider clock)
{
    public const string SoloAdministrador = "Solo el administrador puede ver el dashboard.";
    public const int MaxNegativos = 3;

    public static readonly PeriodoDashboard Hoy = new("hoy", "Hoy", "HOY", 1);
    public static readonly PeriodoDashboard Dias7 = new("7d", "Últimos 7 días", "7 DÍAS", 7);
    public static readonly PeriodoDashboard Dias30 = new("30d", "Últimos 30 días", "30 DÍAS", 30);
    public static readonly PeriodoDashboard[] Periodos = [Hoy, Dias7, Dias30];

    /// <summary>La opción pedida; si falta o no existe, Hoy (el periodo por defecto).</summary>
    public static PeriodoDashboard Opcion(string? clave) => Periodos.FirstOrDefault(p => p.Clave == clave) ?? Hoy;

    public async Task<(Resultado Resultado, DatosDashboard? Datos)> CalcularAsync(string? periodo, Rol rol)
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return (r.Error("General", SoloAdministrador), null);

        var hoy = Periodo.Hoy(clock);
        var opcion = Opcion(periodo);
        var rango = opcion.Aplicar(hoy);
        var ventas = new VentasService(db);
        var cobros = new CobroService(db, clock);
        var resumen = await ventas.CalcularAsync(rango);
        var (lavadas, porTipo) = await LavadasAsync(ventas, rango);

        return (r, new DatosDashboard(opcion, rango, hoy, resumen, lavadas, porTipo,
            await CajaAsync(), await PorPagarAsync(), await PendientesAsync(), await NegativosAsync())
        {
            Pagado = await PagadoAsync(rango),
            PorCobrar = await cobros.TotalAsync(),
            Cobrado = await cobros.CobradoAsync(rango),
            Perdido = await cobros.PerdidoAsync(rango),
            Graficos = await DashboardGraficos.CalcularAsync(db, clock, opcion, rango, hoy, resumen),
        });
    }

    // ---------- DSH-02 ----------
    /// <summary>Lavadas de facturas no canceladas del periodo y su desglose por tipo, en el orden del catálogo (RF-148).</summary>
    private async Task<(int Total, List<LavadasDeTipo> PorTipo)> LavadasAsync(VentasService ventas, Periodo rango)
    {
        var conteo = await (from l in db.FacturaLavadas.AsNoTracking()
                            join f in ventas.DelPeriodo(rango) on l.FacturaId equals f.Id
                            group l by l.TipoLavadoId into g
                            select new { TipoId = g.Key, Cantidad = g.Count() }).ToListAsync();
        var tipos = await db.TiposLavado.AsNoTracking().OrderBy(t => t.Id).Select(t => new { t.Id, t.Nombre }).ToListAsync();
        var porTipo = conteo
            .Select(c => new { Orden = tipos.FindIndex(t => t.Id == c.TipoId), c.TipoId, c.Cantidad })
            .OrderBy(c => c.Orden < 0 ? int.MaxValue : c.Orden).ThenBy(c => c.TipoId)
            .Select(c => new LavadasDeTipo(c.Orden < 0 ? "Otro" : tipos[c.Orden].Nombre, c.Cantidad))
            .ToList();
        return (porTipo.Sum(t => t.Cantidad), porTipo);
    }

    // ---------- DSH-03 ----------
    /// <summary>
    /// La apertura abierta: la que todavía no tiene un cierre enviado. Si su cierre ya se envió (pendiente, aprobado o rechazado)
    /// cuenta como cerrada (RF-149, CL-49, v15). El efectivo esperado incluye las facturas de todos los días de la apertura.
    /// </summary>
    private async Task<CajaActual?> CajaAsync()
    {
        var apertura = await db.Aperturas.AsNoTracking().FirstOrDefaultAsync(a => a.Estado == EstadoApertura.Abierta);
        if (apertura is null) return null;
        var resumen = (await new CierreService(db, clock).ResumenAsync(apertura.Id))!;
        return new CajaActual(apertura.Id, (await Turnos.DeAsync(db, [apertura.Id]))[apertura.Id], apertura.FechaUtc, apertura.FondoInicial, resumen.EfectivoEsperado);
    }

    // ---------- DSH-04 ----------
    /// <summary>
    /// Lavadas pendientes de pago de todos los lavadores, también los inactivos (CL-27): de facturas no canceladas y sin un pago
    /// vigente, con su valor de pago congelado (CL-26). Los descuentos y reintegros pendientes se suman aparte (RF-150).
    /// </summary>
    private async Task<PorPagarLavadores> PorPagarAsync()
    {
        var pendientes = await (from l in db.FacturaLavadas.AsNoTracking()
                                where db.Facturas.Any(f => f.Id == l.FacturaId && f.Estado != EstadoFactura.Cancelada)
                                      && !db.PagoLavadorLavadas.Any(d => d.FacturaLavadaId == l.Id && d.Vigente)
                                select l.ValorPago).ToListAsync();
        var descuentos = await db.DescuentosPendientes.AsNoTracking().Where(d => d.Estado == EstadoAjuste.Pendiente).Select(d => d.Monto).ToListAsync();
        var reintegros = await db.ReintegrosPendientes.AsNoTracking().Where(x => x.Estado == EstadoAjuste.Pendiente).Select(x => x.Monto).ToListAsync();
        return new PorPagarLavadores(Dinero.DosDecimales(pendientes.Sum()), pendientes.Count,
            Dinero.DosDecimales(descuentos.Sum()), Dinero.DosDecimales(reintegros.Sum()));
    }

    /// <summary>Neto de los pagos vigentes registrados en el periodo, y la parte que salió de la caja (RF-213).</summary>
    private async Task<PagadoLavadores> PagadoAsync(Periodo rango)
    {
        var (desde, hasta) = (rango.DesdeUtc, rango.HastaExclusivoUtc);
        var pagos = await db.PagosLavador.AsNoTracking().Where(p => p.Estado == EstadoPago.Vigente && p.FechaUtc >= desde && p.FechaUtc < hasta)
            .Select(p => new { p.MontoNeto, p.Origen }).ToListAsync();
        return new PagadoLavadores(Dinero.DosDecimales(pagos.Sum(p => p.MontoNeto)),
            Dinero.DosDecimales(pagos.Where(p => p.Origen == OrigenPago.Caja).Sum(p => p.MontoNeto)));
    }

    // ---------- DSH-05 ----------
    /// <summary>Cancelaciones pendientes, cierres pendientes y cuántos de ellos están atrasados: más de 24 h desde su primer envío (RN-48).</summary>
    private async Task<PendientesAprobacion> PendientesAsync()
    {
        var cancelaciones = await db.SolicitudesCancelacion.CountAsync(s => s.Estado == EstadoSolicitud.Pendiente);
        var cierres = await new CierreService(db, clock).PendientesAsync();
        return new PendientesAprobacion(cancelaciones, cierres.Count, cierres.Count(c => c.Atrasado));
    }

    // ---------- DSH-06 ----------
    /// <summary>
    /// Productos activos con existencias negativas: la cantidad y los 3 más negativos, del más negativo al menos negativo y, si
    /// empatan, por nombre de la A a la Z (RF-152, v15).
    /// </summary>
    private async Task<ExistenciasNegativas> NegativosAsync()
    {
        var negativos = await db.Productos.AsNoTracking().Where(p => p.Activo && p.Existencias < 0)
            .Select(p => new ProductoNegativo(p.Id, p.Nombre, p.Existencias)).ToListAsync();
        var nombres = StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.IgnoreCase);
        var primeros = negativos.OrderBy(p => p.Existencias).ThenBy(p => p.Nombre, nombres).ThenBy(p => p.Id).Take(MaxNegativos).ToList();
        return new ExistenciasNegativas(negativos.Count, primeros);
    }
}

/// <summary>Formatos del dashboard (RNF-30, v15): RD$ sin espacio, separador de miles y 2 decimales; existencias con el signo menos tipográfico.</summary>
public static class DashboardFormato
{
    private static readonly string[] Dias = ["domingo", "lunes", "martes", "miércoles", "jueves", "viernes", "sábado"];

    /// <summary>Monto en RD$ sin espacio entre el prefijo y la cifra, por ejemplo RD$1,250.00.</summary>
    public static string Monto(decimal v) => (v < 0 ? "-" : "") + "RD$" + Math.Abs(v).ToString("N2", CultureInfo.InvariantCulture);

    /// <summary>Existencias con el signo menos (−), por ejemplo −3.</summary>
    public static string Existencias(int n) => n < 0 ? "−" + (-n).ToString(CultureInfo.InvariantCulture) : n.ToString(CultureInfo.InvariantCulture);

    /// <summary>Nombre del día en español, sin depender de la cultura instalada en el servidor.</summary>
    public static string DiaSemana(DateOnly dia) => Dias[(int)dia.DayOfWeek];
}
