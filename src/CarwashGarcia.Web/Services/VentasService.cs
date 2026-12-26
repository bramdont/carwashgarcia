using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

/// <summary>
/// Totales de un conjunto de facturas no canceladas: al contado por método de pago (RF-69, RF-70) y a crédito (RN-70). Lo vendido a
/// crédito es venta del día en que se facturó, aunque se cobre después; los cobros no son ventas y van aparte (<see cref="CobroService"/>).
/// </summary>
public record TotalesVentas(int Facturas, decimal Efectivo, decimal Tarjeta, decimal Transferencia, decimal Credito = 0.00m)
{
    public static readonly TotalesVentas Vacio = new(0, 0.00m, 0.00m, 0.00m);
    public decimal Contado => Efectivo + Tarjeta + Transferencia;
    /// <summary>Ventas netas: al contado y a crédito, igual a la suma del total de las facturas.</summary>
    public decimal Total => Contado + Credito;
}

/// <summary>Lo que facturó y cobró una persona (cajero, administrador o lavador) en una apertura de caja (RF-177, RF-237).</summary>
public record VentasPersona(string Usuario, string Nombre, TotalesVentas Totales, TotalesCobros Cobros);

/// <summary>Ventas de un día local: lavadas (precio base + ITBIS) y productos (precio base unitario × cantidad + ITBIS).</summary>
public record VentasDia(DateOnly Dia, decimal Lavadas, decimal Productos)
{
    public decimal Total => Lavadas + Productos;
}

/// <summary>Ventas de un periodo: totales por método y montos por día, con todos los días del periodo (también los vacíos).</summary>
public record ResumenVentas(Periodo Periodo, TotalesVentas Totales, List<VentasDia> Dias)
{
    public decimal VentasNetas => Totales.Total;
    public int Facturas => Totales.Facturas;
}

/// <summary>
/// Ganancia bruta de un conjunto de facturas no canceladas, sin ITBIS (RN-56): el precio de las lavadas menos el pago al lavador, y el
/// precio de los productos menos su costo de compra, los dos congelados en la factura. <paramref name="SinCosto"/> es lo vendido en
/// productos cuyo costo no se conocía al facturar: no entra en el ingreso, en la ganancia ni en el margen.
/// </summary>
public record Ganancia(decimal IngresoLavadas, decimal PagoLavadores, decimal IngresoProductos, decimal CostoProductos, decimal SinCosto)
{
    public decimal Lavadas => IngresoLavadas - PagoLavadores;
    public decimal Productos => IngresoProductos - CostoProductos;
    public decimal Monto => Lavadas + Productos;
    public decimal Ingreso => IngresoLavadas + IngresoProductos;
    public decimal Resta => PagoLavadores + CostoProductos;
    /// <summary>Qué parte del ingreso es ganancia, en % con 1 decimal. Null si no hay ingreso con el que comparar.</summary>
    public decimal? Margen => Ingreso <= 0 ? null : Math.Round(Monto / Ingreso * 100, 1, MidpointRounding.AwayFromZero);

    public static Ganancia Sumar(IReadOnlyCollection<Ganancia> partes) => new(partes.Sum(p => p.IngresoLavadas), partes.Sum(p => p.PagoLavadores),
        partes.Sum(p => p.IngresoProductos), partes.Sum(p => p.CostoProductos), partes.Sum(p => p.SinCosto));
}

/// <summary>Ganancia bruta de un día local (DSH-11).</summary>
public record GananciaDia(DateOnly Dia, Ganancia Ganancia);

/// <summary>
/// Servicio único de cálculo de ventas (HU-77, RNF-33). Lo usan el cierre de caja (por apertura) y el dashboard (por periodo),
/// así que para el mismo conjunto de facturas los dos dan el mismo resultado.
/// Reglas: solo cuentan las facturas no canceladas, es decir, Generada y Cancelación solicitada (RN-50, CL-48); cada venta es del
/// día calendario de su factura en la hora local del servidor, la de República Dominicana (S-56, TZ=America/Santo_Domingo);
/// los montos son RD$ con 2 decimales (RN-47) y se calculan al momento, así que una factura cancelada después deja de sumar (S-57, CL-47).
/// </summary>
public class VentasService(AppDbContext db)
{
    /// <summary>Las facturas que cuentan como venta: todas menos las canceladas.</summary>
    public static IQueryable<Factura> NoCanceladas(IQueryable<Factura> facturas) => facturas.Where(f => f.Estado != EstadoFactura.Cancelada);

    /// <summary>Las facturas no canceladas con fecha dentro del periodo (días locales, ambos incluidos).</summary>
    public IQueryable<Factura> DelPeriodo(Periodo periodo)
    {
        var (desde, hasta) = (periodo.DesdeUtc, periodo.HastaExclusivoUtc);
        return NoCanceladas(db.Facturas.AsNoTracking()).Where(f => f.FechaUtc >= desde && f.FechaUtc < hasta);
    }

    /// <summary>Totales por método de las facturas no canceladas de una apertura: los del cierre de caja (RF-68).</summary>
    public Task<TotalesVentas> TotalesDeAperturaAsync(int aperturaId) =>
        TotalesAsync(NoCanceladas(db.Facturas.AsNoTracking()).Where(f => f.AperturaId == aperturaId));

    /// <summary>
    /// Los mismos totales de <see cref="TotalesDeAperturaAsync"/> repartidos por quien hizo cada factura, en orden alfabético (RF-177).
    /// Se agrupa por usuario; el nombre es el de su factura más reciente.
    /// </summary>
    public async Task<List<VentasPersona>> PorPersonaDeAperturaAsync(int aperturaId)
    {
        var filas = await NoCanceladas(db.Facturas.AsNoTracking()).Where(f => f.AperturaId == aperturaId).OrderBy(f => f.Id)
            .Select(f => new { f.CajeroUsuario, f.CajeroNombre, f.MetodoPago, f.Total, ACredito = db.CuentasPorCobrar.Any(c => c.FacturaId == f.Id) }).ToListAsync();
        var cobros = await CobroService.DelTurnoAsync(db, aperturaId);
        return filas.Select(f => (Usuario: f.CajeroUsuario, Nombre: f.CajeroNombre)).Concat(cobros.Select(c => (Usuario: c.Usuario, Nombre: c.UsuarioNombre)))
            .GroupBy(p => p.Usuario)
            .Select(g => new VentasPersona(g.Key, g.Last().Nombre,
                Sumar(filas.Where(f => f.CajeroUsuario == g.Key).Select(f => (f.MetodoPago, f.ACredito, f.Total)).ToList()),
                CobroService.Totales(cobros.Where(c => c.Usuario == g.Key).ToList())))
            .OrderBy(p => p.Nombre, StringComparer.CurrentCultureIgnoreCase).ThenBy(p => p.Usuario, StringComparer.Ordinal).ToList();
    }

    /// <summary>Totales por método de las facturas no canceladas del periodo: DSH-01 y DSH-08.</summary>
    public Task<TotalesVentas> TotalesDelPeriodoAsync(Periodo periodo) => TotalesAsync(DelPeriodo(periodo));

    /// <summary>Totales, cantidad de facturas y montos por día del periodo (DSH-01, DSH-07 y DSH-08).</summary>
    public async Task<ResumenVentas> CalcularAsync(Periodo periodo) =>
        new(periodo, await TotalesDelPeriodoAsync(periodo), await PorDiaAsync(periodo));

    /// <summary>Monto de lavadas y de productos de cada día del periodo; los días sin ventas van en cero.</summary>
    public async Task<List<VentasDia>> PorDiaAsync(Periodo periodo)
    {
        var facturas = DelPeriodo(periodo);
        // Se suma en memoria: SQLite no suma decimales en la base. Con el volumen de referencia (S-59) son pocas miles de filas.
        var lavadas = await (from l in db.FacturaLavadas.AsNoTracking()
                             join f in facturas on l.FacturaId equals f.Id
                             select new { f.FechaUtc, Monto = l.PrecioBase + l.Itbis }).ToListAsync();
        var productos = await (from p in db.FacturaProductos.AsNoTracking()
                               join f in facturas on p.FacturaId equals f.Id
                               select new { f.FechaUtc, p.PrecioBase, p.Cantidad, p.Itbis }).ToListAsync();

        var dias = new List<VentasDia>();
        for (var d = periodo.Desde; d <= periodo.Hasta; d = d.AddDays(1))
        {
            var dia = d;
            dias.Add(new VentasDia(dia,
                Dinero.DosDecimales(lavadas.Where(x => DiaLocal(x.FechaUtc) == dia).Sum(x => x.Monto)),
                Dinero.DosDecimales(productos.Where(x => DiaLocal(x.FechaUtc) == dia).Sum(x => x.PrecioBase * x.Cantidad + x.Itbis))));
        }
        return dias;
    }

    /// <summary>Ganancia bruta de cada día del periodo (DSH-11, RN-56); los días sin ventas van en cero.</summary>
    public async Task<List<GananciaDia>> GananciaPorDiaAsync(Periodo periodo)
    {
        var facturas = DelPeriodo(periodo);
        // Se suma en memoria: SQLite no suma decimales en la base.
        var lavadas = (await (from l in db.FacturaLavadas.AsNoTracking()
                              join f in facturas on l.FacturaId equals f.Id
                              select new { f.FechaUtc, l.PrecioBase, l.ValorPago }).ToListAsync()).ToLookup(x => DiaLocal(x.FechaUtc));
        var productos = (await (from p in db.FacturaProductos.AsNoTracking()
                                join f in facturas on p.FacturaId equals f.Id
                                select new { f.FechaUtc, p.PrecioBase, p.Cantidad, p.Costo }).ToListAsync()).ToLookup(x => DiaLocal(x.FechaUtc));

        var dias = new List<GananciaDia>();
        for (var d = periodo.Desde; d <= periodo.Hasta; d = d.AddDays(1))
        {
            var conCosto = productos[d].Where(x => x.Costo != null).ToList();
            dias.Add(new GananciaDia(d, new Ganancia(
                Dinero.DosDecimales(lavadas[d].Sum(x => x.PrecioBase)),
                Dinero.DosDecimales(lavadas[d].Sum(x => x.ValorPago)),
                Dinero.DosDecimales(conCosto.Sum(x => x.PrecioBase * x.Cantidad)),
                Dinero.DosDecimales(conCosto.Sum(x => x.Costo!.Value * x.Cantidad)),
                Dinero.DosDecimales(productos[d].Where(x => x.Costo == null).Sum(x => x.PrecioBase * x.Cantidad)))));
        }
        return dias;
    }

    /// <summary>El día calendario local (hora de República Dominicana en el servidor) de una fecha guardada en UTC.</summary>
    public static DateOnly DiaLocal(DateTime fechaUtc) => DateOnly.FromDateTime(DateTime.SpecifyKind(fechaUtc, DateTimeKind.Utc).ToLocalTime());

    private async Task<TotalesVentas> TotalesAsync(IQueryable<Factura> facturas)
    {
        // Se suma en memoria: SQLite no suma decimales en la base.
        var filas = await facturas.Select(f => new { f.MetodoPago, f.Total, ACredito = db.CuentasPorCobrar.Any(c => c.FacturaId == f.Id) }).ToListAsync();
        return Sumar(filas.Select(f => (f.MetodoPago, f.ACredito, f.Total)).ToList());
    }

    private static TotalesVentas Sumar(List<(MetodoPago Metodo, bool ACredito, decimal Total)> filas)
    {
        decimal Suma(MetodoPago m) => Dinero.DosDecimales(filas.Where(f => f.Metodo == m && !f.ACredito).Sum(f => f.Total));
        return new TotalesVentas(filas.Count, Suma(MetodoPago.Efectivo), Suma(MetodoPago.Tarjeta), Suma(MetodoPago.Transferencia),
            Dinero.DosDecimales(filas.Where(f => f.ACredito).Sum(f => f.Total)));
    }
}
