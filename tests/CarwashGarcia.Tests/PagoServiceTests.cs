using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>
/// EP-09 Pago a lavadores (HU-54 a HU-60) sobre la base real (SQLite en memoria). Los nombres de las pruebas siguen los casos
/// de prueba de Jira (CP-HU54-01 …). Los descuentos por cancelar una factura con lavadas pagadas los crea HU-41 al cancelar
/// con la casilla «Cancelar y descontar del pago siguiente» (<see cref="CancelarDescontando"/>).
/// </summary>
public class PagoServiceTests : IDisposable
{
    private const int Sencillo = 1, Profundo = 2, Motor = 1, Carro = 2;

    private readonly BaseDatos _bd = new();
    private readonly FacturaService _fac;
    private readonly CancelacionService _can;
    private readonly PagoService _pag;
    private readonly Usuario _luis, _pedro;

    public PagoServiceTests()
    {
        _bd.Reloj.Ahora = Local(new DateOnly(2026, 3, 15), 12);
        _fac = new FacturaService(_bd.Db, _bd.Reloj);
        _can = new CancelacionService(_bd.Db, _bd.Reloj);
        _pag = new PagoService(_bd.Db, _bd.Reloj);
        Assert.True(new CajaService(_bd.Db, _bd.Reloj).AbrirAsync("1000", "cajero1", Rol.Cajero).GetAwaiter().GetResult().Ok);
        _luis = _bd.AgregarUsuario("luis", "Secreta123", Rol.Lavador, nombre: "Luis Lavador");
        _pedro = _bd.AgregarUsuario("pedro", "Secreta123", Rol.Lavador, nombre: "Pedro Lavador");
        Combo(Sencillo, Carro, "250", "100");
        Combo(Profundo, Carro, "500", "180");
        Combo(Sencillo, Motor, "150", "60");
    }

    public void Dispose() => _bd.Dispose();

    // ---------- Soporte ----------
    private void Combo(int lavado, int vehiculo, string tarifa, string valorPago)
    {
        Assert.True(_bd.Catalogo.RegistrarAsync(CampoDinero.Tarifa, lavado, vehiculo, tarifa, "admin1", Rol.Administrador).GetAwaiter().GetResult().Ok);
        Assert.True(_bd.Catalogo.RegistrarAsync(CampoDinero.ValorPago, lavado, vehiculo, valorPago, "admin1", Rol.Administrador).GetAwaiter().GetResult().Ok);
    }

    private static DateTimeOffset Local(DateOnly dia, int hora, int minuto = 0, int segundo = 0) =>
        new(DateTime.SpecifyKind(dia.ToDateTime(new TimeOnly(hora, minuto, segundo)), DateTimeKind.Local).ToUniversalTime());

    private DateOnly Hoy => Periodo.Hoy(_bd.Reloj);
    private Periodo Ultimos(int dias) => new(Hoy.AddDays(-(dias - 1)), Hoy);

    /// <summary>Factura con una lavada por cada combinación indicada (por defecto, Sencillo × Carro: valor de pago 100).</summary>
    private async Task<Factura> Facturar(Usuario lavador, params (int Lavado, int Vehiculo)[] combos)
    {
        if (combos.Length == 0) combos = [(Sencillo, Carro)];
        var lavadas = combos.Select(c => new LavadaFila { LavadoId = c.Lavado, VehiculoId = c.Vehiculo, LavadorId = lavador.Id, Placa = "A123456" }).ToArray();
        var (r, id) = await _fac.GenerarAsync(new BorradorFactura(null, false, MetodoPago.Efectivo, null, lavadas, []), "cajero1", "Cajero", Rol.Cajero);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        _bd.Db.ChangeTracker.Clear();
        return (await _fac.ObtenerAsync(id!.Value))!;
    }

    private async Task<Factura> FacturarEl(DateTimeOffset cuando, Usuario lavador, params (int, int)[] combos)
    {
        var antes = _bd.Reloj.Ahora;
        _bd.Reloj.Ahora = cuando;
        try { return await Facturar(lavador, combos); }
        finally { _bd.Reloj.Ahora = antes; }
    }

    private async Task<CalculoPago> Calcular(Usuario lavador, Periodo? periodo = null)
    {
        var (r, c) = await _pag.CalcularAsync(lavador.Id, periodo ?? Ultimos(30), Rol.Administrador);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return c!;
    }

    /// <summary>Calcula y confirma el pago, como lo hace la pantalla.</summary>
    private async Task<int> Pagar(Usuario lavador, Periodo? periodo = null)
    {
        var c = await Calcular(lavador, periodo);
        var (r, id) = await _pag.RegistrarAsync(lavador.Id, c.Periodo, c.Firma, "admin1", Rol.Administrador, OrigenPago.Fuera);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        _bd.Db.ChangeTracker.Clear();
        return id!.Value;
    }

    private async Task Revertir(int pagoId, string actor = "admin2")
    {
        var r = await _pag.RevertirAsync(pagoId, actor, Rol.Administrador);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        _bd.Db.ChangeTracker.Clear();
    }

    private async Task Cancelar(Factura f)
    {
        Assert.True((await _can.CancelarDirectamenteAsync(f.Id, "Error del cajero", "admin1", Rol.Administrador)).Ok);
        _bd.Db.ChangeTracker.Clear();
    }

    /// <summary>Cancela una factura con lavadas ya pagadas marcando la casilla (HU-41) y devuelve el descuento que se creó.</summary>
    private async Task<DescuentoPendiente> CancelarDescontando(Factura f)
    {
        Assert.True((await _can.CancelarDirectamenteAsync(f.Id, "Error del cajero", "admin1", Rol.Administrador, descontarPagadas: true)).Ok);
        _bd.Db.ChangeTracker.Clear();
        var lavada = await _bd.Db.FacturaLavadas.AsNoTracking().SingleAsync(l => l.FacturaId == f.Id);
        return await _bd.Db.DescuentosPendientes.AsNoTracking().SingleAsync(d => d.OrigenFacturaLavadaId == lavada.Id);
    }

    private Task<DescuentoPendiente> Descuento(int id) => _bd.Db.DescuentosPendientes.AsNoTracking().SingleAsync(d => d.Id == id);
    private Task<ReintegroPendiente> Reintegro(int id) => _bd.Db.ReintegrosPendientes.AsNoTracking().SingleAsync(x => x.Id == id);
    private Task<PagoLavador> Pago(int id) => _bd.Db.PagosLavador.AsNoTracking().Include(p => p.Lavadas).SingleAsync(p => p.Id == id);

    /// <summary>
    /// El saldo del lavador siempre cuadra: lo pagado en pagos vigentes, más sus reintegros pendientes, menos sus descuentos
    /// pendientes, es igual al valor de las lavadas pagadas cuya factura no está cancelada. Se comprueba tras cada paso.
    /// </summary>
    private async Task SaldoCuadra(Usuario lavador)
    {
        var db = _bd.Db;
        var netoVigente = (await db.PagosLavador.AsNoTracking().Where(p => p.LavadorId == lavador.Id && p.Estado == EstadoPago.Vigente).Select(p => p.MontoNeto).ToListAsync()).Sum();
        var reintegros = (await db.ReintegrosPendientes.AsNoTracking().Where(x => x.LavadorId == lavador.Id && x.Estado == EstadoAjuste.Pendiente).Select(x => x.Monto).ToListAsync()).Sum();
        var descuentos = (await db.DescuentosPendientes.AsNoTracking().Where(d => d.LavadorId == lavador.Id && d.Estado == EstadoAjuste.Pendiente).Select(d => d.Monto).ToListAsync()).Sum();
        var lavadasPagadas = (await (from d in db.PagoLavadorLavadas.AsNoTracking()
                                     where d.Vigente
                                     join l in db.FacturaLavadas.AsNoTracking() on d.FacturaLavadaId equals l.Id
                                     join f in db.Facturas.AsNoTracking() on l.FacturaId equals f.Id
                                     where l.LavadorId == lavador.Id && f.Estado != EstadoFactura.Cancelada
                                     select d.ValorPago).ToListAsync()).Sum();
        Assert.Equal(lavadasPagadas, netoVigente + reintegros - descuentos);
    }

    // ---------- HU-54 Seleccionar lavador y periodo ----------
    [Theory] // CP-HU54-01
    [InlineData(Rol.Cajero)]
    [InlineData(Rol.Lavador)]
    public async Task CP_HU54_01_El_modulo_es_exclusivo_del_administrador(Rol rol)
    {
        var f = await Facturar(_luis);
        Assert.Equal(PagoService.SoloAdministrador, (await _pag.CalcularAsync(_luis.Id, Ultimos(7), rol)).Resultado.Errores["General"]);
        var c = await Calcular(_luis, Ultimos(7));
        Assert.Equal(PagoService.SoloAdministrador, (await _pag.RegistrarAsync(_luis.Id, c.Periodo, c.Firma, "x", rol, OrigenPago.Fuera)).Resultado.Errores["General"]);
        var pago = await Pagar(_luis, Ultimos(7));
        Assert.Equal(PagoService.SoloAdministrador, (await _pag.RevertirAsync(pago, "x", rol)).Errores["General"]);
        Assert.Equal(EstadoPago.Vigente, (await Pago(pago)).Estado);
        Assert.Equal(f.Id, Assert.Single((await Pago(pago)).Lavadas).FacturaId);
    }

    [Fact] // HU-95: lo pendiente de cada lavador; la suma es la tarjeta DSH-04
    public async Task HU95_Lo_pendiente_por_lavador_suma_lo_mismo_que_el_dashboard()
    {
        await CancelarDescontando(await PagadaDe(_luis));
        await FacturarEl(_bd.Reloj.Ahora.AddDays(-40), _luis);
        await Facturar(_luis);
        await Facturar(_pedro);
        await Cancelar(await Facturar(_pedro));

        var filas = await _pag.PendientesPorLavadorAsync();
        Assert.Equal([_luis.Id, _pedro.Id], filas.Select(f => f.LavadorId));
        Assert.Equal((2, 1), (filas[0].Lavadas, filas[1].Lavadas));
        Assert.True(filas[0].Descuentos > 0);
        Assert.Equal(_bd.Reloj.Ahora.AddDays(-40).UtcDateTime, filas[0].PrimeraUtc);
        var (_, d) = await new DashboardService(_bd.Db, _bd.Reloj).CalcularAsync("hoy", Rol.Administrador);
        Assert.Equal((d!.PorPagar.Lavadas, d.PorPagar.Bruto, d.PorPagar.Descuentos, d.PorPagar.Reintegros),
            (filas.Sum(f => f.Lavadas), filas.Sum(f => f.Bruto), filas.Sum(f => f.Descuentos), filas.Sum(f => f.Reintegros)));

        async Task<Factura> PagadaDe(Usuario lavador)
        {
            var f = await Facturar(lavador);
            await Pagar(lavador);
            return f;
        }
    }

    [Fact] // CP-HU54-02, CL-27
    public async Task CP_HU54_02_Solo_aparecen_lavadores_activos_y_el_pago_es_de_uno_en_uno()
    {
        var inactivo = _bd.AgregarUsuario("ana", "Secreta123", Rol.Lavador, nombre: "Ana Inactiva");
        await Facturar(inactivo);
        await _bd.Db.Usuarios.Where(u => u.Id == inactivo.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Activo, false));
        var cajero = _bd.AgregarUsuario("caja2", "Secreta123", Rol.Cajero);

        var activos = await _pag.LavadoresActivosAsync();
        Assert.Equal(["Luis Lavador", "Pedro Lavador"], activos.Select(l => l.Nombre));
        Assert.Contains(await _pag.LavadoresAsync(), l => l.Id == inactivo.Id && !l.Activo); // el historial sí lo muestra

        foreach (var id in new[] { inactivo.Id, cajero.Id, 9999 })
            Assert.Equal(PagoService.LavadorNoDisponible, (await _pag.CalcularAsync(id, Ultimos(7), Rol.Administrador)).Resultado.Errores["LavadorId"]);

        // Sus pendientes se conservan y reaparecen si se reactiva (CL-27).
        await _bd.Db.Usuarios.Where(u => u.Id == inactivo.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Activo, true));
        Assert.Single((await Calcular(inactivo)).Lavadas);
    }

    [Fact] // CP-HU05-04, CP-HU06-04, CL-27: desactivar y reactivar con las operaciones reales del administrador
    public async Task CP_HU05_04_y_CP_HU06_04_Un_lavador_inactivo_sale_de_pagos_y_al_reactivarlo_vuelve_con_sus_pendientes()
    {
        var lavador = _bd.AgregarUsuario("ana", "Secreta123", Rol.Lavador, nombre: "Ana Pendiente");
        var admin = _bd.AgregarUsuario("admin9", "Secreta123", Rol.Administrador);
        await Facturar(lavador);

        Assert.True((await _bd.Usuarios.DesactivarAsync(lavador.Id, admin.Id, "admin9")).Ok);
        _bd.Db.ChangeTracker.Clear();
        Assert.DoesNotContain(await _pag.LavadoresActivosAsync(), l => l.Id == lavador.Id);
        Assert.Equal(PagoService.LavadorNoDisponible, (await _pag.CalcularAsync(lavador.Id, Ultimos(7), Rol.Administrador)).Resultado.Errores["LavadorId"]);

        Assert.True((await _bd.Usuarios.ReactivarAsync(lavador.Id, "admin9")).Ok);
        _bd.Db.ChangeTracker.Clear();
        Assert.Contains(await _pag.LavadoresActivosAsync(), l => l.Id == lavador.Id);
        Assert.Single((await Calcular(lavador)).Lavadas); // la lavada de antes sigue pendiente
    }

    [Fact] // CP-HU54-03, RN-40, S-35
    public void CP_HU54_03_Los_atajos_cuentan_el_dia_de_hoy()
    {
        var hoy = new DateOnly(2026, 3, 15);
        Assert.Equal(new Periodo(new DateOnly(2026, 3, 9), hoy), Periodo.Dias7.Aplicar(hoy));   // hoy + 6 anteriores
        Assert.Equal(new Periodo(new DateOnly(2026, 3, 1), hoy), Periodo.Dias15.Aplicar(hoy));  // hoy + 14
        Assert.Equal(new Periodo(new DateOnly(2026, 2, 14), hoy), Periodo.Dias30.Aplicar(hoy)); // hoy + 29
        Assert.Equal(new Periodo(new DateOnly(2025, 12, 15), hoy), Periodo.Meses3.Aplicar(hoy)); // mismo día de hace 3 meses
        Assert.Equal(new Periodo(new DateOnly(2025, 9, 15), hoy), Periodo.Meses6.Aplicar(hoy));
        Assert.Equal(["7d", "15d", "30d"], Periodo.AtajosPago.Select(a => a.Clave));

        // Un atajo manda sobre las fechas escritas; sin fechas se proponen los últimos 7 días; un atajo ajeno se ignora.
        Assert.Equal(Periodo.Dias15.Aplicar(hoy), Periodo.Resolver(new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 2), "15d", Periodo.AtajosPago, Periodo.Dias7, hoy));
        Assert.Equal(Periodo.Dias7.Aplicar(hoy), Periodo.Resolver(null, null, null, Periodo.AtajosPago, Periodo.Dias7, hoy));
        Assert.Equal(new Periodo(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 5)),
            Periodo.Resolver(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 5), "6m", Periodo.AtajosPago, Periodo.Dias7, hoy));
        Assert.Equal("15d", Periodo.Dias15.Aplicar(hoy).AtajoActivo(Periodo.AtajosPago, hoy));
    }

    [Fact] // CP-HU54-04, CL-22
    public async Task CP_HU54_04_Se_rechaza_un_rango_con_la_fecha_de_inicio_posterior_a_la_final()
    {
        await Facturar(_luis);
        var invertido = new Periodo(Hoy, Hoy.AddDays(-1));
        Assert.False(invertido.Valido);
        Assert.Equal(Periodo.RangoInvalido, (await _pag.CalcularAsync(_luis.Id, invertido, Rol.Administrador)).Resultado.Errores["Periodo"]);
        var c = await Calcular(_luis, Ultimos(7));
        Assert.Equal(Periodo.RangoInvalido, (await _pag.RegistrarAsync(_luis.Id, invertido, c.Firma, "admin1", Rol.Administrador, OrigenPago.Fuera)).Resultado.Errores["Periodo"]);
        Assert.Equal(0, await _bd.Db.PagosLavador.CountAsync());
        Assert.True(new Periodo(Hoy, Hoy).Valido); // un solo día sí es válido
    }

    [Fact] // CP-HU54-05
    public void CP_HU54_05_El_selector_de_periodo_es_el_mismo_del_historial_del_lavador()
    {
        // Mismo tipo, mismas reglas: el historial agrega 3 y 6 meses a los atajos del pago (RF-78, RF-91).
        Assert.Equal(Periodo.AtajosPago, Periodo.AtajosHistorial.Take(3));
        Assert.Equal(["3m", "6m"], Periodo.AtajosHistorial.Skip(3).Select(a => a.Clave));
    }

    // ---------- HU-55 Calcular el pago ----------
    [Fact] // CP-HU55-01, CL-24
    public async Task CP_HU55_01_Incluye_solo_las_lavadas_del_periodo_no_pagadas_y_no_canceladas()
    {
        var hoy = Hoy;
        var dentro = await FacturarEl(Local(hoy.AddDays(-2), 10), _luis);
        var fuera = await FacturarEl(Local(hoy.AddDays(-10), 10), _luis);          // fuera del periodo
        var cancelada = await FacturarEl(Local(hoy.AddDays(-1), 10), _luis);       // factura cancelada
        await Cancelar(cancelada);
        await FacturarEl(Local(hoy.AddDays(-1), 11), _pedro);                     // de otro lavador
        var pagada = await FacturarEl(Local(hoy.AddDays(-20), 10), _luis);
        await Pagar(_luis, new Periodo(hoy.AddDays(-20), hoy.AddDays(-20)));       // ya pagada

        var c = await Calcular(_luis, Ultimos(7));
        Assert.Equal([dentro.Id], c.Lavadas.Select(l => l.FacturaId));
        // Un periodo que se solapa con el pago anterior solo trae lo no pagado (CL-24).
        Assert.Equal([fuera.Id, dentro.Id], (await Calcular(_luis, Ultimos(30))).Lavadas.Select(l => l.FacturaId));
        Assert.DoesNotContain(pagada.Id, (await Calcular(_luis, Ultimos(30))).Lavadas.Select(l => l.FacturaId));
    }

    [Fact] // CP-HU55-02, S-14
    public async Task CP_HU55_02_Las_lavadas_de_los_dias_limite_del_periodo_se_incluyen()
    {
        var desde = Hoy.AddDays(-6);
        var primera = await FacturarEl(Local(desde, 0, 0, 30), _luis);        // primer minuto del primer día
        var ultima = await FacturarEl(Local(Hoy, 23, 59, 30), _luis);         // último minuto del último día
        await FacturarEl(Local(desde.AddDays(-1), 23, 59, 30), _luis);        // la víspera: fuera
        await FacturarEl(Local(Hoy.AddDays(1), 0, 0, 30), _luis);             // el día siguiente: fuera

        var c = await Calcular(_luis, new Periodo(desde, Hoy));
        Assert.Equal([primera.Id, ultima.Id], c.Lavadas.Select(l => l.FacturaId));
    }

    [Fact] // CP-HU55-03, RF-80, RF-126
    public async Task CP_HU55_03_Bruto_es_la_suma_de_valores_congelados_y_neto_resta_descuentos_y_suma_reintegros()
    {
        await Facturar(_luis, (Sencillo, Carro), (Profundo, Carro), (Sencillo, Motor)); // 100 + 180 + 60
        // El valor de pago cambia después de facturar: el pago usa el congelado (RN-33, CL-26).
        Assert.True((await _bd.Catalogo.ModificarAsync(CampoDinero.ValorPago, Sencillo, Carro, "999", "admin1", Rol.Administrador)).Ok);
        var vieja = await Facturar(_pedro);
        await Pagar(_pedro);
        await CancelarDescontando(vieja); // la lavada pagada de Pedro genera su propio descuento; los de Luis se agregan a mano
        _bd.Db.DescuentosPendientes.Add(new DescuentoPendiente { LavadorId = _luis.Id, Monto = 50m, FechaUtc = _bd.Reloj.Ahora.UtcDateTime });
        await _bd.Db.SaveChangesAsync();
        var d = await _bd.Db.DescuentosPendientes.AsNoTracking().SingleAsync(x => x.LavadorId == _luis.Id);
        _bd.Db.ReintegrosPendientes.Add(new ReintegroPendiente { LavadorId = _luis.Id, Monto = 20m, FechaUtc = _bd.Reloj.Ahora.UtcDateTime, OrigenDescuentoId = d.Id, PagoRevertidoOrigenId = (await _bd.Db.PagosLavador.SingleAsync()).Id });
        await _bd.Db.SaveChangesAsync();
        _bd.Db.ChangeTracker.Clear();

        var c = await Calcular(_luis);
        Assert.Equal(340m, c.MontoBruto);
        Assert.Equal(50m, c.TotalDescuentos);
        Assert.Equal(20m, c.TotalReintegros);
        Assert.Equal(310m, c.MontoNeto); // 340 − 50 + 20
        Assert.True(c.PuedeRegistrar);
    }

    [Fact] // CP-HU55-04
    public async Task CP_HU55_04_Se_muestra_el_detalle_de_lavadas_descuentos_y_reintegros()
    {
        var f = await Facturar(_luis, (Profundo, Carro));
        var pagada = await Facturar(_luis);
        await Pagar(_luis);
        var d = await CancelarDescontando(pagada);
        var nueva = await Facturar(_luis, (Sencillo, Motor));

        var c = await Calcular(_luis);
        var l = Assert.Single(c.Lavadas);
        Assert.Equal((nueva.Id, nueva.Numero, "Sencillo", "Motor", "A123456", 60m), (l.FacturaId, l.FacturaNumero, l.Lavado, l.Vehiculo, l.Placa, l.ValorPago));
        var a = Assert.Single(c.Descuentos);
        Assert.Equal((d.Id, 100m, EstadoAjuste.Pendiente), (a.Id, a.Monto, a.Estado));
        Assert.Contains(pagada.NumeroFormato, a.Origen);
        Assert.Empty(c.Reintegros);
        Assert.Equal(-40m, c.MontoNeto);
        Assert.DoesNotContain(f.Id, c.Lavadas.Select(x => x.FacturaId)); // la de Profundo ya se pagó
    }

    [Fact] // CP-HU55-05, CL-23, S-16
    public async Task CP_HU55_05_Sin_lavadas_ni_ajustes_se_informa_monto_0_y_no_se_registra()
    {
        var c = await Calcular(_luis);
        Assert.Equal((0m, 0m), (c.MontoBruto, c.MontoNeto));
        Assert.Equal(PagoService.SinNadaQuePagar, c.Impedimento);
        Assert.Equal(PagoService.SinNadaQuePagar, (await _pag.RegistrarAsync(_luis.Id, c.Periodo, c.Firma, "admin1", Rol.Administrador, OrigenPago.Fuera)).Resultado.Errores["General"]);

        // Con ajustes pendientes pero sin lavadas tampoco: no se registra un pago con bruto 0 (S-16).
        _bd.Db.DescuentosPendientes.Add(new DescuentoPendiente { LavadorId = _luis.Id, Monto = 10m, FechaUtc = _bd.Reloj.Ahora.UtcDateTime });
        await _bd.Db.SaveChangesAsync();
        _bd.Db.ChangeTracker.Clear();
        var c2 = await Calcular(_luis);
        Assert.Equal(PagoService.SinLavadas, c2.Impedimento);
        Assert.Equal(PagoService.SinLavadas, (await _pag.RegistrarAsync(_luis.Id, c2.Periodo, c2.Firma, "admin1", Rol.Administrador, OrigenPago.Fuera)).Resultado.Errores["General"]);
        Assert.Equal(0, await _bd.Db.PagosLavador.CountAsync());
    }

    // ---------- HU-56 Impedir pagos con neto negativo ----------
    [Fact] // CP-HU56-01, CP-HU56-02, CL-12
    public async Task CP_HU56_Con_neto_negativo_no_se_registra_se_informa_cuanto_falta_y_todo_sigue_pendiente()
    {
        var f = await Facturar(_luis);                       // 100
        _bd.Db.DescuentosPendientes.Add(new DescuentoPendiente { LavadorId = _luis.Id, Monto = 150m, FechaUtc = _bd.Reloj.Ahora.UtcDateTime });
        await _bd.Db.SaveChangesAsync();
        _bd.Db.ChangeTracker.Clear();

        var c = await Calcular(_luis);
        Assert.Equal(-50m, c.MontoNeto);
        Assert.False(c.PuedeRegistrar);
        Assert.Equal(PagoService.NetoNegativo(50m), c.Impedimento);
        Assert.Contains("faltan RD$50.00", c.Impedimento);
        var (r, id) = await _pag.RegistrarAsync(_luis.Id, c.Periodo, c.Firma, "admin1", Rol.Administrador, OrigenPago.Fuera);
        Assert.Equal(PagoService.NetoNegativo(50m), r.Errores["General"]);
        Assert.Null(id);

        Assert.Equal(0, await _bd.Db.PagosLavador.CountAsync());
        Assert.Equal(EstadoAjuste.Pendiente, (await _bd.Db.DescuentosPendientes.AsNoTracking().SingleAsync()).Estado);
        Assert.Equal([f.Id], (await Calcular(_luis)).Lavadas.Select(l => l.FacturaId));
    }

    [Fact] // CP-HU56-03, CL-44, S-52
    public async Task CP_HU56_03_Con_neto_exactamente_0_se_registra_en_RD_0()
    {
        await Facturar(_luis);                               // 100
        _bd.Db.DescuentosPendientes.Add(new DescuentoPendiente { LavadorId = _luis.Id, Monto = 100m, FechaUtc = _bd.Reloj.Ahora.UtcDateTime });
        await _bd.Db.SaveChangesAsync();
        _bd.Db.ChangeTracker.Clear();

        var id = await Pagar(_luis);
        var p = await Pago(id);
        Assert.Equal((100m, 100m, 0m, 0m), (p.MontoBruto, p.DescuentosAplicados, p.ReintegrosAplicados, p.MontoNeto));
        Assert.Equal(EstadoAjuste.Aplicado, (await _bd.Db.DescuentosPendientes.AsNoTracking().SingleAsync()).Estado);
        Assert.Empty((await Calcular(_luis)).Lavadas);
    }

    // ---------- HU-57 Confirmar y registrar ----------
    [Fact] // CP-HU57-01, CP-HU57-02
    public async Task CP_HU57_01_02_El_pago_guarda_todos_sus_datos_y_deja_las_lavadas_pagadas_y_los_ajustes_aplicados()
    {
        var f1 = await FacturarEl(Local(Hoy.AddDays(-3), 9), _luis, (Profundo, Carro));
        var f2 = await FacturarEl(Local(Hoy.AddDays(-1), 9), _luis);
        var otra = await Facturar(_pedro);
        await Pagar(_pedro);
        await CancelarDescontando(otra); // la lavada pagada de Pedro genera su propio descuento; el de Luis se agrega a mano
        _bd.Db.DescuentosPendientes.Add(new DescuentoPendiente { LavadorId = _luis.Id, Monto = 30m, FechaUtc = _bd.Reloj.Ahora.UtcDateTime });
        await _bd.Db.SaveChangesAsync();
        var d = await _bd.Db.DescuentosPendientes.AsNoTracking().SingleAsync(x => x.LavadorId == _luis.Id);
        _bd.Db.ReintegrosPendientes.Add(new ReintegroPendiente { LavadorId = _luis.Id, Monto = 5m, FechaUtc = _bd.Reloj.Ahora.UtcDateTime, OrigenDescuentoId = d.Id, PagoRevertidoOrigenId = (await _bd.Db.PagosLavador.SingleAsync()).Id });
        await _bd.Db.SaveChangesAsync();
        _bd.Db.ChangeTracker.Clear();

        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(7));
        var periodo = Ultimos(7);
        var id = await Pagar(_luis, periodo);
        var p = await Pago(id);
        Assert.Equal((_luis.Id, "Luis Lavador", _bd.Reloj.Ahora.UtcDateTime, periodo.Desde, periodo.Hasta, "admin1", EstadoPago.Vigente),
            (p.LavadorId, p.LavadorNombre, p.FechaUtc, p.Desde, p.Hasta, p.RegistradoPor, p.Estado));
        Assert.Equal((280m, 30m, 5m, 255m), (p.MontoBruto, p.DescuentosAplicados, p.ReintegrosAplicados, p.MontoNeto));
        Assert.Equal([(f1.Id, 180m), (f2.Id, 100m)], p.Lavadas.OrderBy(l => l.FacturaId).Select(l => (l.FacturaId, l.ValorPago)));
        Assert.All(p.Lavadas, l => Assert.True(l.Vigente));

        Assert.Equal((EstadoAjuste.Aplicado, (int?)id), ((await Descuento(d.Id)).Estado, (await Descuento(d.Id)).PagoAplicadoId));
        var reintegro = await _bd.Db.ReintegrosPendientes.AsNoTracking().SingleAsync();
        Assert.Equal((EstadoAjuste.Aplicado, (int?)id), (reintegro.Estado, reintegro.PagoAplicadoId));
        Assert.Equal(2, await _pag.LavadasPagadas().CountAsync(l => l.LavadorId == _luis.Id));
        Assert.Empty((await Calcular(_luis)).Lavadas);
    }

    [Fact] // CP-HU57-03, RN-34
    public async Task CP_HU57_03_Una_lavada_no_puede_pagarse_dos_veces()
    {
        await Facturar(_luis);
        var c = await Calcular(_luis);
        Assert.True((await _pag.RegistrarAsync(_luis.Id, c.Periodo, c.Firma, "admin1", Rol.Administrador, OrigenPago.Fuera)).Resultado.Ok);
        _bd.Db.ChangeTracker.Clear();

        // Confirmar otra vez el mismo cálculo (doble clic, otra pestaña) no paga de nuevo.
        var (r, id) = await _pag.RegistrarAsync(_luis.Id, c.Periodo, c.Firma, "admin1", Rol.Administrador, OrigenPago.Fuera);
        Assert.Equal(PagoService.CalculoCambio, r.Errores["General"]);
        Assert.Null(id);
        Assert.Equal(1, await _bd.Db.PagosLavador.CountAsync());

        // Y la base lo impide aunque se saltara el servicio: índice único sobre las lavadas en pagos vigentes.
        var existente = await _bd.Db.PagoLavadorLavadas.AsNoTracking().SingleAsync();
        var otro = new PagoLavador { LavadorId = _luis.Id, LavadorNombre = "x", FechaUtc = _bd.Reloj.Ahora.UtcDateTime, Desde = Hoy, Hasta = Hoy, RegistradoPor = "x" };
        otro.Lavadas.Add(new PagoLavadorLavada { FacturaLavadaId = existente.FacturaLavadaId, FacturaId = existente.FacturaId, ValorPago = 100m });
        _bd.Db.PagosLavador.Add(otro);
        await Assert.ThrowsAsync<DbUpdateException>(() => _bd.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task Si_el_calculo_cambia_antes_de_confirmar_no_se_registra_nada()
    {
        await Facturar(_luis);
        var c = await Calcular(_luis);
        await Facturar(_luis); // llega otra lavada entre el cálculo y la confirmación
        var (r, id) = await _pag.RegistrarAsync(_luis.Id, c.Periodo, c.Firma, "admin1", Rol.Administrador, OrigenPago.Fuera);
        Assert.Equal(PagoService.CalculoCambio, r.Errores["General"]);
        Assert.Null(id);
        Assert.Equal(0, await _bd.Db.PagosLavador.CountAsync());
        Assert.Equal(0, await _bd.Db.AuditLogs.CountAsync(a => a.Accion == "Pago.Registrar"));
        Assert.Equal(PagoService.CalculoCambio, (await _pag.RegistrarAsync(_luis.Id, c.Periodo, "firma inventada", "admin1", Rol.Administrador, OrigenPago.Fuera)).Resultado.Errores["General"]);
    }

    [Fact] // CP-HU57-04, RN-32
    public async Task CP_HU57_04_El_pago_no_afecta_el_cierre_de_caja()
    {
        await Facturar(_luis);
        await Facturar(_luis, (Profundo, Carro));
        var cierres = new CierreService(_bd.Db, _bd.Reloj);
        var aperturaId = await _bd.Db.Aperturas.Select(a => a.Id).SingleAsync();
        var antes = await cierres.ResumenAsync(aperturaId);
        var facturasAntes = await _bd.Db.Facturas.AsNoTracking().OrderBy(f => f.Id).Select(f => new { f.Id, f.Estado, f.Total }).ToListAsync();

        var id = await Pagar(_luis);
        Assert.Equal(antes, await cierres.ResumenAsync(aperturaId));
        Assert.Equal(facturasAntes, await _bd.Db.Facturas.AsNoTracking().OrderBy(f => f.Id).Select(f => new { f.Id, f.Estado, f.Total }).ToListAsync());
        Assert.Equal(EstadoApertura.Abierta, (await _bd.Db.Aperturas.AsNoTracking().SingleAsync()).Estado);

        await Revertir(id);
        Assert.Equal(antes, await cierres.ResumenAsync(aperturaId));
    }

    [Fact] // CP-HU57-05, RF-132
    public async Task CP_HU57_05_El_pago_queda_en_la_bitacora()
    {
        var f = await Facturar(_luis);
        var id = await Pagar(_luis);
        var log = await _bd.Db.AuditLogs.AsNoTracking().SingleAsync(a => a.Accion == "Pago.Registrar");
        Assert.Equal(("admin1", "PagoLavador", id.ToString(), _bd.Reloj.Ahora.UtcDateTime), (log.Usuario, log.Entidad, log.EntidadId, log.FechaUtc));
        Assert.Contains("\"neto\":100", log.ValorNuevo);
        Assert.Contains(f.NumeroFormato, log.ValorNuevo);
    }

    // ---------- HU-58 Historial ----------
    [Fact] // CP-HU58-01, CP-HU58-03
    public async Task CP_HU58_01_03_El_historial_se_filtra_por_lavador_y_fechas_y_los_revertidos_van_aparte()
    {
        var dia1 = Hoy.AddDays(-5);
        _bd.Reloj.Ahora = Local(dia1, 10);
        await Facturar(_luis);
        var p1 = await Pagar(_luis, Ultimos(7));
        await Facturar(_pedro);
        var p2 = await Pagar(_pedro, Ultimos(7));
        _bd.Reloj.Ahora = Local(dia1.AddDays(3), 10);
        await Facturar(_luis);
        var p3 = await Pagar(_luis, Ultimos(7));

        Assert.Equal([p3, p2, p1], (await _pag.HistorialAsync(null, null, null)).Select(p => p.Id)); // más reciente primero
        Assert.Equal([p3, p1], (await _pag.HistorialAsync(_luis.Id, null, null)).Select(p => p.Id));
        Assert.Equal([p2, p1], (await _pag.HistorialAsync(null, dia1, dia1)).Select(p => p.Id));
        Assert.Equal([p3], (await _pag.HistorialAsync(_luis.Id, dia1.AddDays(1), null)).Select(p => p.Id));
        Assert.Equal([p1], (await _pag.HistorialAsync(_luis.Id, null, dia1)).Select(p => p.Id));
        var fila = (await _pag.HistorialAsync(_pedro.Id, null, null)).Single();
        Assert.Equal((1, 100m, "Pedro Lavador"), (fila.Lavadas, fila.MontoNeto, fila.LavadorNombre));

        await Revertir(p1);
        Assert.Equal([p3, p2], (await _pag.HistorialAsync(null, null, null)).Select(p => p.Id));
        var rev = Assert.Single(await _pag.RevertidosAsync(null, null, null));
        Assert.Equal((p1, _luis.Id, 100m), (rev.PagoId, rev.LavadorId, rev.MontoNeto));
        Assert.Empty(await _pag.RevertidosAsync(_pedro.Id, null, null));
    }

    [Fact] // CP-HU58-02
    public async Task CP_HU58_02_Cada_pago_muestra_su_detalle_de_lavadas_descuentos_y_reintegros()
    {
        var pagada = await Facturar(_luis);
        await Pagar(_luis);
        var d = await CancelarDescontando(pagada);
        var f = await Facturar(_luis, (Profundo, Carro));
        var id = await Pagar(_luis);

        var det = (await _pag.DetalleAsync(id))!;
        Assert.Equal((180m, 100m, 80m), (det.Pago.MontoBruto, det.Pago.DescuentosAplicados, det.Pago.MontoNeto));
        Assert.Equal([f.Id], det.Lavadas.Select(l => l.FacturaId));
        Assert.Equal([d.Id], det.DescuentosAplicados.Select(a => a.Id));
        Assert.Empty(det.ReintegrosAplicados);
        Assert.Null(det.Reversion);
        Assert.Null(await _pag.DetalleAsync(9999));
    }

    // ---------- HU-59 Revertir ----------
    [Fact] // CP-HU59-01, CP-HU59-04
    public async Task CP_HU59_01_04_El_pago_revertido_pasa_a_la_tabla_de_revertidos_con_fecha_y_administrador_y_queda_en_la_bitacora()
    {
        await Facturar(_luis);
        var id = await Pagar(_luis);
        var pagadoEl = _bd.Reloj.Ahora.UtcDateTime;
        _bd.Reloj.Avanzar(TimeSpan.FromHours(3));
        await Revertir(id, "admin2");

        var p = await Pago(id);
        Assert.Equal(EstadoPago.Revertido, p.Estado);
        Assert.All(p.Lavadas, l => Assert.False(l.Vigente));
        var rev = await _bd.Db.PagosRevertidos.AsNoTracking().SingleAsync();
        Assert.Equal((id, _bd.Reloj.Ahora.UtcDateTime, "admin2", pagadoEl, 100m, "admin1"),
            (rev.PagoId, rev.FechaReversionUtc, rev.RevertidoPor, rev.FechaPagoUtc, rev.MontoNeto, rev.RegistradoPor));
        var log = await _bd.Db.AuditLogs.AsNoTracking().SingleAsync(a => a.Accion == "Pago.Revertir");
        Assert.Equal(("admin2", "PagoLavador", id.ToString()), (log.Usuario, log.Entidad, log.EntidadId));
        Assert.Contains("Revertido", log.ValorNuevo);

        Assert.Equal(PagoService.YaRevertido, (await _pag.RevertirAsync(id, "admin1", Rol.Administrador)).Errores["General"]);
        Assert.Single(await _bd.Db.PagosRevertidos.ToListAsync());
        Assert.Equal("El pago no existe.", (await _pag.RevertirAsync(9999, "admin1", Rol.Administrador)).Errores["General"]);
    }

    [Fact] // CP-HU59-02
    public async Task CP_HU59_02_Vuelven_a_pendientes_solo_las_lavadas_de_facturas_no_canceladas()
    {
        var buena = await Facturar(_luis);
        var cancelada = await Facturar(_luis, (Profundo, Carro));
        var id = await Pagar(_luis);
        await CancelarDescontando(cancelada); // el descuento se anula con la reversión (HU-60); aquí se comprueba qué vuelve a pendientes
        await Revertir(id);

        var c = await Calcular(_luis);
        Assert.Equal([buena.Id], c.Lavadas.Select(l => l.FacturaId));
        var otra = await Pagar(_luis); // la lavada que volvió a pendientes se puede pagar otra vez
        Assert.Equal([buena.Id], (await Pago(otra)).Lavadas.Select(l => l.FacturaId));
        await SaldoCuadra(_luis);
    }

    [Fact] // CP-HU59-03, S-28
    public async Task CP_HU59_03_Los_descuentos_que_el_pago_resto_vuelven_a_pendientes()
    {
        var pagada = await Facturar(_luis);
        await Pagar(_luis);               // P1 paga la lavada
        var d = await CancelarDescontando(pagada);
        await Facturar(_luis, (Profundo, Carro));
        var p2 = await Pagar(_luis);      // P2 resta el descuento: 180 − 100 = 80
        await SaldoCuadra(_luis);

        await Revertir(p2);
        var desc = await Descuento(d.Id);
        Assert.Equal((EstadoAjuste.Pendiente, (int?)null), (desc.Estado, desc.PagoAplicadoId));
        var c = await Calcular(_luis);
        Assert.Equal((180m, 100m, 80m), (c.MontoBruto, c.TotalDescuentos, c.MontoNeto));
        Assert.Empty(await _bd.Db.ReintegrosPendientes.ToListAsync());
        await SaldoCuadra(_luis);
    }

    [Fact] // S-28 con un descuento sin origen registrado: conserva su razón
    public async Task Un_descuento_sin_origen_vuelve_a_pendiente_al_revertir()
    {
        await Facturar(_luis, (Profundo, Carro));
        _bd.Db.DescuentosPendientes.Add(new DescuentoPendiente { LavadorId = _luis.Id, Monto = 40m, FechaUtc = _bd.Reloj.Ahora.UtcDateTime });
        await _bd.Db.SaveChangesAsync();
        _bd.Db.ChangeTracker.Clear();
        var p = await Pagar(_luis);
        await Revertir(p);
        // (El cuadre de saldo no aplica: un descuento sin origen no corresponde a ninguna lavada pagada.)
        Assert.Equal(EstadoAjuste.Pendiente, (await _bd.Db.DescuentosPendientes.AsNoTracking().SingleAsync()).Estado);
        Assert.Equal(40m, (await Calcular(_luis)).TotalDescuentos);
    }

    // ---------- HU-60 Ajustar descuentos y reintegros al revertir ----------
    [Fact] // CP-HU60-01, CP-HU60-04, CL-25
    public async Task CP_HU60_01_Si_el_descuento_sigue_pendiente_se_anula_de_forma_logica()
    {
        var f = await Facturar(_luis);
        var p = await Pagar(_luis);
        var d = await CancelarDescontando(f);
        await SaldoCuadra(_luis);

        await Revertir(p);
        var desc = await Descuento(d.Id);
        Assert.Equal((EstadoAjuste.Anulado, (int?)p, 100m), (desc.Estado, desc.PagoRevertidoAnuloId, desc.Monto)); // sigue en la base
        Assert.Empty(await _bd.Db.ReintegrosPendientes.ToListAsync());
        Assert.Empty((await Calcular(_luis)).Descuentos);
        Assert.Empty((await Calcular(_luis)).Lavadas); // la lavada cancelada no vuelve a pendientes
        Assert.Equal([d.Id], (await _pag.DetalleAsync(p))!.AjustesAnuladosAlRevertir.Select(a => a.Id));
        await SaldoCuadra(_luis);
    }

    [Fact] // CP-HU60-02, CL-42
    public async Task CP_HU60_02_Si_el_descuento_ya_se_resto_en_otro_pago_se_crea_un_reintegro_por_el_mismo_monto()
    {
        var (p1, p2, d) = await DescuentoRestadoEnOtroPago();
        await Revertir(p1);

        Assert.Equal(EstadoAjuste.Aplicado, (await Descuento(d.Id)).Estado); // ya se restó: no se toca
        var r = await _bd.Db.ReintegrosPendientes.AsNoTracking().SingleAsync();
        Assert.Equal((EstadoAjuste.Pendiente, 100m, d.Id, p1, _luis.Id), (r.Estado, r.Monto, r.OrigenDescuentoId, r.PagoRevertidoOrigenId, r.LavadorId));
        Assert.Equal([r.Id], (await _pag.DetalleAsync(p1))!.AjustesCreadosAlRevertir.Select(a => a.Id));
        Assert.Equal(EstadoPago.Vigente, (await Pago(p2)).Estado);
        await SaldoCuadra(_luis);

        // El reintegro se suma en el próximo pago.
        await Facturar(_luis, (Sencillo, Motor)); // 60
        var c = await Calcular(_luis);
        Assert.Equal((60m, 100m, 160m), (c.MontoBruto, c.TotalReintegros, c.MontoNeto));
        var p3 = await Pagar(_luis);
        Assert.Equal((EstadoAjuste.Aplicado, (int?)p3), ((await Reintegro(r.Id)).Estado, (await Reintegro(r.Id)).PagoAplicadoId));
        await SaldoCuadra(_luis);
    }

    [Fact] // CP-HU60-03, CL-43: se revierte el pago que restó el descuento con el reintegro aún pendiente
    public async Task CP_HU60_03_En_reversiones_encadenadas_se_anula_el_ajuste_pendiente()
    {
        var (p1, p2, d) = await DescuentoRestadoEnOtroPago();
        await Revertir(p1);
        var r = await _bd.Db.ReintegrosPendientes.AsNoTracking().SingleAsync();

        await Revertir(p2);
        var desc = await Descuento(d.Id);
        Assert.Equal((EstadoAjuste.Anulado, (int?)null, (int?)p2), (desc.Estado, desc.PagoAplicadoId, desc.PagoRevertidoAnuloId)); // no vuelve a pendientes
        Assert.Equal((EstadoAjuste.Anulado, (int?)p2), ((await Reintegro(r.Id)).Estado, (await Reintegro(r.Id)).PagoRevertidoAnuloId));
        var c = await Calcular(_luis);
        Assert.Empty(c.Descuentos);
        Assert.Empty(c.Reintegros);
        Assert.Single(c.Lavadas); // la lavada no cancelada de P2 vuelve a pendientes
        await SaldoCuadra(_luis);
    }

    [Fact] // CP-HU60-03, CL-43: igual, pero el reintegro ya se había sumado en un tercer pago
    public async Task CP_HU60_03_En_reversiones_encadenadas_se_crea_un_ajuste_contrario_si_ya_se_aplico()
    {
        var (p1, p2, d) = await DescuentoRestadoEnOtroPago();
        await Revertir(p1);
        var r = await _bd.Db.ReintegrosPendientes.AsNoTracking().SingleAsync();
        await Facturar(_luis, (Sencillo, Motor));
        var p3 = await Pagar(_luis); // suma el reintegro: 60 + 100
        await SaldoCuadra(_luis);

        await Revertir(p2);
        Assert.Equal(EstadoAjuste.Anulado, (await Descuento(d.Id)).Estado);
        Assert.Equal(EstadoAjuste.Aplicado, (await Reintegro(r.Id)).Estado); // ya se sumó: se compensa
        var contrario = await _bd.Db.DescuentosPendientes.AsNoTracking().SingleAsync(x => x.OrigenReintegroId == r.Id);
        Assert.Equal((EstadoAjuste.Pendiente, 100m, (int?)p2), (contrario.Estado, contrario.Monto, contrario.PagoRevertidoOrigenId));
        await SaldoCuadra(_luis);

        // Y si después se revierte el pago que sumó el reintegro, el reintegro se anula y su descuento contrario también.
        await Revertir(p3);
        Assert.Equal(EstadoAjuste.Anulado, (await Reintegro(r.Id)).Estado);
        Assert.Equal(EstadoAjuste.Anulado, (await Descuento(contrario.Id)).Estado);
        var c = await Calcular(_luis);
        Assert.Empty(c.Descuentos);
        Assert.Empty(c.Reintegros);
        Assert.Equal(240m, c.MontoBruto); // las lavadas de P2 y P3 vuelven a pendientes: 180 + 60
        await SaldoCuadra(_luis);
    }

    [Fact] // CP-HU60-04
    public async Task CP_HU60_04_Las_anulaciones_son_logicas_y_nada_de_los_pagos_se_borra_ni_se_reescribe()
    {
        var f = await Facturar(_luis);
        var p = await Pagar(_luis);
        var d = await CancelarDescontando(f);
        await Revertir(p);

        var db = _bd.Db;
        db.DescuentosPendientes.Remove(await db.DescuentosPendientes.SingleAsync(x => x.Id == d.Id));
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        db.ChangeTracker.Clear();
        (await db.DescuentosPendientes.SingleAsync(x => x.Id == d.Id)).Estado = EstadoAjuste.Pendiente; // un anulado es definitivo
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        db.ChangeTracker.Clear();
        (await db.PagosLavador.SingleAsync()).MontoNeto = 1m;
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        db.ChangeTracker.Clear();
        (await db.PagosLavador.SingleAsync()).Estado = EstadoPago.Vigente; // un revertido no vuelve a vigente
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        db.ChangeTracker.Clear();
        db.PagosRevertidos.Remove(await db.PagosRevertidos.SingleAsync());
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        db.ChangeTracker.Clear();
        (await db.PagoLavadorLavadas.SingleAsync()).Vigente = true;
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        db.ChangeTracker.Clear();
        Assert.Equal(1, await db.DescuentosPendientes.CountAsync());
    }

    [Fact] // CP-HU70-04: la bitácora es de solo inserción también en el contexto de datos
    public async Task La_bitacora_no_se_modifica_ni_se_borra_desde_el_contexto()
    {
        await Facturar(_luis);
        var db = _bd.Db;
        (await db.AuditLogs.FirstAsync()).Accion = "Otra";
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        db.ChangeTracker.Clear();
        db.AuditLogs.Remove(await db.AuditLogs.FirstAsync());
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    /// <summary>
    /// P1 paga una lavada de Luis; su factura se cancela y HU-41 crea el descuento; P2 paga otra lavada y resta ese descuento.
    /// </summary>
    private async Task<(int P1, int P2, DescuentoPendiente D)> DescuentoRestadoEnOtroPago()
    {
        var f = await Facturar(_luis);
        var p1 = await Pagar(_luis);
        var d = await CancelarDescontando(f);
        await Facturar(_luis, (Profundo, Carro));
        var p2 = await Pagar(_luis); // 180 − 100
        Assert.Equal((EstadoAjuste.Aplicado, (int?)p2), ((await Descuento(d.Id)).Estado, (await Descuento(d.Id)).PagoAplicadoId));
        await SaldoCuadra(_luis);
        return (p1, p2, d);
    }
}
