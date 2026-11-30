using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>
/// EP-13: servicio único de ventas (HU-77) y los indicadores del dashboard DSH-01 a DSH-06 (HU-79 a HU-81), sobre la base real
/// (SQLite en memoria). Las facturas se insertan con los montos ya calculados (RN-13) para controlar fecha, estado e ITBIS.
/// Las fechas son horas locales del servidor, que en producción es la de República Dominicana (TZ=America/Santo_Domingo, S-56).
/// </summary>
public class DashboardServiceTests : IDisposable
{
    private static readonly DateOnly Hoy = new(2026, 11, 28);
    private readonly BaseDatos _bd = new();
    private readonly VentasService _ventas;
    private readonly DashboardService _dash;
    private readonly int _sencillo, _profundo, _especial, _carro;
    private int _numero;

    public DashboardServiceTests()
    {
        _bd.Reloj.Ahora = Local(Hoy, 12);
        _ventas = new VentasService(_bd.Db);
        _dash = new DashboardService(_bd.Db, _bd.Reloj);
        int Tipo(string n) => _bd.Db.TiposLavado.Single(t => t.Nombre == n).Id;
        (_sencillo, _profundo, _especial) = (Tipo("Sencillo"), Tipo("Profundo"), Tipo("Especial"));
        _carro = _bd.Db.TiposVehiculo.OrderBy(t => t.Id).First().Id;
    }

    public void Dispose() => _bd.Dispose();

    // ---------- Ayudas ----------
    private static DateTime Local(DateOnly dia, int hora, int minuto = 0) =>
        DateTime.SpecifyKind(dia.ToDateTime(new TimeOnly(hora, minuto)), DateTimeKind.Local).ToUniversalTime();

    private static Periodo Dia(DateOnly d) => new(d, d);

    private AperturaCaja Apertura(DateTime fechaUtc, decimal fondo = 1000m, EstadoApertura estado = EstadoApertura.Abierta)
    {
        var a = new AperturaCaja { FechaUtc = fechaUtc, Usuario = "cajero1", FondoInicial = fondo, Estado = estado };
        _bd.Db.Aperturas.Add(a);
        _bd.Db.SaveChanges();
        return a;
    }

    private Usuario Lavador(string nombre, bool activo = true) => _bd.AgregarUsuario(nombre.ToLowerInvariant().Replace(' ', '.'), "Secreta123", Rol.Lavador, activo, nombre);

    private Producto Producto(string nombre, int existencias, bool activo = true)
    {
        var p = new Producto { Nombre = nombre, Precio = 100m, Existencias = existencias, Activo = activo };
        _bd.Db.Productos.Add(p);
        _bd.Db.SaveChanges();
        return p;
    }

    /// <summary>
    /// Inserta una factura. Cada lavada es (tipo de lavado, precio base, ITBIS, lavador, valor de pago) y cada producto
    /// (precio base unitario, cantidad, ITBIS de la línea). El total es la suma de todo.
    /// </summary>
    private Factura Factura(DateTime fechaUtc, MetodoPago metodo = MetodoPago.Efectivo, EstadoFactura estado = EstadoFactura.Generada,
        int? aperturaId = null, (int Tipo, decimal Base, decimal Itbis, int Lavador, decimal Pago)[]? lavadas = null,
        (decimal Base, int Cantidad, decimal Itbis)[]? productos = null)
    {
        aperturaId ??= (_bd.Db.Aperturas.OrderByDescending(a => a.Id).FirstOrDefault() ?? Apertura(fechaUtc)).Id;
        var f = new Factura
        {
            Numero = ++_numero, AperturaId = aperturaId.Value, FechaUtc = fechaUtc, Cliente = "Cliente general", CajeroUsuario = "cajero1",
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
            var prod = Producto("Prod " + Guid.NewGuid().ToString("N")[..8], 50);
            f.Productos.Add(new FacturaProducto { ProductoId = prod.Id, Producto = prod.Nombre, Cantidad = p.Cantidad, PrecioBase = p.Base, Itbis = p.Itbis, ExentoItbis = p.Itbis == 0 });
        }
        f.Subtotal = f.Lavadas.Sum(l => l.PrecioBase) + f.Productos.Sum(p => p.PrecioBase * p.Cantidad);
        f.Itbis = f.Lavadas.Sum(l => l.Itbis) + f.Productos.Sum(p => p.Itbis);
        f.Total = f.Subtotal + f.Itbis;
        _bd.Db.Facturas.Add(f);
        _bd.Db.SaveChanges();
        return f;
    }

    /// <summary>Factura solo de un producto sin ITBIS cuyo precio es el total pedido.</summary>
    private Factura Venta(decimal total, DateTime fechaUtc, MetodoPago metodo = MetodoPago.Efectivo, EstadoFactura estado = EstadoFactura.Generada, int? aperturaId = null) =>
        Factura(fechaUtc, metodo, estado, aperturaId, productos: [(total, 1, 0m)]);

    private async Task<DatosDashboard> Dashboard(string? periodo = null)
    {
        _bd.Db.ChangeTracker.Clear();
        var (r, d) = await _dash.CalcularAsync(periodo, Rol.Administrador);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return d!;
    }

    // ---------- HU-77 Servicio único de cálculo de ventas ----------
    [Fact] // CP-HU77-01 · CA-1 y CA-4
    public async Task El_servicio_devuelve_ventas_facturas_totales_por_metodo_y_montos_diarios()
    {
        var ana = Lavador("Ana Lav");
        Factura(Local(Hoy, 9), MetodoPago.Efectivo, lavadas: [(_sencillo, 500m, 90m, ana.Id, 100m)], productos: [(150m, 2, 54m)]);
        Factura(Local(Hoy, 10), MetodoPago.Tarjeta, lavadas: [(_sencillo, 300m, 0m, ana.Id, 100m)]);
        Factura(Local(Hoy.AddDays(-1), 15), MetodoPago.Transferencia, productos: [(100m, 1, 18m)]);

        var r = await _ventas.CalcularAsync(new Periodo(Hoy.AddDays(-1), Hoy));

        Assert.Equal((1362.00m, 3, 944.00m, 300.00m, 118.00m), (r.VentasNetas, r.Facturas, r.Totales.Efectivo, r.Totales.Tarjeta, r.Totales.Transferencia));
        Assert.Equal([new VentasDia(Hoy.AddDays(-1), 0.00m, 118.00m), new VentasDia(Hoy, 890.00m, 354.00m)], r.Dias);
        // RD$ con exactamente 2 decimales (RN-47): la escala del decimal es 2.
        foreach (var m in new[] { r.VentasNetas, r.Totales.Efectivo, r.Totales.Tarjeta, r.Totales.Transferencia }.Concat(r.Dias.SelectMany(d => new[] { d.Lavadas, d.Productos })))
            Assert.Equal(2, m.Scale);
    }

    [Theory] // CP-HU77-02 · CA-3: el día calendario de la factura en hora de República Dominicana
    [InlineData(27, 23, 59, 27)]
    [InlineData(28, 0, 0, 28)]
    [InlineData(28, 19, 59, 28)]
    [InlineData(28, 20, 0, 28)] // 20:00 en RD ya es el día siguiente en UTC: sigue contando en el 28
    [InlineData(28, 23, 59, 28)]
    public async Task Cada_venta_se_asigna_al_dia_local_de_la_factura(int dia, int hora, int minuto, int diaEsperado)
    {
        Venta(100m, Local(new DateOnly(2026, 11, dia), hora, minuto));

        var dias = await _ventas.PorDiaAsync(new Periodo(new DateOnly(2026, 11, 27), new DateOnly(2026, 11, 29)));

        Assert.Equal(3, dias.Count);
        foreach (var d in dias) Assert.Equal(d.Dia.Day == diaEsperado ? 100m : 0m, d.Total);
    }

    [Fact] // CP-HU77-03 · CA-5 (RNF-33): el cierre y el dashboard dan los mismos totales para el mismo conjunto de facturas
    public async Task El_cierre_y_el_dashboard_calculan_los_mismos_totales()
    {
        var a = Apertura(Local(Hoy, 7));
        Factura(Local(Hoy, 8), MetodoPago.Efectivo, aperturaId: a.Id, lavadas: [(_sencillo, 500m, 90m, Lavador("Luis Lav").Id, 100m)], productos: [(150m, 2, 54m)]);
        Venta(300m, Local(Hoy, 9), MetodoPago.Tarjeta, EstadoFactura.CancelacionSolicitada, a.Id);
        Venta(118m, Local(Hoy, 10), MetodoPago.Transferencia, aperturaId: a.Id);
        Venta(200m, Local(Hoy, 11), MetodoPago.Efectivo, EstadoFactura.Cancelada, a.Id);

        var cierre = (await new CierreService(_bd.Db, _bd.Reloj).ResumenAsync(a.Id))!;
        var dashboard = await Dashboard("hoy");

        Assert.Equal(1362.00m, cierre.TotalGeneral);
        Assert.Equal(cierre.TotalGeneral, dashboard.Ventas.VentasNetas);
        Assert.Equal((944.00m, 300.00m, 118.00m), (cierre.Efectivo, cierre.Tarjeta, cierre.Transferencia));
        Assert.Equal((cierre.Efectivo, cierre.Tarjeta, cierre.Transferencia),
            (dashboard.Ventas.Totales.Efectivo, dashboard.Ventas.Totales.Tarjeta, dashboard.Ventas.Totales.Transferencia));
        Assert.Equal(cierre.Facturas, dashboard.Ventas.Facturas);
    }

    [Fact] // CP-HU77-05 · CA-6 (CL-47, S-57): una factura cancelada después deja de sumar en la fecha en que se emitió
    public async Task Una_factura_cancelada_despues_deja_de_sumar_en_su_fecha()
    {
        var ayer = Venta(500m, Local(Hoy.AddDays(-1), 10));
        Venta(300m, Local(Hoy, 10));
        var semana = new Periodo(Hoy.AddDays(-6), Hoy);
        Assert.Equal(800m, (await _ventas.CalcularAsync(semana)).VentasNetas);

        _bd.Db.Facturas.Single(f => f.Id == ayer.Id).Estado = EstadoFactura.Cancelada;
        _bd.Db.SaveChanges();
        var r = await _ventas.CalcularAsync(semana);

        Assert.Equal((300m, 1), (r.VentasNetas, r.Facturas));
        Assert.Equal(0m, r.Dias.Single(d => d.Dia == Hoy.AddDays(-1)).Total);
        Assert.Equal(300m, r.Dias.Single(d => d.Dia == Hoy).Total);
    }

    public static TheoryData<string, decimal, int, decimal, decimal> CasosUnitarios => new()
    {
        // caso, ventas, cantidad, lavadas, productos (CP-HU77-06)
        { "periodo sin facturas", 0m, 0, 0m, 0m },
        { "factura con ITBIS", 590m, 1, 590m, 0m },
        { "factura sin ITBIS", 500m, 1, 500m, 0m },
        { "solo productos", 354m, 1, 0m, 354m },
        { "factura cancelada", 0m, 0, 0m, 0m },
        { "cancelación solicitada", 590m, 1, 590m, 0m },
    };

    [Theory] // CP-HU77-06 · CA-2 y CA-7
    [MemberData(nameof(CasosUnitarios))]
    public async Task Las_ventas_de_hoy_cubren_los_casos_de_la_historia(string caso, decimal ventas, int cantidad, decimal lavadas, decimal productos)
    {
        var lav = Lavador("Lav Caso");
        var ahora = Local(Hoy, 10);
        switch (caso)
        {
            case "factura con ITBIS": Factura(ahora, lavadas: [(_sencillo, 500m, 90m, lav.Id, 100m)]); break;
            case "factura sin ITBIS": Factura(ahora, lavadas: [(_sencillo, 500m, 0m, lav.Id, 100m)]); break;
            case "solo productos": Factura(ahora, productos: [(150m, 2, 54m)]); break;
            case "factura cancelada": Factura(ahora, estado: EstadoFactura.Cancelada, lavadas: [(_sencillo, 500m, 90m, lav.Id, 100m)]); break;
            case "cancelación solicitada": Factura(ahora, estado: EstadoFactura.CancelacionSolicitada, lavadas: [(_sencillo, 500m, 90m, lav.Id, 100m)]); break;
        }

        var r = await _ventas.CalcularAsync(Dia(Hoy));

        Assert.Equal((ventas, cantidad), (r.VentasNetas, r.Facturas));
        Assert.Equal((lavadas, productos), (r.Dias.Single().Lavadas, r.Dias.Single().Productos));
    }

    [Fact]
    public async Task Un_periodo_sin_facturas_devuelve_todos_sus_dias_en_cero()
    {
        var r = await _ventas.CalcularAsync(new Periodo(Hoy.AddDays(-6), Hoy));
        Assert.Equal(TotalesVentas.Vacio, r.Totales);
        Assert.Equal(7, r.Dias.Count);
        Assert.All(r.Dias, d => Assert.Equal(0m, d.Total));
    }

    // ---------- HU-76 Periodos y acceso ----------
    [Theory] // CP-HU76-03/04 · CA-3: los periodos cuentan el día de hoy (RN-40); un periodo desconocido es Hoy
    [InlineData(null, 0)]
    [InlineData("hoy", 0)]
    [InlineData("7d", 6)]
    [InlineData("30d", 29)]
    [InlineData("90d", 0)]
    public async Task El_periodo_cuenta_el_dia_de_hoy(string? clave, int diasAtras)
    {
        var d = await Dashboard(clave);
        Assert.Equal(new Periodo(Hoy.AddDays(-diasAtras), Hoy), d.Periodo);
        Assert.Equal(Hoy, d.Hoy);
    }

    [Theory] // CP-HU76-08/09 · CA-6 (CL-46, RNF-29): el servicio valida el rol en cada consulta
    [InlineData(Rol.Cajero)]
    [InlineData(Rol.Lavador)]
    public async Task Solo_el_administrador_puede_consultar_el_dashboard(Rol rol)
    {
        Venta(100m, Local(Hoy, 9));
        var (r, d) = await _dash.CalcularAsync("hoy", rol);
        Assert.False(r.Ok);
        Assert.Equal(DashboardService.SoloAdministrador, r.Errores["General"]);
        Assert.Null(d);
    }

    // ---------- HU-79 DSH-01 y DSH-02 ----------
    [Fact] // CP-HU79-01 · CA-1
    public async Task Ventas_netas_suma_solo_las_facturas_no_canceladas_del_periodo()
    {
        Venta(500m, Local(Hoy, 8)); Venta(750.50m, Local(Hoy, 9)); Venta(1200m, Local(Hoy, 10));
        Venta(300m, Local(Hoy, 11), estado: EstadoFactura.CancelacionSolicitada);
        Venta(999m, Local(Hoy, 11), estado: EstadoFactura.Cancelada);
        var d = await Dashboard();
        Assert.Equal((2750.50m, 4), (d.Ventas.VentasNetas, d.Ventas.Facturas));
        Assert.Equal("RD$2,750.50", DashboardFormato.Monto(d.Ventas.VentasNetas));
    }

    [Theory] // CP-HU79-02 · CA-1 y CA-3: el periodo cuenta hoy y excluye el día anterior a su inicio
    [InlineData(0, "hoy", 100)]
    [InlineData(1, "hoy", 0)]
    [InlineData(6, "7d", 100)]
    [InlineData(7, "7d", 0)]
    [InlineData(29, "30d", 100)]
    [InlineData(30, "30d", 0)]
    public async Task El_periodo_incluye_hoy_y_excluye_el_dia_anterior(int diasAtras, string periodo, int esperado)
    {
        Venta(100m, Local(Hoy.AddDays(-diasAtras), 10));
        var d = await Dashboard(periodo);
        Assert.Equal((esperado, esperado == 0 ? 0 : 1), ((int)d.Ventas.VentasNetas, d.Ventas.Facturas));
    }

    [Fact] // CP-HU79-03 · CA-2: lavadas de facturas no canceladas con su desglose por tipo, en el orden del catálogo
    public async Task Lavadas_realizadas_cuenta_las_de_facturas_no_canceladas_con_su_desglose()
    {
        var l = Lavador("Lav Tipos").Id;
        (int, decimal, decimal, int, decimal) L(int tipo) => (tipo, 100m, 0m, l, 50m);
        Factura(Local(Hoy, 8), lavadas: [L(_sencillo), L(_sencillo), L(_profundo)]);
        Factura(Local(Hoy, 9), lavadas: [L(_sencillo), L(_profundo), L(_especial)]);
        Factura(Local(Hoy, 10), estado: EstadoFactura.CancelacionSolicitada, lavadas: [L(_profundo)]);
        Factura(Local(Hoy, 11), estado: EstadoFactura.Cancelada, lavadas: [L(_sencillo), L(_sencillo)]);

        var d = await Dashboard();

        Assert.Equal(7, d.Lavadas);
        Assert.Equal([new LavadasDeTipo("Sencillo", 3), new LavadasDeTipo("Profundo", 3), new LavadasDeTipo("Especial", 1)], d.LavadasPorTipo);
        Assert.Equal(d.Lavadas, d.LavadasPorTipo.Sum(t => t.Cantidad));
    }

    [Fact] // CP-HU79-04 · CA-3: los elementos de periodo se recalculan al cambiarlo; los de estado actual no
    public async Task Ventas_y_lavadas_se_recalculan_con_el_periodo()
    {
        var l = Lavador("Lav Per").Id;
        Factura(Local(Hoy, 9), lavadas: [(_sencillo, 500m, 0m, l, 50m), (_sencillo, 500m, 0m, l, 50m)]);
        Factura(Local(Hoy.AddDays(-3), 9), lavadas: [(_sencillo, 500m, 0m, l, 50m)]);
        Factura(Local(Hoy.AddDays(-20), 9), lavadas: [(_sencillo, 250m, 0m, l, 50m)]);

        var hoy = await Dashboard("hoy"); var siete = await Dashboard("7d"); var treinta = await Dashboard("30d");

        Assert.Equal((1000m, 2, "HOY"), (hoy.Ventas.VentasNetas, hoy.Lavadas, hoy.Opcion.Etiqueta));
        Assert.Equal((1500m, 3, "7 DÍAS"), (siete.Ventas.VentasNetas, siete.Lavadas, siete.Opcion.Etiqueta));
        Assert.Equal((1750m, 4, "30 DÍAS"), (treinta.Ventas.VentasNetas, treinta.Lavadas, treinta.Opcion.Etiqueta));
        Assert.Equal(hoy.PorPagar, treinta.PorPagar); // DSH-04 no depende del periodo
    }

    [Fact] // CP-HU79-06 · CA-5: sin datos, cero (los textos los pone la vista)
    public async Task Sin_ventas_en_el_periodo_las_tarjetas_quedan_en_cero()
    {
        Venta(500m, Local(Hoy, 9), estado: EstadoFactura.Cancelada);
        var d = await Dashboard();
        Assert.Equal((0m, 0, 0), (d.Ventas.VentasNetas, d.Ventas.Facturas, d.Lavadas));
        Assert.Empty(d.LavadasPorTipo);
        Assert.Equal("RD$0.00", DashboardFormato.Monto(d.Ventas.VentasNetas));
    }

    // ---------- HU-80 DSH-03 y DSH-04 ----------
    [Fact] // CP-HU80-01 · CA-1
    public async Task Caja_actual_muestra_el_efectivo_esperado_de_la_apertura_abierta()
    {
        var a = Apertura(Local(Hoy, 8), 1000m);
        Venta(500m, Local(Hoy, 9), aperturaId: a.Id);
        Venta(250.50m, Local(Hoy, 9), aperturaId: a.Id);
        Venta(100m, Local(Hoy, 9), estado: EstadoFactura.CancelacionSolicitada, aperturaId: a.Id);
        Venta(300m, Local(Hoy, 9), estado: EstadoFactura.Cancelada, aperturaId: a.Id);
        Venta(800m, Local(Hoy, 9), MetodoPago.Tarjeta, aperturaId: a.Id);
        Venta(200m, Local(Hoy, 9), MetodoPago.Transferencia, aperturaId: a.Id);

        var caja = (await Dashboard()).Caja!;

        Assert.Equal((a.Id, 1000m, 1850.50m), (caja.AperturaId, caja.FondoInicial, caja.EfectivoEsperado));
        Assert.Equal(Local(Hoy, 8), caja.AperturaUtc);
    }

    [Fact] // CP-HU80-02 · CA-2: una apertura de varios días incluye las facturas de todos esos días, y no las de otra apertura
    public async Task El_efectivo_esperado_incluye_todos_los_dias_de_la_apertura()
    {
        var vieja = Apertura(Local(Hoy.AddDays(-5), 8), 1000m, EstadoApertura.Cerrada);
        Venta(999m, Local(Hoy.AddDays(-5), 9), aperturaId: vieja.Id);
        var a = Apertura(Local(Hoy.AddDays(-2), 18), 500m);
        Venta(100m, Local(Hoy.AddDays(-2), 19), aperturaId: a.Id);
        Venta(200m, Local(Hoy.AddDays(-1), 10), aperturaId: a.Id);
        Venta(300m, Local(Hoy, 10), aperturaId: a.Id);

        Assert.Equal(1100m, (await Dashboard()).Caja!.EfectivoEsperado);
    }

    [Theory] // CP-HU80-03 · CA-3 (CL-49, v15): una apertura con cierre enviado (pendiente, aprobado o rechazado) no está abierta
    [InlineData(null)]
    [InlineData(EstadoApertura.CierreEnviado)]
    [InlineData(EstadoApertura.Cerrada)]
    [InlineData(EstadoApertura.CierreRechazado)]
    public async Task Sin_apertura_abierta_no_hay_caja_actual(EstadoApertura? estado)
    {
        if (estado is { } e) Venta(500m, Local(Hoy, 9), aperturaId: Apertura(Local(Hoy, 8), 1000m, e).Id);
        Assert.Null((await Dashboard()).Caja);
    }

    [Fact] // CP-HU80-09 · CA-1 y CA-3: con el cierre de ayer enviado, la caja actual es solo la apertura nueva
    public async Task Despues_de_enviar_el_cierre_la_caja_actual_es_la_apertura_nueva()
    {
        var ayer = Apertura(Local(Hoy.AddDays(-1), 8), 1000m, EstadoApertura.CierreEnviado);
        Venta(500m, Local(Hoy.AddDays(-1), 9), aperturaId: ayer.Id);
        var nueva = Apertura(Local(Hoy, 9), 800m);
        Venta(200m, Local(Hoy, 10), aperturaId: nueva.Id);

        var caja = (await Dashboard()).Caja!;
        Assert.Equal((nueva.Id, 800m, 1000m), (caja.AperturaId, caja.FondoInicial, caja.EfectivoEsperado));
    }

    [Fact] // CP-HU80-04 · CA-4 y CA-5: lavadas pendientes de facturas no canceladas; descuentos y reintegros aparte, sin restar
    public async Task Por_pagar_suma_las_lavadas_pendientes_y_muestra_aparte_descuentos_y_reintegros()
    {
        var a = Lavador("Lavador A"); var b = Lavador("Lavador B");
        Factura(Local(Hoy, 8), lavadas: [(_sencillo, 300m, 0m, a.Id, 150m)]);
        Factura(Local(Hoy, 8), estado: EstadoFactura.CancelacionSolicitada, lavadas: [(_sencillo, 300m, 0m, a.Id, 200m)]);
        Factura(Local(Hoy, 8), lavadas: [(_sencillo, 300m, 0m, b.Id, 100m)]);
        Factura(Local(Hoy, 8), estado: EstadoFactura.Cancelada, lavadas: [(_sencillo, 300m, 0m, b.Id, 300m)]);
        var pagada = Factura(Local(Hoy.AddDays(-3), 8), lavadas: [(_sencillo, 300m, 0m, b.Id, 400m)]);
        var pago = new PagoLavador { LavadorId = b.Id, LavadorNombre = b.Nombre, FechaUtc = Local(Hoy.AddDays(-1), 8), Desde = Hoy.AddDays(-7), Hasta = Hoy.AddDays(-1), MontoBruto = 400m, MontoNeto = 400m, RegistradoPor = "admin" };
        pago.Lavadas.Add(new PagoLavadorLavada { FacturaLavadaId = pagada.Lavadas[0].Id, FacturaId = pagada.Id, ValorPago = 400m });
        _bd.Db.PagosLavador.Add(pago);
        _bd.Db.DescuentosPendientes.Add(new DescuentoPendiente { LavadorId = a.Id, Monto = 120m, FechaUtc = Local(Hoy, 9) });
        _bd.Db.DescuentosPendientes.Add(new DescuentoPendiente { LavadorId = a.Id, Monto = 999m, FechaUtc = Local(Hoy, 9), Estado = EstadoAjuste.Aplicado });
        _bd.Db.SaveChanges();
        var origen = _bd.Db.DescuentosPendientes.First();
        _bd.Db.ReintegrosPendientes.Add(new ReintegroPendiente { LavadorId = b.Id, Monto = 50m, FechaUtc = Local(Hoy, 9), OrigenDescuentoId = origen.Id, PagoRevertidoOrigenId = pago.Id });
        _bd.Db.SaveChanges();

        Assert.Equal(new PorPagarLavadores(450m, 3, 120m, 50m), (await Dashboard()).PorPagar);
    }

    [Fact] // CP-HU80-06 y 07 · CA-5 y CA-6: los descuentos no se restan aunque superen el bruto; los inactivos cuentan
    public async Task Por_pagar_incluye_lavadores_inactivos_y_no_resta_descuentos()
    {
        var activo = Lavador("Lavador D"); var inactivo = Lavador("Lavador E", activo: false);
        Factura(Local(Hoy, 8), lavadas: [(_sencillo, 300m, 0m, activo.Id, 100m)]);
        Factura(Local(Hoy.AddDays(-40), 8), lavadas: [(_sencillo, 300m, 0m, inactivo.Id, 150m), (_sencillo, 300m, 0m, inactivo.Id, 150m)]);
        _bd.Db.DescuentosPendientes.Add(new DescuentoPendiente { LavadorId = activo.Id, Monto = 150m, FechaUtc = Local(Hoy, 9) });
        _bd.Db.SaveChanges();

        Assert.Equal(new PorPagarLavadores(400m, 3, 150m, 0m), (await Dashboard("7d")).PorPagar);
    }

    // ---------- HU-81 DSH-05 y DSH-06 ----------
    private void Cierre(EstadoCierre estado, DateTime primerEnvioUtc, DateTime? envioUtc = null)
    {
        var a = Apertura(primerEnvioUtc.AddHours(-8), 1000m, estado == EstadoCierre.Pendiente ? EstadoApertura.CierreEnviado : EstadoApertura.Cerrada);
        _bd.Db.Cierres.Add(new CierreCaja { AperturaId = a.Id, Cajero = "cajero1", FechaEnvioUtc = envioUtc ?? primerEnvioUtc, PrimerEnvioUtc = primerEnvioUtc, Estado = estado });
        _bd.Db.SaveChanges();
    }

    private void SolicitudCancelacion(EstadoSolicitud estado = EstadoSolicitud.Pendiente)
    {
        var f = Venta(100m, Local(Hoy, 9), estado: estado == EstadoSolicitud.Pendiente ? EstadoFactura.CancelacionSolicitada : EstadoFactura.Generada);
        _bd.Db.SolicitudesCancelacion.Add(new SolicitudCancelacion { FacturaId = f.Id, Solicitante = "cajero1", FechaUtc = Local(Hoy, 10), Estado = estado });
        _bd.Db.SaveChanges();
    }

    [Fact] // CP-HU81-01 · CA-1
    public async Task Pendientes_muestra_cancelaciones_cierres_y_atrasados()
    {
        var ahora = _bd.Reloj.Ahora.UtcDateTime;
        SolicitudCancelacion(); SolicitudCancelacion(); SolicitudCancelacion(EstadoSolicitud.Rechazada);
        Cierre(EstadoCierre.Pendiente, ahora.AddHours(-25));
        Cierre(EstadoCierre.Pendiente, ahora.AddHours(-23));
        Cierre(EstadoCierre.Pendiente, ahora.AddHours(-1));
        Cierre(EstadoCierre.Aprobado, ahora.AddHours(-50));

        var p = (await Dashboard()).Pendientes;
        Assert.Equal((2, 3, 1, 5), (p.Cancelaciones, p.Cierres, p.Atrasados, p.Total));
    }

    [Theory] // CP-HU81-02 · CA-1 (RN-48): atrasado con más de 24 horas desde el primer envío, aunque se haya reenviado
    [InlineData(24 * 60 + 1, 0, 1)]
    [InlineData(24 * 60 - 1, 0, 0)]
    [InlineData(25 * 60, 60, 1)]
    public async Task Un_cierre_es_atrasado_con_mas_de_24_horas_desde_su_primer_envio(int minutosPrimerEnvio, int minutosReenvio, int atrasados)
    {
        var ahora = _bd.Reloj.Ahora.UtcDateTime;
        Cierre(EstadoCierre.Pendiente, ahora.AddMinutes(-minutosPrimerEnvio), minutosReenvio > 0 ? ahora.AddMinutes(-minutosReenvio) : null);
        Assert.Equal(atrasados, (await Dashboard()).Pendientes.Atrasados);
    }

    [Fact] // CP-HU81-04 · CA-3: solo activos; los 3 más negativos
    public async Task Existencias_negativas_cuenta_los_activos_y_muestra_los_tres_mas_negativos()
    {
        Producto("Cera líquida 16 oz HU81", -3); Producto("Shampoo HU81", -1); Producto("Ambientador HU81", -5);
        Producto("Toalla HU81", -2); Producto("Pulidor HU81", -4, activo: false); Producto("Silicona HU81", 7);

        var n = (await Dashboard()).Negativos;

        Assert.Equal(4, n.Cantidad);
        Assert.Equal(["Ambientador HU81", "Cera líquida 16 oz HU81", "Toalla HU81"], n.Primeros.Select(p => p.Nombre));
        Assert.Equal([-5, -3, -2], n.Primeros.Select(p => p.Existencias));
    }

    [Fact] // CP-HU81-08 · CA-3 (v15): con existencias empatadas, por nombre de la A a la Z
    public async Task Con_existencias_empatadas_se_ordena_por_nombre()
    {
        Producto("Bravo HU81", -2); Producto("Charlie HU81", -2); Producto("alfa HU81", -2); Producto("Delta HU81", -4);
        var n = (await Dashboard()).Negativos;
        Assert.Equal(4, n.Cantidad);
        Assert.Equal(["Delta HU81", "alfa HU81", "Bravo HU81"], n.Primeros.Select(p => p.Nombre));
    }

    [Fact] // CP-HU81-07 · CA-5
    public async Task Sin_pendientes_ni_negativos_todo_queda_en_cero()
    {
        Producto("Positivo", 3);
        var d = await Dashboard();
        Assert.Equal(new PendientesAprobacion(0, 0, 0), d.Pendientes);
        Assert.Equal(0, d.Negativos.Cantidad);
        Assert.Empty(d.Negativos.Primeros);
    }

    // ---------- Formatos (RNF-30, v15) ----------
    [Theory]
    [InlineData(0, "RD$0.00")]
    [InlineData(1250, "RD$1,250.00")]
    [InlineData(2750.5, "RD$2,750.50")]
    [InlineData(1234567.891, "RD$1,234,567.89")]
    public void Los_montos_llevan_RD_sin_espacio_separador_de_miles_y_2_decimales(decimal v, string texto) =>
        Assert.Equal(texto, DashboardFormato.Monto(v));

    [Fact]
    public void Las_existencias_negativas_usan_el_signo_menos() => Assert.Equal("−3", DashboardFormato.Existencias(-3));
}
