using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CarwashGarcia.Tests;

/// <summary>
/// HU-102 y HU-103: de dónde sale el dinero de un pago a un lavador, cómo se descuenta de la caja y de su cierre, qué pasa al
/// revertirlo y lo que muestra el dashboard.
/// </summary>
public class PagoDesdeCajaTests : IDisposable
{
    private const int Sencillo = 1, Carro = 2;
    private readonly BaseDatos _bd = new();
    private readonly PagoService _pag;
    private readonly CierreService _cie;
    private readonly CajaService _caj;
    private readonly Usuario _luis;

    public PagoDesdeCajaTests()
    {
        _pag = new PagoService(_bd.Db, _bd.Reloj);
        _cie = new CierreService(_bd.Db, _bd.Reloj);
        _caj = new CajaService(_bd.Db, _bd.Reloj);
        _luis = _bd.AgregarUsuario("luis", "Secreta123", Rol.Lavador, nombre: "Luis Lavador");
        Ok(_bd.Catalogo.RegistrarAsync(CampoDinero.Tarifa, Sencillo, Carro, "250", "admin1", Rol.Administrador).GetAwaiter().GetResult());
        Ok(_bd.Catalogo.RegistrarAsync(CampoDinero.ValorPago, Sencillo, Carro, "100", "admin1", Rol.Administrador).GetAwaiter().GetResult());
        Abrir("1000").GetAwaiter().GetResult();
    }

    public void Dispose() => _bd.Dispose();

    // ---------- Soporte ----------
    private static void Ok(Resultado r) => Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));

    private async Task<int> Abrir(string fondo)
    {
        Ok(await _caj.AbrirAsync(fondo, "cajero1", Rol.Cajero));
        _bd.Db.ChangeTracker.Clear();
        return (await _caj.VigenteAsync())!.Id;
    }

    private async Task Facturar(MetodoPago metodo = MetodoPago.Efectivo)
    {
        var b = new BorradorFactura(null, false, metodo, null, [new LavadaFila { LavadoId = Sencillo, VehiculoId = Carro, LavadorId = _luis.Id }], []);
        Ok((await new FacturaService(_bd.Db, _bd.Reloj).GenerarAsync(b, "cajero1", "Cajero", Rol.Cajero)).Item1);
        _bd.Db.ChangeTracker.Clear();
    }

    private async Task<(Resultado R, int? Id)> Pagar(OrigenPago? origen)
    {
        var hoy = Periodo.Hoy(_bd.Reloj);
        var (_, c) = await _pag.CalcularAsync(_luis.Id, new Periodo(hoy.AddDays(-6), hoy), Rol.Administrador);
        var r = await _pag.RegistrarAsync(_luis.Id, c!.Periodo, c.Firma, "admin1", Rol.Administrador, origen);
        _bd.Db.ChangeTracker.Clear();
        return r;
    }

    private async Task<int> PagarOk(OrigenPago origen)
    {
        var (r, id) = await Pagar(origen);
        Ok(r);
        return id!.Value;
    }

    private async Task<Resultado> Revertir(int id, bool? volvio)
    {
        var r = await _pag.RevertirAsync(id, "admin2", Rol.Administrador, volvio);
        _bd.Db.ChangeTracker.Clear();
        return r;
    }

    private async Task<decimal> Esperado(int apertura) => (await _cie.ResumenAsync(apertura))!.EfectivoEsperado;
    private Task<List<MovimientoCaja>> Movimientos() => _bd.Db.MovimientosCaja.AsNoTracking().OrderBy(m => m.Id).ToListAsync();
    private async Task<int> Vigente() => (await _caj.VigenteAsync())!.Id;

    // ---------- Al pagar (RF-207, RF-208) ----------
    [Fact]
    public async Task Pagar_con_la_caja_resta_el_neto_del_efectivo_esperado_y_guarda_la_salida()
    {
        await Facturar();
        var a = await Vigente();
        var antes = (await _cie.ResumenAsync(a))!;
        var id = await PagarOk(OrigenPago.Caja);

        var despues = (await _cie.ResumenAsync(a))!;
        Assert.Equal((1250m, 1150m), (antes.EfectivoEsperado, despues.EfectivoEsperado));
        Assert.Equal((antes.TotalGeneral, antes.Efectivo, 100m), (despues.TotalGeneral, despues.Efectivo, despues.PagadoLavadores)); // las ventas no cambian
        var m = Assert.Single(await Movimientos());
        Assert.Equal((a, TipoMovimientoCaja.Salida, ConceptoMovimientoCaja.PagoLavador, 100m, (int?)id, "Luis Lavador", "admin1"),
            (m.AperturaId, m.Tipo, m.Concepto, m.Monto, m.PagoId, m.Detalle, m.Usuario));
        Assert.Contains("\"origen\":\"Caja\"", (await _bd.Db.AuditLogs.AsNoTracking().SingleAsync(x => x.Accion == "Pago.Registrar")).ValorNuevo);
        var panel = (await _cie.PanelAsync(a, false))!; // el cajero lo ve sin esperar al cierre
        Assert.Equal((100m, 1150m, 1), (panel.PagadoLavadores, panel.EfectivoEsperado, panel.Movimientos.Count));
    }

    [Fact]
    public async Task Pagar_con_dinero_de_fuera_no_toca_la_caja()
    {
        await Facturar();
        await PagarOk(OrigenPago.Fuera);
        Assert.Equal(1250m, await Esperado(await Vigente()));
        Assert.Empty(await Movimientos());
        Assert.Equal("Fuera de la caja", Assert.Single(await _pag.HistorialAsync(null, null, null)).OrigenTexto);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(99)]
    public async Task Sin_elegir_un_origen_valido_no_se_registra(int? origen)
    {
        await Facturar();
        var (r, id) = await Pagar((OrigenPago?)origen);
        Assert.Equal(PagoService.FaltaOrigen, r.Errores["Origen"]);
        Assert.Null(id);
        Assert.Empty(await _bd.Db.PagosLavador.ToListAsync());
    }

    [Fact]
    public async Task Sin_caja_abierta_solo_se_paga_con_dinero_de_fuera()
    {
        await Facturar();
        Ok(await _cie.EnviarAsync(await Vigente(), "1250", null, "cajero1", Rol.Cajero));
        Assert.Null(await _pag.CajaAsync());
        Assert.Equal(PagoService.SinCajaParaPagar, (await Pagar(OrigenPago.Caja)).R.Errores["Origen"]);
        Assert.Empty(await Movimientos());
        await PagarOk(OrigenPago.Fuera);
    }

    [Theory]
    [InlineData("99.99", false)]
    [InlineData("100", true)] // justo lo que hay
    public async Task La_caja_solo_paga_si_su_efectivo_esperado_alcanza(string fondo, bool alcanza)
    {
        Ok(await _cie.EnviarAsync(await Vigente(), "1000", null, "cajero1", Rol.Cajero));
        var a = await Abrir(fondo);
        await Facturar(MetodoPago.Transferencia); // lo cobrado sin efectivo no está en la caja
        var (r, _) = await Pagar(OrigenPago.Caja);
        Assert.Equal(alcanza, r.Ok);
        if (!alcanza) Assert.Equal(PagoService.CajaInsuficiente(99.99m, 100m), r.Errores["Origen"]);
        Assert.Equal(alcanza ? 0m : 99.99m, await Esperado(a));
    }

    [Fact]
    public async Task Un_pago_con_neto_cero_no_pide_origen_ni_mueve_la_caja()
    {
        await Facturar();
        _bd.Db.DescuentosPendientes.Add(new DescuentoPendiente { LavadorId = _luis.Id, Monto = 100m, FechaUtc = _bd.Reloj.Ahora.UtcDateTime });
        await _bd.Db.SaveChangesAsync();
        var (r, _) = await Pagar(null);
        Ok(r);
        Assert.Empty(await Movimientos());
        Assert.Equal("Sin dinero", Assert.Single(await _pag.HistorialAsync(null, null, null)).OrigenTexto);
    }

    [Fact]
    public void Los_pagos_anteriores_dicen_sin_registrar() => Assert.Equal("Sin registrar", PagoService.TextoOrigen(null, 100m));

    [Fact]
    public async Task Los_movimientos_de_caja_no_se_editan_ni_se_borran()
    {
        await Facturar();
        await PagarOk(OrigenPago.Caja);
        var m = await _bd.Db.MovimientosCaja.SingleAsync();
        m.Monto = 1m;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _bd.Db.SaveChangesAsync());
        _bd.Db.ChangeTracker.Clear();
        _bd.Db.MovimientosCaja.Remove(await _bd.Db.MovimientosCaja.SingleAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => _bd.Db.SaveChangesAsync());
    }

    // ---------- Cierre (RF-209) ----------
    [Fact]
    public async Task El_cierre_cuadra_con_lo_pagado_y_queda_fijo_al_corregirlo()
    {
        await Facturar();
        await PagarOk(OrigenPago.Caja);
        var a = await Vigente();
        Ok(await _cie.EnviarAsync(a, "1150", null, "cajero1", Rol.Cajero)); // sin diferencia: no pide comentario
        _bd.Db.ChangeTracker.Clear();
        var c = await _bd.Db.Cierres.AsNoTracking().SingleAsync();
        Assert.Equal((250m, 250m, 100m, 1150m, 0m), (c.TotalGeneral, c.TotalEfectivo, c.PagadoLavadores, c.EfectivoEsperado, c.Diferencia));

        Ok(await _cie.CorregirAsync(c.Id, "900", "1050", null, "cajero1", Rol.Cajero));
        _bd.Db.ChangeTracker.Clear();
        c = await _bd.Db.Cierres.AsNoTracking().SingleAsync();
        Assert.Equal((100m, 1050m, 0m), (c.PagadoLavadores, c.EfectivoEsperado, c.Diferencia));
    }

    [Fact]
    public async Task Un_cierre_rechazado_y_rehecho_conserva_lo_pagado()
    {
        await Facturar();
        await PagarOk(OrigenPago.Caja);
        var a = await Vigente();
        Ok(await _cie.EnviarAsync(a, "1000", "Falta", "cajero1", Rol.Cajero));
        Ok(await _cie.RechazarAsync((await _bd.Db.Cierres.AsNoTracking().SingleAsync()).Id, null, "admin1", Rol.Administrador));
        _bd.Db.ChangeTracker.Clear();
        Ok(await _cie.EnviarAsync(a, "1150", null, "cajero1", Rol.Cajero));
        var c = await _bd.Db.Cierres.AsNoTracking().OrderBy(x => x.Id).LastAsync();
        Assert.Equal((100m, 0m), (c.PagadoLavadores, c.Diferencia));
    }

    // ---------- Revertir (RF-211) ----------
    [Fact]
    public async Task Al_revertir_un_pago_de_la_caja_hay_que_decir_si_el_dinero_volvio()
    {
        await Facturar();
        var id = await PagarOk(OrigenPago.Caja);
        Assert.Equal(PagoService.FaltaDestino, (await Revertir(id, null)).Errores["Volvio"]);
        Assert.Equal(EstadoPago.Vigente, (await _bd.Db.PagosLavador.AsNoTracking().SingleAsync()).Estado);
    }

    [Theory]
    [InlineData(true, 1250)]
    [InlineData(false, 1150)]
    public async Task Con_el_turno_abierto_el_dinero_vuelve_solo_si_se_indica(bool volvio, int esperado)
    {
        await Facturar();
        var id = await PagarOk(OrigenPago.Caja);
        Ok(await Revertir(id, volvio));
        Assert.Equal(esperado, await Esperado(await Vigente()));
        Assert.Equal(volvio ? 2 : 1, (await Movimientos()).Count);
        var d = (await _pag.DetalleAsync(id))!;
        Assert.Equal(volvio, d.Reversion!.VolvioALaCaja);
        Assert.Equal(volvio, d.TurnoEntrada is not null);
        Assert.NotNull(d.TurnoSalida);
        // La lavada vuelve a pendientes y se puede pagar de nuevo con la caja.
        await PagarOk(OrigenPago.Caja);
    }

    [Fact]
    public async Task Con_el_turno_cerrado_el_dinero_entra_a_la_caja_abierta_y_el_cierre_no_cambia()
    {
        await Facturar();
        var id = await PagarOk(OrigenPago.Caja);
        var primero = await Vigente();
        Ok(await _cie.EnviarAsync(primero, "1150", null, "cajero1", Rol.Cajero));
        Assert.Equal(PagoService.SinCajaParaDevolver, (await Revertir(id, true)).Errores["Volvio"]); // sin caja abierta no hay adónde devolver

        var segundo = await Abrir("500");
        Ok(await Revertir(id, true));
        Assert.Equal((1150m, 600m), (await Esperado(primero), await Esperado(segundo)));
        var c = await _bd.Db.Cierres.AsNoTracking().SingleAsync();
        Assert.Equal((100m, 1150m, 0m), (c.PagadoLavadores, c.EfectivoEsperado, c.Diferencia));
    }

    [Fact]
    public async Task Revertir_un_pago_de_fuera_no_pregunta_ni_mueve_la_caja()
    {
        await Facturar();
        var id = await PagarOk(OrigenPago.Fuera);
        Ok(await Revertir(id, true)); // aunque alguien lo envíe, no hay dinero que devolver a la caja
        Assert.Empty(await Movimientos());
        Assert.Null((await _bd.Db.PagosRevertidos.AsNoTracking().SingleAsync()).VolvioALaCaja);
        Assert.Equal(1250m, await Esperado(await Vigente()));
    }

    // ---------- Dashboard (HU-103) ----------
    [Fact]
    public async Task El_dashboard_suma_lo_pagado_en_el_periodo_sin_los_revertidos()
    {
        async Task<DatosDashboard> Panel(string p) => (await new DashboardService(_bd.Db, _bd.Reloj).CalcularAsync(p, Rol.Administrador)).Datos!;
        await Facturar();
        await PagarOk(OrigenPago.Fuera);
        _bd.Reloj.Ahora = _bd.Reloj.Ahora.AddDays(2);
        await Facturar();
        await PagarOk(OrigenPago.Caja);
        await Facturar();
        var revertido = await PagarOk(OrigenPago.Caja);
        Ok(await Revertir(revertido, false));

        Assert.Equal(new PagadoLavadores(100m, 100m), (await Panel("hoy")).Pagado);
        var semana = await Panel("7d");
        Assert.Equal(new PagadoLavadores(200m, 100m), semana.Pagado);
        Assert.Equal((100m, 1550m), (semana.PorPagar.Bruto, semana.Caja!.EfectivoEsperado)); // 1000 + 750 − 200: el revertido no volvió
    }
}
