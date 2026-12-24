using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>EP-10 Portal del lavador y consultas (HU-61 a HU-67). Los nombres siguen los casos de prueba de Jira.</summary>
public class LavadorServiceTests : IDisposable
{
    private const int Sencillo = 1, Profundo = 2, Motor = 1, Carro = 2;

    private readonly BaseDatos _bd = new();
    private readonly FacturaService _fac;
    private readonly CancelacionService _can;
    private readonly PagoService _pag;
    private readonly LavadorService _lav;
    private readonly Usuario _ana, _beto;

    public LavadorServiceTests()
    {
        _bd.Reloj.Ahora = Local(new DateOnly(2026, 3, 15), 12);
        _fac = new FacturaService(_bd.Db, _bd.Reloj);
        _can = new CancelacionService(_bd.Db, _bd.Reloj);
        _pag = new PagoService(_bd.Db, _bd.Reloj);
        _lav = new LavadorService(_bd.Db, new ConfiguracionService(_bd.Db), _bd.Reloj);
        Assert.True(new CajaService(_bd.Db, _bd.Reloj).AbrirAsync("1000", "cajero1", Rol.Cajero).GetAwaiter().GetResult().Ok);
        _ana = _bd.AgregarUsuario("lavador_hu61a", "Secreta123", Rol.Lavador, nombre: "Ana HU61");
        _beto = _bd.AgregarUsuario("lavador_hu61b", "Secreta123", Rol.Lavador, nombre: "Beto HU61");
        foreach (var (l, v, t, p) in new[] { (Sencillo, Carro, "250", "100"), (Profundo, Motor, "300", "120"), (Profundo, Carro, "500", "180") })
        {
            Assert.True(_bd.Catalogo.RegistrarAsync(CampoDinero.Tarifa, l, v, t, "admin1", Rol.Administrador).GetAwaiter().GetResult().Ok);
            Assert.True(_bd.Catalogo.RegistrarAsync(CampoDinero.ValorPago, l, v, p, "admin1", Rol.Administrador).GetAwaiter().GetResult().Ok);
        }
    }

    public void Dispose() => _bd.Dispose();

    // ---------- Soporte ----------
    private static DateTimeOffset Local(DateOnly dia, int hora, int minuto = 0, int segundo = 0) =>
        new(DateTime.SpecifyKind(dia.ToDateTime(new TimeOnly(hora, minuto, segundo)), DateTimeKind.Local).ToUniversalTime());

    private DateOnly Hoy => Periodo.Hoy(_bd.Reloj);
    private Periodo Ultimos(int dias) => new(Hoy.AddDays(-(dias - 1)), Hoy);

    private async Task<Factura> Facturar(Usuario lavador, int lavado = Sencillo, int vehiculo = Carro, string? placa = "A123456", DateTimeOffset? cuando = null)
    {
        var antes = _bd.Reloj.Ahora;
        if (cuando is { } c) _bd.Reloj.Ahora = c;
        try
        {
            var b = new BorradorFactura(null, false, MetodoPago.Efectivo, null, [new LavadaFila { LavadoId = lavado, VehiculoId = vehiculo, LavadorId = lavador.Id, Placa = placa }], []);
            var (r, id) = await _fac.GenerarAsync(b, "cajero1", "Cajero", Rol.Cajero);
            Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
            _bd.Db.ChangeTracker.Clear();
            return (await _fac.ObtenerAsync(id!.Value))!;
        }
        finally { _bd.Reloj.Ahora = antes; }
    }

    private async Task<int> Pagar(Usuario lavador, Periodo? periodo = null)
    {
        var (rc, c) = await _pag.CalcularAsync(lavador.Id, periodo ?? Ultimos(30), Rol.Administrador);
        Assert.True(rc.Ok);
        var (r, id) = await _pag.RegistrarAsync(lavador.Id, c!.Periodo, c.Firma, "admin1", Rol.Administrador, OrigenPago.Fuera);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        _bd.Db.ChangeTracker.Clear();
        return id!.Value;
    }

    private async Task Cancelar(Factura f, string motivo = "Error del cajero")
    {
        Assert.True((await _can.CancelarDirectamenteAsync(f.Id, motivo, "admin1", Rol.Administrador)).Ok);
        _bd.Db.ChangeTracker.Clear();
    }

    private async Task<PortalLavador> Portal(Usuario lavador, Periodo? periodo = null)
    {
        var (r, p) = await _lav.PortalAsync(lavador.Id, Rol.Lavador, periodo ?? Ultimos(30));
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return p!;
    }

    private async Task VerMontos(bool ver)
    {
        Assert.True((await _lav.CambiarVisibilidadMontosAsync(ver, "admin1", Rol.Administrador)).Ok);
        _bd.Db.ChangeTracker.Clear();
    }

    // ---------- HU-61 ----------
    [Fact] // CP-HU61-01
    public async Task CP_HU61_01_El_lavador_ve_solo_sus_lavadas_con_fecha_vehiculo_lavado_y_placa()
    {
        var f1 = await Facturar(_ana, Sencillo, Carro, "A123456");
        var f2 = await Facturar(_ana, Profundo, Motor, placa: null);
        await Facturar(_beto, Profundo, Carro);

        var p = await Portal(_ana);
        Assert.Equal([f2.Id, f1.Id], p.Lavadas.Select(l => l.FacturaId)); // más reciente primero
        var l1 = p.Lavadas.Single(l => l.FacturaId == f1.Id);
        Assert.Equal((f1.FechaUtc, "Carro", "Sencillo", "A123456"), (l1.FechaUtc, l1.Vehiculo, l1.Lavado, l1.Placa));
        Assert.Null(p.Lavadas.Single(l => l.FacturaId == f2.Id).Placa);
    }

    [Fact] // CP-HU61-02, CL-30
    public async Task CP_HU61_02_El_portal_solo_sirve_para_el_lavador_de_la_sesion()
    {
        await Facturar(_beto);
        // El servicio recibe el usuario de la sesión: con el de Ana no aparece nada de Beto.
        Assert.Empty((await Portal(_ana)).Lavadas);
        // Otro rol no puede usar la consulta del portal.
        foreach (var rol in new[] { Rol.Cajero, Rol.Administrador })
            Assert.Equal(LavadorService.SoloLavador, (await _lav.PortalAsync(_beto.Id, rol, Ultimos(30))).Resultado.Errores["General"]);
    }

    [Fact] // CP-HU61-03
    public async Task CP_HU61_03_No_se_muestran_las_lavadas_de_facturas_canceladas()
    {
        var buena = await Facturar(_ana);
        var cancelada = await Facturar(_ana, Profundo, Carro);
        await Cancelar(cancelada);
        Assert.Equal([buena.Id], (await Portal(_ana)).Lavadas.Select(l => l.FacturaId));
    }

    // ---------- HU-62 ----------
    [Fact] // CP-HU62-01, CP-HU62-02
    public async Task CP_HU62_01_02_Cada_filtro_cuenta_hoy_e_incluye_el_primer_dia_pero_no_el_anterior()
    {
        foreach (var atajo in Periodo.AtajosHistorial)
        {
            var periodo = atajo.Aplicar(Hoy);
            Assert.Equal(Hoy, periodo.Hasta);
            var primerDia = await Facturar(_ana, cuando: Local(periodo.Desde, 0, 0, 30));
            var diaAnterior = await Facturar(_ana, cuando: Local(periodo.Desde.AddDays(-1), 23, 59, 30));
            var ids = (await Portal(_ana, periodo)).Lavadas.Select(l => l.FacturaId).ToList();
            Assert.Contains(primerDia.Id, ids);
            Assert.DoesNotContain(diaAnterior.Id, ids);
        }
        Assert.Equal(new DateOnly(2026, 3, 9), Periodo.Dias7.Aplicar(Hoy).Desde);
        Assert.Equal(new DateOnly(2025, 12, 15), Periodo.Meses3.Aplicar(Hoy).Desde);
        Assert.Equal(new DateOnly(2025, 9, 15), Periodo.Meses6.Aplicar(Hoy).Desde);
    }

    [Fact] // CP-HU62-03 (@ambigua): el 31 de febrero no existe; se toma el último día de febrero
    public void CP_HU62_03_Tres_meses_desde_un_31_empieza_el_ultimo_dia_del_mes()
    {
        Assert.Equal(new DateOnly(2026, 2, 28), Periodo.Meses3.Aplicar(new DateOnly(2026, 5, 31)).Desde);
        Assert.Equal(new DateOnly(2028, 2, 29), Periodo.Meses3.Aplicar(new DateOnly(2028, 5, 31)).Desde); // año bisiesto
        Assert.Equal(new DateOnly(2025, 11, 30), Periodo.Meses6.Aplicar(new DateOnly(2026, 5, 31)).Desde);
    }

    [Fact] // CP-HU62-04
    public void CP_HU62_04_El_filtro_usa_el_mismo_componente_de_rango_que_el_pago_a_lavadores()
    {
        Assert.Equal(Periodo.AtajosPago, Periodo.AtajosHistorial.Take(Periodo.AtajosPago.Length));
        Assert.Equal(["7d", "15d", "30d", "3m", "6m"], Periodo.AtajosHistorial.Select(a => a.Clave));
    }

    [Fact]
    public async Task Un_rango_invertido_se_rechaza()
    {
        var (r, p) = await _lav.PortalAsync(_ana.Id, Rol.Lavador, new Periodo(Hoy, Hoy.AddDays(-1)));
        Assert.Equal(Periodo.RangoInvalido, r.Errores["Periodo"]);
        Assert.Null(p);
    }

    // ---------- HU-63 ----------
    [Fact] // CP-HU63-01, CP-HU63-02
    public async Task CP_HU63_Se_cuentan_las_no_pagadas_y_no_canceladas_siempre_visibles()
    {
        await Facturar(_ana);
        await Pagar(_ana);                                       // pagada: no cuenta
        await Facturar(_ana);                                    // pendiente
        await Facturar(_ana, Profundo, Carro, cuando: Local(Hoy.AddDays(-200), 10)); // pendiente fuera del periodo: cuenta igual
        var cancelada = await Facturar(_ana);
        await Cancelar(cancelada);                               // cancelada: no cuenta
        await Facturar(_beto);                                   // de otro lavador

        await VerMontos(false);
        var sinMontos = await Portal(_ana, Ultimos(7));
        Assert.Equal(2, sinMontos.LavadasPendientes);
        await VerMontos(true);
        Assert.Equal(2, (await Portal(_ana, Ultimos(7))).LavadasPendientes);
    }

    // ---------- HU-64 ----------
    [Fact] // CP-HU64-01
    public async Task CP_HU64_01_Los_montos_solo_se_muestran_si_el_administrador_los_habilito()
    {
        await Facturar(_ana);
        var p = await Portal(_ana); // por omisión, desactivado
        Assert.False(p.VerMontos);
        Assert.Null(p.BrutoPendiente);
        Assert.Null(p.DescuentosPendientes);
        Assert.Null(p.ReintegrosPendientes);
        Assert.All(p.Lavadas, l => Assert.Null(l.ValorPago));
    }

    [Fact] // CP-HU64-02
    public async Task CP_HU64_02_Se_muestra_el_bruto_pendiente_y_aparte_descuentos_y_reintegros()
    {
        var pagada = await Facturar(_ana);                        // 100, se paga y luego se cancela con descuento (HU-41)
        await Pagar(_ana);
        Assert.True((await _can.CancelarDirectamenteAsync(pagada.Id, "Cliente reclamó", "admin1", Rol.Administrador, descontarPagadas: true)).Ok);
        _bd.Db.ChangeTracker.Clear();
        await Facturar(_ana, Profundo, Carro);                    // 180 pendiente
        await Facturar(_ana, Profundo, Motor);                    // 120 pendiente
        var d = await _bd.Db.DescuentosPendientes.AsNoTracking().SingleAsync();
        _bd.Db.ReintegrosPendientes.Add(new ReintegroPendiente { LavadorId = _ana.Id, Monto = 25m, FechaUtc = _bd.Reloj.Ahora.UtcDateTime, OrigenDescuentoId = d.Id, PagoRevertidoOrigenId = (await _bd.Db.PagosLavador.SingleAsync()).Id });
        await _bd.Db.SaveChangesAsync();
        _bd.Db.ChangeTracker.Clear();

        await VerMontos(true);
        var p = await Portal(_ana);
        Assert.True(p.VerMontos);
        Assert.Equal((2, 300m, 100m, 25m), (p.LavadasPendientes, p.BrutoPendiente, p.DescuentosPendientes, p.ReintegrosPendientes));
        Assert.All(p.Lavadas, l => Assert.NotNull(l.ValorPago));
    }

    // ---------- HU-65 ----------
    [Fact] // CP-HU65-01
    public async Task CP_HU65_01_Se_listan_los_pagos_vigentes_no_los_revertidos()
    {
        await Facturar(_ana);
        var p1 = await Pagar(_ana);
        _bd.Reloj.Avanzar(TimeSpan.FromHours(1));
        await Facturar(_ana, Profundo, Carro);
        var p2 = await Pagar(_ana);
        await Facturar(_beto);
        await Pagar(_beto);
        Assert.True((await _pag.RevertirAsync(p1, "admin1", Rol.Administrador)).Ok);
        _bd.Db.ChangeTracker.Clear();

        var pagos = (await Portal(_ana)).Pagos;
        var unico = Assert.Single(pagos);
        Assert.Equal((p2, 1), (unico.Id, unico.Lavadas));
        Assert.Equal(Ultimos(30).Texto, unico.PeriodoTexto);
    }

    [Fact] // CP-HU65-02
    public async Task CP_HU65_02_Los_montos_de_los_pagos_solo_se_muestran_si_la_configuracion_lo_permite()
    {
        await Facturar(_ana, Profundo, Carro);
        await Pagar(_ana);
        var oculto = Assert.Single((await Portal(_ana)).Pagos);
        Assert.Equal(((decimal?)null, (decimal?)null), (oculto.MontoBruto, oculto.MontoNeto));
        await VerMontos(true);
        var visible = Assert.Single((await Portal(_ana)).Pagos);
        Assert.Equal((180m, 0m, 0m, 180m), (visible.MontoBruto!.Value, visible.Descuentos!.Value, visible.Reintegros!.Value, visible.MontoNeto!.Value));
    }

    // ---------- HU-66 ----------
    [Fact] // CP-HU66-01, CP-HU66-02
    public async Task CP_HU66_01_02_Es_global_para_todos_y_aplica_de_inmediato()
    {
        await Facturar(_ana);
        await Facturar(_beto);
        await VerMontos(true);
        Assert.True((await Portal(_ana)).VerMontos);
        Assert.True((await Portal(_beto)).VerMontos);
        Assert.True(await _lav.LavadoresVenMontosAsync());

        await VerMontos(false); // la siguiente carga del portal ya no trae montos
        Assert.Null((await Portal(_ana)).BrutoPendiente);
        Assert.Null((await Portal(_beto)).BrutoPendiente);
        Assert.Equal(1, await _bd.Db.Configuraciones.CountAsync(c => c.Clave == ConfiguracionService.LavadoresVenMontos)); // una sola clave, global
    }

    [Fact] // CP-HU66-03
    public async Task CP_HU66_03_El_cambio_queda_en_la_bitacora()
    {
        await VerMontos(true);
        await VerMontos(true); // sin cambio: no se registra de nuevo
        await VerMontos(false);
        var logs = await _bd.Db.AuditLogs.AsNoTracking().Where(a => a.Accion == "Configuracion.Cambiar").OrderBy(a => a.Id).ToListAsync();
        Assert.Equal(2, logs.Count);
        Assert.All(logs, l => Assert.Equal(("admin1", "Configuracion", ConfiguracionService.LavadoresVenMontos), (l.Usuario, l.Entidad, l.EntidadId)));
        Assert.Contains("false", logs[0].ValorAnterior);
        Assert.Contains("true", logs[0].ValorNuevo);
        Assert.Contains("false", logs[1].ValorNuevo);
    }

    [Theory] // CP-HU66-04
    [InlineData(Rol.Cajero)]
    [InlineData(Rol.Lavador)]
    public async Task CP_HU66_04_Solo_el_administrador_cambia_la_visibilidad(Rol rol)
    {
        Assert.Equal(LavadorService.SoloAdministrador, (await _lav.CambiarVisibilidadMontosAsync(true, "x", rol)).Errores["General"]);
        Assert.False(await _lav.LavadoresVenMontosAsync());
        Assert.Equal(0, await _bd.Db.AuditLogs.CountAsync(a => a.Accion == "Configuracion.Cambiar"));
    }

    // ---------- HU-67 ----------
    [Fact] // CP-HU67-01, CP-HU67-02
    public async Task CP_HU67_01_02_El_administrador_ve_pagadas_pendientes_y_canceladas_con_motivo_y_factura()
    {
        var pagada = await Facturar(_ana);
        await Pagar(_ana);
        var pendiente = await Facturar(_ana, Profundo, Carro);
        var cancelada = await Facturar(_ana, Profundo, Motor);
        await Cancelar(cancelada, "Cliente se fue sin lavar");
        await Facturar(_beto);

        var (r, filas) = await _lav.LavadasDeLavadorAsync(_ana.Id, Ultimos(30), Rol.Administrador);
        Assert.True(r.Ok);
        Assert.Equal(3, filas.Count);
        Assert.Equal(EstadoLavada.Pagada, filas.Single(f => f.FacturaId == pagada.Id).Estado);
        Assert.Equal(EstadoLavada.Pendiente, filas.Single(f => f.FacturaId == pendiente.Id).Estado);
        var c = filas.Single(f => f.FacturaId == cancelada.Id);
        Assert.Equal((EstadoLavada.Cancelada, "Cliente se fue sin lavar", cancelada.Numero), (c.Estado, c.MotivoCancelacion, c.FacturaNumero));
        Assert.All(filas.Where(f => f.Estado != EstadoLavada.Cancelada), f => Assert.Null(f.MotivoCancelacion));
        Assert.All(filas, f => Assert.NotNull(f.ValorPago)); // el administrador siempre ve montos
    }

    [Fact] // HU-95: el resumen de todos, con las mismas lavadas que cuenta el dashboard
    public async Task HU95_El_resumen_cuenta_las_lavadas_de_cada_lavador_sin_sumar_las_canceladas()
    {
        await Facturar(_ana);
        await Pagar(_ana);
        await Facturar(_ana, Profundo, Carro);
        await Cancelar(await Facturar(_ana, Profundo, Motor), "Cliente se fue sin lavar");
        await Facturar(_ana, cuando: Local(Hoy.AddDays(-40), 10)); // fuera del periodo
        await Facturar(_beto);

        var (r, filas) = await _lav.ResumenPorLavadorAsync(Ultimos(30), Rol.Administrador);
        Assert.True(r.Ok);
        Assert.Equal([_ana.Id, _beto.Id], filas.Select(f => f.LavadorId));
        Assert.Equal((2, 1, 1, 1), (filas[0].Lavadas, filas[0].Pagadas, filas[0].Pendientes, filas[0].Canceladas));
        var detalle = (await _lav.LavadasDeLavadorAsync(_ana.Id, Ultimos(30), Rol.Administrador)).Lavadas;
        Assert.Equal(detalle.Where(l => l.Estado != EstadoLavada.Cancelada).Sum(l => l.ValorPago), filas[0].ValorPago);
        Assert.Equal(LavadorService.SoloAdministrador, (await _lav.ResumenPorLavadorAsync(Ultimos(30), Rol.Cajero)).Resultado.Errores["General"]);
    }

    [Fact] // CP-HU67-03
    public async Task CP_HU67_03_Se_puede_filtrar_por_periodo()
    {
        var vieja = await Facturar(_ana, cuando: Local(Hoy.AddDays(-40), 10));
        var reciente = await Facturar(_ana);
        Assert.Equal([reciente.Id], (await _lav.LavadasDeLavadorAsync(_ana.Id, Ultimos(30), Rol.Administrador)).Lavadas.Select(l => l.FacturaId));
        Assert.Equal([reciente.Id, vieja.Id], (await _lav.LavadasDeLavadorAsync(_ana.Id, Periodo.Meses3.Aplicar(Hoy), Rol.Administrador)).Lavadas.Select(l => l.FacturaId));
        Assert.Equal(Periodo.RangoInvalido, (await _lav.LavadasDeLavadorAsync(_ana.Id, new Periodo(Hoy, Hoy.AddDays(-1)), Rol.Administrador)).Resultado.Errores["Periodo"]);
    }

    [Theory] // CP-HU67-04
    [InlineData(Rol.Cajero)]
    [InlineData(Rol.Lavador)]
    public async Task CP_HU67_04_Solo_el_administrador_consulta_las_lavadas_de_cualquier_lavador(Rol rol)
    {
        await Facturar(_beto);
        var (r, filas) = await _lav.LavadasDeLavadorAsync(_beto.Id, Ultimos(30), rol);
        Assert.Equal(LavadorService.SoloAdministrador, r.Errores["General"]);
        Assert.Empty(filas);
        var cajero = _bd.AgregarUsuario("cajeroX", "Secreta123", Rol.Cajero);
        Assert.Equal(LavadorService.LavadorNoExiste, (await _lav.LavadasDeLavadorAsync(cajero.Id, Ultimos(30), Rol.Administrador)).Resultado.Errores["LavadorId"]);
    }
}
