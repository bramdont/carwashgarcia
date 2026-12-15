using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;

namespace CarwashGarcia.Tests;

/// <summary>
/// Reportes REP-01, REP-05 y REP-06 (sección 5.12) que usa HU-88, sobre la base real (SQLite en memoria). Las fechas son horas
/// locales del servidor (S-56).
/// </summary>
public class ReportesServiceTests : IDisposable
{
    private static readonly DateOnly Hoy = new(2026, 11, 28);
    private readonly BaseDatos _bd = new();
    private readonly ReportesService _rep;
    private readonly int _sencillo, _profundo, _carro;
    private int _numero;

    public ReportesServiceTests()
    {
        _bd.Reloj.Ahora = Local(Hoy, 12);
        _rep = new ReportesService(_bd.Db, _bd.Reloj);
        int Tipo(string n) => _bd.Db.TiposLavado.Single(t => t.Nombre == n).Id;
        (_sencillo, _profundo) = (Tipo("Sencillo"), Tipo("Profundo"));
        _carro = _bd.Db.TiposVehiculo.OrderBy(t => t.Id).First().Id;
    }

    public void Dispose() => _bd.Dispose();

    // ---------- Ayudas ----------
    private static DateTime Local(DateOnly dia, int hora) =>
        DateTime.SpecifyKind(dia.ToDateTime(new TimeOnly(hora, 0)), DateTimeKind.Local).ToUniversalTime();

    private static Periodo P(int desdeAtras, int hastaAtras = 0) => new(Hoy.AddDays(-desdeAtras), Hoy.AddDays(-hastaAtras));

    private AperturaCaja Apertura(DateTime fechaUtc, string cajero = "cajero1")
    {
        var a = new AperturaCaja { FechaUtc = fechaUtc, Usuario = cajero, FondoInicial = 1000m, Estado = EstadoApertura.Cerrada };
        _bd.Db.Aperturas.Add(a);
        _bd.Db.SaveChanges();
        return a;
    }

    private Usuario Lavador(string nombre) =>
        _bd.AgregarUsuario(nombre.ToLowerInvariant().Replace(' ', '.'), "Secreta123", Rol.Lavador, true, nombre);

    private Factura Factura(DateTime fechaUtc, MetodoPago metodo = MetodoPago.Efectivo, string cajero = "cajero1",
        EstadoFactura estado = EstadoFactura.Generada, (int Tipo, decimal Base, decimal Itbis, int Lavador, decimal Pago)[]? lavadas = null,
        (decimal Base, int Cantidad, decimal Itbis)[]? productos = null)
    {
        var aperturaId = (_bd.Db.Aperturas.OrderByDescending(a => a.Id).FirstOrDefault() ?? Apertura(fechaUtc)).Id;
        var f = new Factura
        {
            Numero = ++_numero, AperturaId = aperturaId, FechaUtc = fechaUtc, Cliente = "Cliente general", CajeroUsuario = cajero,
            CajeroNombre = "Cajero", MetodoPago = metodo, Estado = estado,
        };
        foreach (var l in lavadas ?? [])
            f.Lavadas.Add(new FacturaLavada
            {
                TipoLavadoId = l.Tipo, TipoVehiculoId = _carro, Lavado = "L", Vehiculo = "Carro", LavadorId = l.Lavador, LavadorNombre = "Lavador",
                PrecioBase = l.Base, Itbis = l.Itbis, ExentoItbis = l.Itbis == 0, ValorPago = l.Pago,
            });
        foreach (var p in productos ?? [])
        {
            var prod = new Producto { Nombre = "Prod " + Guid.NewGuid().ToString("N")[..8], Precio = 100m, Existencias = 50, Activo = true };
            _bd.Db.Productos.Add(prod);
            _bd.Db.SaveChanges();
            f.Productos.Add(new FacturaProducto { ProductoId = prod.Id, Producto = prod.Nombre, Cantidad = p.Cantidad, PrecioBase = p.Base, Itbis = p.Itbis, ExentoItbis = p.Itbis == 0 });
        }
        f.Subtotal = f.Lavadas.Sum(l => l.PrecioBase) + f.Productos.Sum(p => p.PrecioBase * p.Cantidad);
        f.Itbis = f.Lavadas.Sum(l => l.Itbis) + f.Productos.Sum(p => p.Itbis);
        f.Total = f.Subtotal + f.Itbis;
        _bd.Db.Facturas.Add(f);
        _bd.Db.SaveChanges();
        return f;
    }

    private CierreCaja Cierre(AperturaCaja apertura, EstadoCierre estado, DateTime envioUtc, decimal diferencia = 0m, string cajero = "cajero1")
    {
        var c = new CierreCaja
        {
            AperturaId = apertura.Id, Cajero = cajero, FechaEnvioUtc = envioUtc, PrimerEnvioUtc = envioUtc, Estado = estado,
            TotalGeneral = 1000m, Diferencia = diferencia,
        };
        _bd.Db.Cierres.Add(c);
        _bd.Db.SaveChanges();
        return c;
    }

    // ---------- Comunes ----------

    [Theory] // RF-160: los reportes son del administrador; el servicio también lo valida
    [InlineData(Rol.Cajero)]
    [InlineData(Rol.Lavador)]
    public async Task Solo_el_administrador_consulta_los_reportes(Rol rol)
    {
        Assert.False((await _rep.VentasDiariasAsync(P(6), null, null, rol)).Resultado.Ok);
        Assert.False((await _rep.CierresAsync(P(6), null, null, false, false, rol)).Resultado.Ok);
        Assert.False((await _rep.LavadasPorLavadorAsync(P(6), null, null, null, false, rol)).Resultado.Ok);
    }

    [Fact] // CL-22: un rango al revés se rechaza
    public async Task Un_periodo_al_reves_se_rechaza()
    {
        var (r, reporte) = await _rep.VentasDiariasAsync(new Periodo(Hoy, Hoy.AddDays(-1)), null, null, Rol.Administrador);
        Assert.Null(reporte);
        Assert.Equal(Periodo.RangoInvalido, r.Errores["Periodo"]);
    }

    [Theory] // RF-162: atajos Mes actual (hasta hoy) y Mes anterior (completo)
    [InlineData("mes", "2026-11-01", "2026-11-28")]
    [InlineData("mesant", "2026-10-01", "2026-10-31")]
    [InlineData("7d", "2026-11-22", "2026-11-28")]
    public void Los_atajos_de_reportes_dan_el_rango_esperado(string atajo, string desde, string hasta)
    {
        var p = Periodo.Resolver(null, null, atajo, Periodo.AtajosReportes, Periodo.Dias7, Hoy);
        Assert.Equal(new Periodo(DateOnly.Parse(desde), DateOnly.Parse(hasta)), p);
    }

    [Fact] // PR-12: sin fechas, el periodo por defecto es Últimos 7 días
    public void Sin_fechas_el_periodo_es_los_ultimos_7_dias() =>
        Assert.Equal(P(6), Periodo.Resolver(null, null, null, Periodo.AtajosReportes, Periodo.Dias7, Hoy));

    // ---------- REP-01 ----------

    [Fact] // REP-01: una fila por día; lavadas + productos + ITBIS = total; canceladas fuera
    public async Task REP01_cuadra_por_dia_y_por_metodo_sin_canceladas()
    {
        var lav = Lavador("Ana Pérez").Id;
        Factura(Local(Hoy.AddDays(-1), 10), MetodoPago.Efectivo, lavadas: [(_sencillo, 300m, 54m, lav, 100m)], productos: [(50m, 2, 18m)]);
        Factura(Local(Hoy, 9), MetodoPago.Tarjeta, lavadas: [(_profundo, 500m, 0m, lav, 150m)]);
        Factura(Local(Hoy, 11), MetodoPago.Transferencia, estado: EstadoFactura.Cancelada, productos: [(999m, 1, 0m)]);

        var (r, rep) = await _rep.VentasDiariasAsync(P(6), null, null, Rol.Administrador);

        Assert.True(r.Ok);
        Assert.Equal(7, rep!.Dias.Count);
        var ayer = rep.Dias.Single(d => d.Dia == Hoy.AddDays(-1));
        Assert.Equal((1, 300m, 100m, 72m, 472m), (ayer.Facturas, ayer.Lavadas, ayer.Productos, ayer.Itbis, ayer.Total));
        Assert.Equal(472m, ayer.Efectivo);
        Assert.Equal((354m, 118m), (ayer.LavadasConItbis, ayer.ProductosConItbis));
        Assert.All(rep.Dias, d => Assert.Equal(d.Total, d.Lavadas + d.Productos + d.Itbis));
        Assert.Equal((2, 972m, 472m, 500m, 0m), (rep.Totales.Facturas, rep.Totales.Total, rep.Totales.Efectivo, rep.Totales.Tarjeta, rep.Totales.Transferencia));
    }

    [Fact] // HU-88 CA-3: el segmento de un método abre REP-01 filtrado por ese método; también filtra por cajero
    public async Task REP01_filtra_por_metodo_y_por_cajero()
    {
        Factura(Local(Hoy, 9), MetodoPago.Efectivo, "cajero1", productos: [(100m, 1, 0m)]);
        Factura(Local(Hoy, 10), MetodoPago.Tarjeta, "cajero1", productos: [(200m, 1, 0m)]);
        Factura(Local(Hoy, 11), MetodoPago.Tarjeta, "cajero2", productos: [(400m, 1, 0m)]);

        var tarjeta = (await _rep.VentasDiariasAsync(P(6), MetodoPago.Tarjeta, null, Rol.Administrador)).Reporte!;
        var cajero2 = (await _rep.VentasDiariasAsync(P(6), null, "cajero2", Rol.Administrador)).Reporte!;

        Assert.Equal((2, 600m, 0m), (tarjeta.Totales.Facturas, tarjeta.Totales.Total, tarjeta.Totales.Efectivo));
        Assert.Equal((1, 400m), (cajero2.Totales.Facturas, cajero2.Totales.Total));
    }

    [Fact] // HU-88 CA-2: un día de DSH-07 abre REP-01 con desde = hasta = ese día
    public async Task REP01_de_un_solo_dia()
    {
        Factura(Local(Hoy.AddDays(-1), 10), productos: [(100m, 1, 0m)]);
        Factura(Local(Hoy, 10), productos: [(200m, 1, 0m)]);

        var rep = (await _rep.VentasDiariasAsync(P(1, 1), null, null, Rol.Administrador)).Reporte!;

        Assert.Single(rep.Dias);
        Assert.Equal(100m, rep.Totales.Total);
    }

    // ---------- REP-05 ----------

    [Fact] // HU-88 CA-2 (decisión del cliente 2026-11-28): REP-05 toma el periodo por la fecha de la apertura, no la del envío
    public async Task REP05_filtra_por_la_fecha_de_la_apertura()
    {
        var anteayer = Apertura(Local(Hoy.AddDays(-2), 7));
        var enviadoAyer = Cierre(anteayer, EstadoCierre.Aprobado, Local(Hoy.AddDays(-1), 9), diferencia: -50m);
        var ayer = Apertura(Local(Hoy.AddDays(-1), 7));
        Cierre(ayer, EstadoCierre.Aprobado, Local(Hoy.AddDays(-1), 20), diferencia: 30m);

        var rep = (await _rep.CierresAsync(P(2, 2), null, null, false, false, Rol.Administrador)).Reporte!;

        Assert.Equal([enviadoAyer.Id], rep.Cierres.Select(c => c.CierreId));
        Assert.Equal((0m, 50m), (rep.Sobrantes, rep.Faltantes));
    }

    [Fact] // REP-05: filtros de estado, diferencia y atrasados (RF-141: pendiente con más de 24 h)
    public async Task REP05_filtra_por_estado_diferencia_y_atrasados()
    {
        var atrasado = Cierre(Apertura(Local(Hoy.AddDays(-3), 7)), EstadoCierre.Pendiente, Local(Hoy.AddDays(-3), 20));
        var reciente = Cierre(Apertura(Local(Hoy, 7)), EstadoCierre.Pendiente, Local(Hoy, 10));
        var conDiferencia = Cierre(Apertura(Local(Hoy.AddDays(-1), 7)), EstadoCierre.Rechazado, Local(Hoy.AddDays(-1), 20), diferencia: 20m);

        async Task<IEnumerable<int>> Ids(EstadoCierre? e = null, bool dif = false, bool atr = false) =>
            (await _rep.CierresAsync(P(6), e, null, dif, atr, Rol.Administrador)).Reporte!.Cierres.Select(c => c.CierreId);

        Assert.Equal([reciente.Id, conDiferencia.Id, atrasado.Id], await Ids());
        Assert.Equal([reciente.Id, atrasado.Id], await Ids(EstadoCierre.Pendiente));
        Assert.Equal([conDiferencia.Id], await Ids(dif: true));
        Assert.Equal([atrasado.Id], await Ids(atr: true));
    }

    // ---------- REP-06 ----------

    [Fact] // REP-06: por lavador, de mayor a menor, con valor de pago y pendientes; canceladas aparte y sin sumar
    public async Task REP06_agrupa_por_lavador_y_separa_las_canceladas()
    {
        var a = Lavador("Ana Pérez").Id;
        var b = Lavador("Beto Ruiz").Id;
        Factura(Local(Hoy, 9), lavadas: [(_sencillo, 300m, 0m, a, 100m), (_profundo, 500m, 0m, b, 150m)]);
        Factura(Local(Hoy, 10), lavadas: [(_sencillo, 300m, 0m, b, 100m)]);
        Factura(Local(Hoy, 11), estado: EstadoFactura.Cancelada, lavadas: [(_sencillo, 300m, 0m, a, 100m)]);

        var sin = (await _rep.LavadasPorLavadorAsync(P(6), null, null, null, false, Rol.Administrador)).Reporte!;
        var con = (await _rep.LavadasPorLavadorAsync(P(6), null, null, null, true, Rol.Administrador)).Reporte!;

        Assert.Equal(["Beto Ruiz", "Ana Pérez"], sin.Lavadores.Select(l => l.Nombre));
        Assert.Equal((2, 250m, 0, 2), (sin.Lavadores[0].Lavadas, sin.Lavadores[0].ValorPago, sin.Lavadores[0].Pagadas, sin.Lavadores[0].Pendientes));
        Assert.Empty(sin.Canceladas);
        Assert.Equal(sin.Lavadores, con.Lavadores);
        Assert.Equal(a, Assert.Single(con.Canceladas).LavadorId);
    }

    [Fact] // HU-88 CA-2: la barra de un lavador en DSH-09 abre REP-06 con el periodo y ese lavador; también filtra por tipo
    public async Task REP06_filtra_por_lavador_y_por_tipo_de_lavado()
    {
        var a = Lavador("Ana Pérez").Id;
        var b = Lavador("Beto Ruiz").Id;
        Factura(Local(Hoy, 9), lavadas: [(_sencillo, 300m, 0m, a, 100m), (_profundo, 500m, 0m, b, 150m)]);

        var soloA = (await _rep.LavadasPorLavadorAsync(P(6), a, null, null, false, Rol.Administrador)).Reporte!;
        var profundo = (await _rep.LavadasPorLavadorAsync(P(6), null, _profundo, null, false, Rol.Administrador)).Reporte!;

        Assert.Equal(a, Assert.Single(soloA.Lavadores).LavadorId);
        Assert.Equal(b, Assert.Single(profundo.Lavadores).LavadorId);
    }
}
