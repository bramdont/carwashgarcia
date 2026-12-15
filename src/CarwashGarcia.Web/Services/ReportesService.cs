using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

/// <summary>Un reporte del catálogo de la sección 5.12 que ya se puede abrir.</summary>
public record ReporteInfo(string Id, string Nombre, string Pregunta, string Pagina, string Icono);

/// <summary>
/// Reportes del módulo (sección 5.12) que ya existen. El dashboard solo muestra el enlace a un reporte que está aquí (HU-88 CA-4),
/// así que agregar uno nuevo es agregarlo a <see cref="Disponibles"/>. Por ahora: REP-01, REP-05 y REP-06, los que usa HU-88.
/// </summary>
public static class CatalogoReportes
{
    public const string Inicio = "/Reportes/Index";

    public static readonly ReporteInfo VentasDiarias = new("REP-01", "Ventas diarias por método de pago",
        "¿Cuánto se vendió cada día, cuánto en lavadas y en productos, y cómo se cobró?", "/Reportes/VentasDiarias", "bar_chart");
    public static readonly ReporteInfo Cierres = new("REP-05", "Cierres de caja y diferencias",
        "¿Cuadró la caja? ¿Qué cierres están pendientes, rechazados o atrasados?", "/Reportes/Cierres", "account_balance");
    public static readonly ReporteInfo LavadasPorLavador = new("REP-06", "Lavadas por lavador",
        "¿Cuántas lavadas hizo cada lavador y cuánto generó en valor de pago?", "/Reportes/LavadasPorLavador", "groups");

    public static readonly ReporteInfo[] Disponibles = [VentasDiarias, Cierres, LavadasPorLavador];

    public static bool Disponible(string id) => Disponibles.Any(r => r.Id == id);
    /// <summary>Hay módulo de reportes cuando existe al menos un reporte (RF-160, HU-76 CA-7, HU-88 CA-4).</summary>
    public static bool HayModulo => Disponibles.Length > 0;

    /// <summary>Fecha de un enlace a un reporte: yyyy-MM-dd, la que entiende el selector de periodo.</summary>
    public static string Fecha(DateOnly dia) => dia.ToString("yyyy-MM-dd");
}

/// <summary>Una opción de una lista de filtro; los inactivos o dados de baja se muestran marcados (RF-163).</summary>
public record OpcionFiltro(string Valor, string Texto, bool Activo = true);

// ---------- REP-01 Ventas diarias por método de pago ----------

/// <summary>
/// Un día de REP-01. Lavadas y productos van sin ITBIS para que la fila cuadre: lavadas + productos + ITBIS = total. Los montos
/// con ITBIS son los de las barras, iguales a DSH-07.
/// </summary>
public record VentasDelDia(DateOnly Dia, int Facturas, decimal Lavadas, decimal Productos, decimal Itbis,
    decimal Efectivo, decimal Tarjeta, decimal Transferencia, decimal LavadasConItbis, decimal ProductosConItbis)
{
    public decimal Total => Efectivo + Tarjeta + Transferencia;
}

public record ReporteVentas(Periodo Periodo, List<VentasDelDia> Dias)
{
    public VentasDelDia Totales => new(Periodo.Hasta, Dias.Sum(d => d.Facturas), Dias.Sum(d => d.Lavadas), Dias.Sum(d => d.Productos),
        Dias.Sum(d => d.Itbis), Dias.Sum(d => d.Efectivo), Dias.Sum(d => d.Tarjeta), Dias.Sum(d => d.Transferencia),
        Dias.Sum(d => d.LavadasConItbis), Dias.Sum(d => d.ProductosConItbis));
}

// ---------- REP-05 Cierres de caja y diferencias ----------

public record CierreReporte(int CierreId, int AperturaId, DateTime AperturaUtc, string AperturaUsuario, DateTime FechaEnvioUtc,
    string Cajero, decimal FondoInicial, decimal TotalGeneral, decimal TotalEfectivo, decimal TotalTarjeta, decimal TotalTransferencia,
    decimal EfectivoEsperado, decimal ConteoFisico, decimal Diferencia, string? Comentario, EstadoCierre Estado, bool Atrasado,
    string? ResueltoPor, DateTime? FechaResolucionUtc);

public record ReporteCierres(Periodo Periodo, List<CierreReporte> Cierres)
{
    public decimal Sobrantes => Cierres.Where(c => c.Diferencia > 0).Sum(c => c.Diferencia);
    /// <summary>Suma de los faltantes, en positivo.</summary>
    public decimal Faltantes => -Cierres.Where(c => c.Diferencia < 0).Sum(c => c.Diferencia);
}

// ---------- REP-06 Lavadas por lavador ----------

public record LavadorReporte(int LavadorId, string Nombre, bool Activo, int Lavadas, decimal ValorPago, int Pagadas, int Pendientes);

public record LavadaCanceladaReporte(int LavadorId, string Lavador, DateTime FechaUtc, int FacturaId, string Factura, string Lavado,
    string Vehiculo, decimal ValorPago, string? Motivo);

public record ReporteLavadas(Periodo Periodo, List<LavadorReporte> Lavadores, List<LavadaCanceladaReporte> Canceladas);

/// <summary>
/// Reportes del administrador (sección 5.12, RF-160 a RF-165). Solo consultan y se calculan al momento. Las ventas salen de las
/// mismas facturas que el dashboard (<see cref="VentasService.DelPeriodo"/>, RNF-33), así que REP-01 con el periodo del dashboard
/// da los mismos totales que DSH-01, DSH-07 y DSH-08, y REP-06 las mismas lavadas que DSH-09. Exclusivo del administrador: el rol
/// se valida aquí, además de en la carpeta /Reportes.
/// La exportación a PDF y Excel (RF-166 a RF-171) todavía no está.
/// </summary>
public class ReportesService(AppDbContext db, TimeProvider clock)
{
    public const string SoloAdministrador = "Solo el administrador puede consultar los reportes.";

    public static readonly (MetodoPago Metodo, string Nombre)[] Metodos = DashboardGraficos.Metodos;

    private static Resultado Validar(Periodo periodo, Rol rol)
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return r.Error("General", SoloAdministrador);
        if (!periodo.Valido) r.Error("Periodo", Periodo.RangoInvalido);
        return r;
    }

    // ---------- Listas de los filtros (RF-163) ----------

    /// <summary>Cajeros y administradores (los dos facturan y envían cierres), con los inactivos marcados.</summary>
    public Task<List<OpcionFiltro>> CajerosAsync() =>
        db.Usuarios.AsNoTracking().Where(u => u.Rol == Rol.Cajero || u.Rol == Rol.Administrador)
            .OrderBy(u => u.Nombre).Select(u => new OpcionFiltro(u.NombreUsuario, u.Nombre, u.Activo)).ToListAsync();

    public Task<List<OpcionFiltro>> LavadoresAsync() =>
        db.Usuarios.AsNoTracking().Where(u => u.Rol == Rol.Lavador)
            .OrderBy(u => u.Nombre).Select(u => new OpcionFiltro(u.Id.ToString(), u.Nombre, u.Activo)).ToListAsync();

    public Task<List<OpcionFiltro>> TiposLavadoAsync() =>
        db.TiposLavado.AsNoTracking().OrderBy(t => t.Nombre).Select(t => new OpcionFiltro(t.Id.ToString(), t.Nombre, true)).ToListAsync();

    public Task<List<OpcionFiltro>> TiposVehiculoAsync() =>
        db.TiposVehiculo.AsNoTracking().OrderBy(t => t.Nombre).Select(t => new OpcionFiltro(t.Id.ToString(), t.Nombre, true)).ToListAsync();

    // ---------- REP-01 ----------

    /// <summary>
    /// REP-01: un renglón por día del periodo (también los días sin ventas), con facturas no canceladas, filtradas por método de
    /// pago y cajero cuando se eligen (RF-164). El día es el de la factura en hora local (S-56).
    /// </summary>
    public async Task<(Resultado Resultado, ReporteVentas? Reporte)> VentasDiariasAsync(Periodo periodo, MetodoPago? metodo, string? cajero, Rol rol)
    {
        var r = Validar(periodo, rol);
        if (!r.Ok) return (r, null);

        var facturas = new VentasService(db).DelPeriodo(periodo);
        if (metodo is { } m) facturas = facturas.Where(f => f.MetodoPago == m);
        if (!string.IsNullOrWhiteSpace(cajero)) facturas = facturas.Where(f => f.CajeroUsuario == cajero);

        // Se suma en memoria: SQLite no suma decimales en la base.
        var cabeceras = await facturas.Select(f => new { f.Id, f.FechaUtc, f.MetodoPago, f.Itbis, f.Total }).ToListAsync();
        var lavadas = await (from l in db.FacturaLavadas.AsNoTracking()
                             join f in facturas on l.FacturaId equals f.Id
                             select new { l.FacturaId, l.PrecioBase, l.Itbis }).ToListAsync();
        var productos = await (from p in db.FacturaProductos.AsNoTracking()
                               join f in facturas on p.FacturaId equals f.Id
                               select new { p.FacturaId, p.PrecioBase, p.Cantidad, p.Itbis }).ToListAsync();
        var dia = cabeceras.ToDictionary(f => f.Id, f => VentasService.DiaLocal(f.FechaUtc));

        var dias = new List<VentasDelDia>();
        for (var d = periodo.Desde; d <= periodo.Hasta; d = d.AddDays(1))
        {
            var hoy = d;
            var fs = cabeceras.Where(f => dia[f.Id] == hoy).ToList();
            var ls = lavadas.Where(x => dia[x.FacturaId] == hoy).ToList();
            var ps = productos.Where(x => dia[x.FacturaId] == hoy).ToList();
            decimal PorMetodo(MetodoPago mp) => Dinero.DosDecimales(fs.Where(f => f.MetodoPago == mp).Sum(f => f.Total));
            dias.Add(new VentasDelDia(hoy, fs.Count,
                Dinero.DosDecimales(ls.Sum(x => x.PrecioBase)),
                Dinero.DosDecimales(ps.Sum(x => x.PrecioBase * x.Cantidad)),
                Dinero.DosDecimales(fs.Sum(f => f.Itbis)),
                PorMetodo(MetodoPago.Efectivo), PorMetodo(MetodoPago.Tarjeta), PorMetodo(MetodoPago.Transferencia),
                Dinero.DosDecimales(ls.Sum(x => x.PrecioBase + x.Itbis)),
                Dinero.DosDecimales(ps.Sum(x => x.PrecioBase * x.Cantidad + x.Itbis))));
        }
        return (r, new ReporteVentas(periodo, dias));
    }

    // ---------- REP-05 ----------

    /// <summary>
    /// REP-05: los cierres cuya apertura es del periodo, del más reciente al más antiguo. El periodo se toma por la fecha de la
    /// apertura, la misma que muestra DSH-10 en cada cierre, para que el clic en un cierre de DSH-10 lo encuentre aunque se haya
    /// enviado días después (RF-157 v15). Un cierre rechazado y su cierre rehecho son filas propias (CL-53); «atrasado» es el de
    /// RF-141 (pendiente con más de 24 h desde su primer envío).
    /// </summary>
    public async Task<(Resultado Resultado, ReporteCierres? Reporte)> CierresAsync(Periodo periodo, EstadoCierre? estado, string? cajero,
        bool soloConDiferencia, bool soloAtrasados, Rol rol)
    {
        var r = Validar(periodo, rol);
        if (!r.Ok) return (r, null);

        var (desde, hasta) = (periodo.DesdeUtc, periodo.HastaExclusivoUtc);
        var consulta = from c in db.Cierres.AsNoTracking()
                       join a in db.Aperturas.AsNoTracking() on c.AperturaId equals a.Id
                       where a.FechaUtc >= desde && a.FechaUtc < hasta
                       select new { c, AperturaUtc = a.FechaUtc, AperturaUsuario = a.Usuario };
        if (estado is { } e) consulta = consulta.Where(x => x.c.Estado == e);
        if (!string.IsNullOrWhiteSpace(cajero)) consulta = consulta.Where(x => x.c.Cajero == cajero);
        var filas = await consulta.ToListAsync();

        var usuarios = filas.Select(f => f.c.Cajero).Distinct().ToList();
        var nombres = await db.Usuarios.AsNoTracking().Where(u => usuarios.Contains(u.NombreUsuario))
            .ToDictionaryAsync(u => u.NombreUsuario, u => u.Nombre);
        var ahora = clock.GetUtcNow().UtcDateTime;

        var cierres = filas
            .Select(x => new CierreReporte(x.c.Id, x.c.AperturaId, x.AperturaUtc, x.AperturaUsuario, x.c.FechaEnvioUtc,
                nombres.GetValueOrDefault(x.c.Cajero) is { Length: > 0 } n ? n : x.c.Cajero,
                x.c.FondoInicial, x.c.TotalGeneral, x.c.TotalEfectivo, x.c.TotalTarjeta, x.c.TotalTransferencia, x.c.EfectivoEsperado,
                x.c.ConteoFisico, x.c.Diferencia, x.c.Comentario, x.c.Estado,
                x.c.Estado == EstadoCierre.Pendiente && CierreService.EsAtrasado(x.c.PrimerEnvioUtc, ahora),
                x.c.ResueltoPor, x.c.FechaResolucionUtc))
            .Where(c => !soloConDiferencia || c.Diferencia != 0)
            .Where(c => !soloAtrasados || c.Atrasado)
            .OrderByDescending(c => c.AperturaUtc).ThenByDescending(c => c.CierreId)
            .ToList();
        return (r, new ReporteCierres(periodo, cierres));
    }

    // ---------- REP-06 ----------

    /// <summary>
    /// REP-06: lavadas de facturas no canceladas del periodo por lavador, de mayor a menor (empate por nombre), con el valor de pago
    /// congelado, cuántas están pagadas y cuántas pendientes. Con <paramref name="incluirCanceladas"/>, las lavadas de facturas
    /// canceladas van aparte con su motivo y no suman.
    /// </summary>
    public async Task<(Resultado Resultado, ReporteLavadas? Reporte)> LavadasPorLavadorAsync(Periodo periodo, int? lavadorId,
        int? tipoLavadoId, int? tipoVehiculoId, bool incluirCanceladas, Rol rol)
    {
        var r = Validar(periodo, rol);
        if (!r.Ok) return (r, null);

        var (desde, hasta) = (periodo.DesdeUtc, periodo.HastaExclusivoUtc);
        var consulta = from l in db.FacturaLavadas.AsNoTracking()
                       join f in db.Facturas.AsNoTracking() on l.FacturaId equals f.Id
                       where f.FechaUtc >= desde && f.FechaUtc < hasta
                       select new { l, f };
        if (!incluirCanceladas) consulta = consulta.Where(x => x.f.Estado != EstadoFactura.Cancelada);
        if (lavadorId is { } lid) consulta = consulta.Where(x => x.l.LavadorId == lid);
        if (tipoLavadoId is { } tl) consulta = consulta.Where(x => x.l.TipoLavadoId == tl);
        if (tipoVehiculoId is { } tv) consulta = consulta.Where(x => x.l.TipoVehiculoId == tv);

        var filas = await consulta.Select(x => new
        {
            x.l.Id, x.l.LavadorId, x.l.LavadorNombre, x.l.ValorPago, x.l.Lavado, x.l.Vehiculo,
            x.f.FechaUtc, FacturaId = x.f.Id, x.f.Numero,
            Cancelada = x.f.Estado == EstadoFactura.Cancelada,
            Pagada = db.PagoLavadorLavadas.Any(d => d.FacturaLavadaId == x.l.Id && d.Vigente),
            Motivo = db.Cancelaciones.Where(c => c.FacturaId == x.f.Id).Select(c => c.Motivo).FirstOrDefault(),
        }).ToListAsync();

        var ids = filas.Select(f => f.LavadorId).Distinct().ToList();
        var lavadores = await db.Usuarios.AsNoTracking().Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.Nombre, u.Activo }).ToDictionaryAsync(u => u.Id);
        string Nombre(int id, string congelado) => lavadores.GetValueOrDefault(id)?.Nombre is { Length: > 0 } n ? n : congelado;

        var porLavador = filas.Where(f => !f.Cancelada).GroupBy(f => f.LavadorId)
            .Select(g => new LavadorReporte(g.Key, Nombre(g.Key, g.First().LavadorNombre), lavadores.GetValueOrDefault(g.Key)?.Activo ?? false,
                g.Count(), Dinero.DosDecimales(g.Sum(x => x.ValorPago)), g.Count(x => x.Pagada), g.Count(x => !x.Pagada)))
            .OrderByDescending(x => x.Lavadas).ThenBy(x => x.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var canceladas = filas.Where(f => f.Cancelada)
            .OrderByDescending(f => f.FechaUtc).ThenByDescending(f => f.Id)
            .Select(f => new LavadaCanceladaReporte(f.LavadorId, Nombre(f.LavadorId, f.LavadorNombre), f.FechaUtc, f.FacturaId,
                f.Numero.ToString("D8"), f.Lavado, f.Vehiculo, f.ValorPago, f.Motivo))
            .ToList();
        return (r, new ReporteLavadas(periodo, porLavador, canceladas));
    }
}
