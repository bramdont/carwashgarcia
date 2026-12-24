using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>
/// EP-13: datos de los gráficos y de la tabla de cierres del dashboard, DSH-07 a DSH-10 (HU-82 a HU-85), sobre la base real
/// (SQLite en memoria). Los nombres siguen los casos de prueba de Jira (CP-HU82-01 …). Las fechas son horas locales del
/// servidor (TZ=America/Santo_Domingo en producción, S-56).
/// </summary>
public class DashboardGraficosTests : IDisposable
{
    private static readonly DateOnly Hoy = new(2026, 11, 28);
    private readonly BaseDatos _bd = new();
    private readonly DashboardService _dash;
    private readonly int _sencillo, _profundo, _carro;
    private int _numero;

    public DashboardGraficosTests()
    {
        _bd.Reloj.Ahora = Local(Hoy, 12);
        _dash = new DashboardService(_bd.Db, _bd.Reloj);
        int Tipo(string n) => _bd.Db.TiposLavado.Single(t => t.Nombre == n).Id;
        (_sencillo, _profundo) = (Tipo("Sencillo"), Tipo("Profundo"));
        _carro = _bd.Db.TiposVehiculo.OrderBy(t => t.Id).First().Id;
    }

    public void Dispose() => _bd.Dispose();

    // ---------- Ayudas ----------
    private static DateTime Local(DateOnly dia, int hora, int minuto = 0) =>
        DateTime.SpecifyKind(dia.ToDateTime(new TimeOnly(hora, minuto)), DateTimeKind.Local).ToUniversalTime();

    private AperturaCaja Apertura(DateTime fechaUtc, string cajero = "cajero1", EstadoApertura estado = EstadoApertura.Abierta)
    {
        var a = new AperturaCaja { FechaUtc = fechaUtc, Usuario = cajero, FondoInicial = 1000m, Estado = estado };
        _bd.Db.Aperturas.Add(a);
        _bd.Db.SaveChanges();
        return a;
    }

    private Usuario Lavador(string nombre, bool activo = true) =>
        _bd.AgregarUsuario(nombre.ToLowerInvariant().Replace(' ', '.'), "Secreta123", Rol.Lavador, activo, nombre);

    /// <summary>Factura con lavadas (tipo, base, ITBIS, lavador, valor de pago) y productos (base unitario, cantidad, ITBIS).</summary>
    private Factura Factura(DateTime fechaUtc, MetodoPago metodo = MetodoPago.Efectivo, EstadoFactura estado = EstadoFactura.Generada,
        (int Tipo, decimal Base, decimal Itbis, int Lavador, decimal Pago)[]? lavadas = null,
        (decimal Base, int Cantidad, decimal Itbis)[]? productos = null, decimal?[]? costos = null)
    {
        var aperturaId = (_bd.Db.Aperturas.OrderByDescending(a => a.Id).FirstOrDefault() ?? Apertura(fechaUtc)).Id;
        var f = new Factura
        {
            Numero = ++_numero, AperturaId = aperturaId, FechaUtc = fechaUtc, Cliente = "Cliente general", CajeroUsuario = "cajero1",
            CajeroNombre = "Cajero", MetodoPago = metodo, Estado = estado,
        };
        foreach (var l in lavadas ?? [])
            f.Lavadas.Add(new FacturaLavada
            {
                TipoLavadoId = l.Tipo, TipoVehiculoId = _carro, Lavado = "L", Vehiculo = "Carro", LavadorId = l.Lavador, LavadorNombre = "Lavador",
                PrecioBase = l.Base, Itbis = l.Itbis, ExentoItbis = l.Itbis == 0, ValorPago = l.Pago,
            });
        foreach (var (p, i) in (productos ?? []).Select((p, i) => (p, i)))
        {
            var prod = new Producto { Nombre = "Prod " + Guid.NewGuid().ToString("N")[..8], Precio = 100m, Existencias = 50, Activo = true };
            _bd.Db.Productos.Add(prod);
            _bd.Db.SaveChanges();
            f.Productos.Add(new FacturaProducto { ProductoId = prod.Id, Producto = prod.Nombre, Cantidad = p.Cantidad, PrecioBase = p.Base, Itbis = p.Itbis, ExentoItbis = p.Itbis == 0, Costo = costos?[i] });
        }
        f.Subtotal = f.Lavadas.Sum(l => l.PrecioBase) + f.Productos.Sum(p => p.PrecioBase * p.Cantidad);
        f.Itbis = f.Lavadas.Sum(l => l.Itbis) + f.Productos.Sum(p => p.Itbis);
        f.Total = f.Subtotal + f.Itbis;
        _bd.Db.Facturas.Add(f);
        _bd.Db.SaveChanges();
        return f;
    }

    private Factura Venta(decimal total, DateTime fechaUtc, MetodoPago metodo = MetodoPago.Efectivo, EstadoFactura estado = EstadoFactura.Generada) =>
        Factura(fechaUtc, metodo, estado, productos: [(total, 1, 0m)]);

    private CierreCaja Cierre(EstadoCierre estado, DateTime primerEnvioUtc, decimal total = 1000m, decimal diferencia = 0m,
        AperturaCaja? apertura = null, string cajero = "cajero1")
    {
        apertura ??= Apertura(primerEnvioUtc.AddHours(-8), cajero, estado == EstadoCierre.Pendiente ? EstadoApertura.CierreEnviado : EstadoApertura.Cerrada);
        var c = new CierreCaja
        {
            AperturaId = apertura.Id, Cajero = cajero, FechaEnvioUtc = primerEnvioUtc, PrimerEnvioUtc = primerEnvioUtc, Estado = estado,
            TotalGeneral = total, Diferencia = diferencia,
        };
        _bd.Db.Cierres.Add(c);
        _bd.Db.SaveChanges();
        return c;
    }

    private async Task<DatosDashboard> Dashboard(string? periodo = null)
    {
        _bd.Db.ChangeTracker.Clear();
        var (r, d) = await _dash.CalcularAsync(periodo, Rol.Administrador);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        Assert.NotNull(d!.Graficos);
        return d;
    }

    // ---------- HU-82 DSH-07 Ventas diarias ----------

    [Fact] // CP-HU82-01
    public async Task CP_HU82_01_cada_barra_separa_lavadas_y_productos_solo_de_facturas_no_canceladas()
    {
        var ana = Lavador("Ana Lav");
        Factura(Local(Hoy, 9), lavadas: [(_sencillo, 500m, 90m, ana.Id, 100m)], productos: [(150m, 2, 54m)]);
        Factura(Local(Hoy, 10), estado: EstadoFactura.CancelacionSolicitada, lavadas: [(_sencillo, 300m, 0m, ana.Id, 100m)]);
        Factura(Local(Hoy, 11), estado: EstadoFactura.Cancelada, lavadas: [(_sencillo, 9000m, 0m, ana.Id, 100m)], productos: [(9000m, 1, 0m)]);

        var hoy = (await Dashboard("7d")).Graficos!.VentasDiarias.Single(d => d.Dia == Hoy);

        Assert.Equal(890m, hoy.Lavadas);    // 500 + 90 y 300 (la de Cancelación solicitada cuenta)
        Assert.Equal(354m, hoy.Productos);  // 150 × 2 + 54
        Assert.Equal(1244m, hoy.Total);
    }

    [Theory] // CP-HU82-02
    [InlineData("hoy", 7)]
    [InlineData("7d", 7)]
    [InlineData("30d", 30)]
    public async Task CP_HU82_02_la_cantidad_de_barras_depende_del_periodo_y_la_ultima_es_hoy(string periodo, int barras)
    {
        var d = (await Dashboard(periodo)).Graficos!.VentasDiarias;

        Assert.Equal(barras, d.Count);
        Assert.Equal(Hoy, d[^1].Dia);
        Assert.Equal(Hoy.AddDays(-(barras - 1)), d[0].Dia);
        Assert.Equal(d.Select(x => x.Dia).OrderBy(x => x), d.Select(x => x.Dia)); // en orden, un día por barra
    }

    [Fact] // CP-HU82-02: con el periodo Hoy, DSH-07 muestra 7 días aunque DSH-01 sea solo de hoy
    public async Task CP_HU82_02_con_el_periodo_hoy_muestra_los_ultimos_7_dias()
    {
        Venta(100m, Local(Hoy.AddDays(-6), 10));
        Venta(200m, Local(Hoy, 10));

        var d = await Dashboard("hoy");

        Assert.Equal(200m, d.Ventas.VentasNetas);
        Assert.Equal(300m, d.Graficos!.VentasDiarias.Sum(x => x.Total));
    }

    [Theory] // CP-HU82-03
    [InlineData("7d")]
    [InlineData("30d")]
    public async Task CP_HU82_03_cada_barra_suma_su_dia_y_el_total_de_barras_es_igual_a_dsh01(string periodo)
    {
        var ana = Lavador("Ana Lav");
        for (var i = 0; i < 30; i += 3)
            Factura(Local(Hoy.AddDays(-i), 9), (MetodoPago)(i % 3), lavadas: [(_sencillo, 250m + i, 45m, ana.Id, 80m)], productos: [(75.5m, 1 + i % 2, 13.59m)]);
        Venta(5000m, Local(Hoy.AddDays(-40), 10)); // fuera de los dos periodos

        var d = await Dashboard(periodo);

        Assert.All(d.Graficos!.VentasDiarias, x => Assert.Equal(x.Lavadas + x.Productos, x.Total));
        Assert.Equal(d.Ventas.VentasNetas, d.Graficos.VentasDiarias.Sum(x => x.Total));
    }

    [Fact] // CP-HU82-06
    public async Task CP_HU82_06_un_dia_sin_ventas_aparece_con_cero_y_no_se_omite()
    {
        Venta(100m, Local(Hoy.AddDays(-2), 10));
        Venta(100m, Local(Hoy, 10));

        var d = (await Dashboard("7d")).Graficos!.VentasDiarias;

        Assert.Equal(7, d.Count);
        var ayer = d.Single(x => x.Dia == Hoy.AddDays(-1));
        Assert.Equal(0m, ayer.Lavadas);
        Assert.Equal(0m, ayer.Productos);
    }

    // ---------- HU-83 DSH-08 Ventas por método de pago ----------

    [Fact] // CP-HU83-01
    public async Task CP_HU83_01_los_tres_metodos_con_su_monto_y_la_suma_igual_a_dsh01()
    {
        Venta(600m, Local(Hoy, 9), MetodoPago.Efectivo);
        Venta(300m, Local(Hoy, 10), MetodoPago.Tarjeta);
        Venta(100m, Local(Hoy, 11), MetodoPago.Transferencia);
        Venta(999m, Local(Hoy, 12), MetodoPago.Tarjeta, EstadoFactura.Cancelada);

        var d = await Dashboard();
        var m = d.Graficos!.PorMetodo;

        Assert.Equal(["Efectivo", "Tarjeta", "Transferencia"], m.Select(x => x.Nombre));
        Assert.Equal([600m, 300m, 100m], m.Select(x => x.Monto));
        Assert.Equal([60.0m, 30.0m, 10.0m], m.Select(x => x.Porcentaje));
        Assert.Equal(d.Ventas.VentasNetas, m.Sum(x => x.Monto));
    }

    [Theory] // CP-HU83-02: resto mayor a 1 decimal, siempre 100.0%
    [InlineData(1, 1, 1, 33.4, 33.3, 33.3)]          // empate de restos: al de mayor monto y luego en orden; aquí, al primero
    [InlineData(2, 1, 0, 66.7, 33.3, 0.0)]
    [InlineData(1, 2, 0, 33.3, 66.7, 0.0)]
    [InlineData(22310, 10890, 5250, 58.0, 28.3, 13.7)] // datos de la maqueta
    [InlineData(125, 125, 750, 12.5, 12.5, 75.0)]       // exactos: no hay décimas que repartir
    [InlineData(1, 1, 998, 0.1, 0.1, 99.8)]
    [InlineData(1, 1, 4, 16.7, 16.6, 66.7)]             // restos iguales: las 2 décimas al de mayor monto y luego en orden
    public void CP_HU83_02_los_porcentajes_se_redondean_por_el_resto_mayor_y_suman_100(
        decimal e, decimal t, decimal tr, decimal pe, decimal pt, decimal ptr)
    {
        var p = DashboardGraficos.PorcentajesRestoMayor([e, t, tr]);

        Assert.Equal([pe, pt, ptr], p);
        Assert.Equal(100.0m, p.Sum());
    }

    [Fact] // CP-HU83-02: con restos empatados, la décima va al método de mayor monto
    public void CP_HU83_02_con_restos_empatados_la_decima_va_al_de_mayor_monto()
    {
        // 1/7, 3/7 y 3/7 de 70: 14.285…, 42.857…, 42.857…; truncados 14.2, 42.8, 42.8 (faltan 2 décimas).
        // Restos: .85, .57, .57 → la primera décima al de mayor resto (Efectivo) y la segunda, empatados Tarjeta y Transferencia
        // con el mismo monto, en el orden de los métodos (Tarjeta).
        var p = DashboardGraficos.PorcentajesRestoMayor([10m, 30m, 30m]);
        Assert.Equal([14.3m, 42.9m, 42.8m], p);

    }

    [Fact] // CP-HU83-04 y CP-HU83-06
    public async Task CP_HU83_04_06_un_metodo_sin_ventas_sale_en_cero_y_sin_ventas_todo_en_0_0()
    {
        Venta(500m, Local(Hoy, 9), MetodoPago.Efectivo);
        var m = (await Dashboard()).Graficos!.PorMetodo;
        Assert.Equal([100.0m, 0.0m, 0.0m], m.Select(x => x.Porcentaje));
        Assert.Equal(0m, m.Single(x => x.Metodo == MetodoPago.Transferencia).Monto);

        var vacio = DashboardGraficos.PorMetodo(0m, 0m, 0m);
        Assert.All(vacio, x => { Assert.Equal(0m, x.Monto); Assert.Equal(0.0m, x.Porcentaje); });
        Assert.Equal(3, vacio.Count);
    }

    [Fact] // CP-HU83-05: el orden (y con él el color) sigue al método, no a su tamaño
    public async Task CP_HU83_05_el_orden_de_los_metodos_no_cambia_con_el_periodo()
    {
        Venta(100m, Local(Hoy, 9), MetodoPago.Efectivo);
        Venta(900m, Local(Hoy.AddDays(-3), 9), MetodoPago.Transferencia);

        var hoy = (await Dashboard("hoy")).Graficos!.PorMetodo.Select(x => x.Metodo);
        var siete = (await Dashboard("7d")).Graficos!.PorMetodo.Select(x => x.Metodo);

        Assert.Equal([MetodoPago.Efectivo, MetodoPago.Tarjeta, MetodoPago.Transferencia], hoy);
        Assert.Equal(hoy, siete);
    }

    // ---------- HU-84 DSH-09 Lavadas por lavador ----------

    [Fact] // CP-HU84-01 y CP-HU84-02
    public async Task CP_HU84_01_02_lavadas_por_lavador_de_mayor_a_menor_y_suma_igual_a_dsh02()
    {
        var ana = Lavador("Ana Lav");
        var beto = Lavador("Beto Lav");
        var ciro = Lavador("Ciro Lav");
        Factura(Local(Hoy, 9), lavadas: [(_sencillo, 300m, 0m, beto.Id, 90m), (_profundo, 500m, 0m, ana.Id, 150m)]);
        Factura(Local(Hoy, 10), lavadas: [(_sencillo, 300m, 0m, beto.Id, 90m)]);
        Factura(Local(Hoy, 11), estado: EstadoFactura.Cancelada, lavadas: [(_sencillo, 300m, 0m, ciro.Id, 90m), (_sencillo, 300m, 0m, ciro.Id, 90m), (_sencillo, 300m, 0m, ciro.Id, 90m)]);

        var d = await Dashboard();
        var l = d.Graficos!.PorLavador;

        Assert.Equal(["Beto Lav", "Ana Lav"], l.Select(x => x.Nombre)); // Ciro solo tiene lavadas canceladas: no aparece
        Assert.Equal([2, 1], l.Select(x => x.Lavadas));
        Assert.Equal(d.Lavadas, l.Sum(x => x.Lavadas));
    }

    [Fact] // CP-HU84-03
    public async Task CP_HU84_03_un_inactivo_con_lavadas_aparece_marcado_y_uno_sin_lavadas_no_aparece()
    {
        var inactivo = Lavador("Ina Activo", activo: false);
        Lavador("Sin Lavadas");
        Factura(Local(Hoy, 9), lavadas: [(_sencillo, 300m, 0m, inactivo.Id, 90m)]);

        var l = Assert.Single((await Dashboard()).Graficos!.PorLavador);

        Assert.Equal("Ina Activo", l.Nombre);
        Assert.False(l.Activo);
    }

    [Fact] // CP-HU84-04
    public async Task CP_HU84_04_el_valor_de_pago_generado_suma_los_valores_congelados_de_sus_lavadas()
    {
        var ana = Lavador("Ana Lav");
        Factura(Local(Hoy, 9), lavadas: [(_sencillo, 300m, 0m, ana.Id, 90m), (_profundo, 500m, 0m, ana.Id, 150.5m)]);
        Factura(Local(Hoy.AddDays(-2), 9), lavadas: [(_sencillo, 300m, 0m, ana.Id, 90m)]);

        Assert.Equal(240.5m, Assert.Single((await Dashboard("hoy")).Graficos!.PorLavador).ValorPago);
        Assert.Equal(330.5m, Assert.Single((await Dashboard("7d")).Graficos!.PorLavador).ValorPago);
    }

    [Fact] // CP-HU84-01: empate de lavadas, por nombre
    public async Task CP_HU84_01_con_empate_de_lavadas_se_ordena_por_nombre()
    {
        var zoe = Lavador("Zoe Lav");
        var abel = Lavador("Abel Lav");
        Factura(Local(Hoy, 9), lavadas: [(_sencillo, 300m, 0m, zoe.Id, 90m), (_sencillo, 300m, 0m, abel.Id, 90m)]);

        Assert.Equal(["Abel Lav", "Zoe Lav"], (await Dashboard()).Graficos!.PorLavador.Select(x => x.Nombre));
    }

    // ---------- HU-92 DSH-11 Margen de ganancia ----------

    private async Task<MargenDeGanancia> Margen(string periodo) => (await Dashboard(periodo)).Graficos!.Margen;

    [Fact] // CP-HU92-01: sin ITBIS, precio menos pago al lavador y precio menos costo
    public async Task CP_HU92_01_la_ganancia_resta_el_pago_al_lavador_y_el_costo_sin_itbis()
    {
        var ana = Lavador("Ana Lav");
        Factura(Local(Hoy, 9), lavadas: [(_sencillo, 500m, 90m, ana.Id, 200m)], productos: [(150m, 2, 54m)], costos: [100m]);
        Factura(Local(Hoy, 10), estado: EstadoFactura.CancelacionSolicitada, lavadas: [(_sencillo, 300m, 0m, ana.Id, 100m)]);

        var g = (await Margen("hoy")).Periodo;

        Assert.Equal(500m, g.Lavadas);    // (500 − 200) + (300 − 100): la de Cancelación solicitada cuenta
        Assert.Equal(100m, g.Productos);  // (150 − 100) × 2
        Assert.Equal(600m, g.Monto);
        Assert.Equal(1100m, g.Ingreso);   // 500 + 300 + 300, sin ITBIS
        Assert.Equal(54.5m, g.Margen);    // 600 ÷ 1100 = 54.545…%
    }

    [Fact] // CP-HU92-01: una factura cancelada no suma ganancia ni ventas sin costo
    public async Task CP_HU92_01_las_canceladas_no_cuentan()
    {
        var ana = Lavador("Ana Lav");
        Factura(Local(Hoy, 11), estado: EstadoFactura.Cancelada, lavadas: [(_sencillo, 9000m, 0m, ana.Id, 100m)],
            productos: [(9000m, 1, 0m), (70m, 1, 0m)], costos: [1m, null]);

        Assert.Equal(new Ganancia(0, 0, 0, 0, 0), (await Margen("7d")).Periodo);
    }

    [Fact] // CP-HU92-02: lo vendido sin costo conocido va aparte
    public async Task CP_HU92_02_los_productos_sin_costo_se_muestran_aparte()
    {
        Factura(Local(Hoy, 9), productos: [(100m, 1, 18m), (250m, 3, 135m)], costos: [60m, null]);

        var g = (await Margen("hoy")).Periodo;

        Assert.Equal(40m, g.Monto);
        Assert.Equal(40.0m, g.Margen);
        Assert.Equal(750m, g.SinCosto); // 250 × 3, sin ITBIS
    }

    [Fact] // CP-HU92-02: si nada tiene costo no hay margen que calcular (ni división entre cero)
    public async Task CP_HU92_02_solo_productos_sin_costo_no_tiene_margen()
    {
        Factura(Local(Hoy, 9), productos: [(250m, 1, 0m)]);

        var g = (await Margen("hoy")).Periodo;

        Assert.Equal((0m, null, 250m), (g.Monto, g.Margen, g.SinCosto));
    }

    [Fact] // CP-HU92-03: vender por debajo del costo es una pérdida, con margen negativo
    public async Task CP_HU92_03_una_perdida_es_negativa()
    {
        Factura(Local(Hoy, 9), productos: [(80m, 2, 0m)], costos: [100m]);

        var g = (await Margen("hoy")).Periodo;

        Assert.Equal((-40m, -25.0m), (g.Monto, g.Margen!.Value));
    }

    [Theory] // CP-HU92-04: la cifra es la del periodo; con Hoy las barras son 7 días
    [InlineData("hoy", 7, 10)]
    [InlineData("7d", 7, 30)]
    [InlineData("30d", 30, 70)]
    public async Task CP_HU92_04_la_cifra_es_del_periodo_y_las_barras_de_sus_dias(string periodo, int barras, int ganancia)
    {
        Factura(Local(Hoy, 9), productos: [(100m, 1, 0m)], costos: [90m]);
        Factura(Local(Hoy.AddDays(-6), 23), productos: [(100m, 1, 0m)], costos: [80m]);
        Factura(Local(Hoy.AddDays(-29), 0), productos: [(100m, 1, 0m)], costos: [60m]);
        Factura(Local(Hoy.AddDays(-30), 23), productos: [(100m, 1, 0m)], costos: [1m]); // fuera de los 30 días

        var m = await Margen(periodo);

        Assert.Equal(barras, m.Dias.Count);
        Assert.Equal(Hoy, m.Dias[^1].Dia);
        Assert.Equal(ganancia, m.Periodo.Monto);
        Assert.Equal(periodo == "hoy" ? 30 : ganancia, m.Dias.Sum(x => x.Ganancia.Monto));
    }

    [Fact] // CP-HU92-05: cambiar después el costo del producto no cambia la ganancia ya registrada
    public async Task CP_HU92_05_usa_el_costo_congelado_en_la_factura()
    {
        Factura(Local(Hoy, 9), productos: [(100m, 1, 0m)], costos: [60m]);
        foreach (var p in _bd.Db.Productos) p.Costo = 95m;
        _bd.Db.SaveChanges();

        Assert.Equal(40m, (await Margen("hoy")).Periodo.Monto);
    }

    // ---------- HU-85 DSH-10 Últimos cierres de caja ----------

    [Fact] // CP-HU85-01 y CP-HU85-02
    public async Task CP_HU85_01_02_muestra_los_5_mas_recientes_con_fecha_de_apertura_cajero_total_y_diferencia()
    {
        _bd.AgregarUsuario("ana.caja", "Secreta123", Rol.Cajero, nombre: "Ana Rosario");
        for (var i = 7; i >= 1; i--) Cierre(EstadoCierre.Aprobado, Local(Hoy.AddDays(-i), 18), total: 1000m + i);
        var apertura = Apertura(Local(Hoy.AddDays(-1), 7, 30), "ana.caja", EstadoApertura.CierreEnviado);
        Cierre(EstadoCierre.Pendiente, Local(Hoy, 1), total: 2500m, diferencia: -150m, apertura: apertura, cajero: "ana.caja");

        var c = (await Dashboard()).Graficos!.Cierres;

        Assert.Equal(5, c.Count);
        var primero = c[0];
        Assert.Equal(apertura.Id, primero.AperturaId);
        Assert.Equal(apertura.FechaUtc, primero.AperturaUtc); // la fecha de la apertura, no la del envío
        Assert.Equal("Ana Rosario", primero.Cajero);           // el nombre del cajero
        Assert.Equal(2500m, primero.TotalGeneral);
        Assert.Equal(-150m, primero.Diferencia);
        Assert.Equal([1001m, 1002m, 1003m, 1004m], c.Skip(1).Select(x => x.TotalGeneral)); // del más reciente al más antiguo
    }

    [Fact] // CP-HU85-04
    public async Task CP_HU85_04_un_pendiente_de_mas_de_24_horas_esta_atrasado()
    {
        Cierre(EstadoCierre.Pendiente, _bd.Reloj.Ahora.UtcDateTime.AddHours(-25));
        Cierre(EstadoCierre.Pendiente, _bd.Reloj.Ahora.UtcDateTime.AddHours(-2));
        Cierre(EstadoCierre.Aprobado, _bd.Reloj.Ahora.UtcDateTime.AddHours(-30));

        var c = (await Dashboard()).Graficos!.Cierres;

        Assert.Equal([false, false, true], c.Select(x => x.Atrasado)); // el aprobado nunca está atrasado
    }

    [Fact] // CP-HU85-05
    public async Task CP_HU85_05_un_cierre_rechazado_y_su_cierre_rehecho_son_filas_separadas()
    {
        var a = Apertura(Local(Hoy.AddDays(-1), 7), estado: EstadoApertura.Cerrada);
        Cierre(EstadoCierre.Rechazado, Local(Hoy.AddDays(-1), 18), diferencia: -500m, apertura: a);
        Cierre(EstadoCierre.Aprobado, Local(Hoy.AddDays(-1), 19), apertura: a);

        var c = (await Dashboard()).Graficos!.Cierres;

        Assert.Equal(2, c.Count);
        Assert.All(c, x => Assert.Equal(a.Id, x.AperturaId));
        Assert.Equal([EstadoCierre.Aprobado, EstadoCierre.Rechazado], c.Select(x => x.Estado));
    }

    [Fact] // CP-HU85-07
    public async Task CP_HU85_07_sin_cierres_la_lista_esta_vacia()
    {
        Assert.Empty((await Dashboard()).Graficos!.Cierres);
    }
}
