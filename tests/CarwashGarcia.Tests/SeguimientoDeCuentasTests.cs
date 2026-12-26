using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CarwashGarcia.Tests;

/// <summary>EP-14, etapa 3 (HU-112 a HU-114): antigüedad de las deudas, estado de cuenta e incobrables.</summary>
public partial class CreditoTests
{
    private void Dias(int n) => _bd.Reloj.Avanzar(TimeSpan.FromDays(n));

    private async Task<Resultado> Perder(int factura, string? motivo = "Se mudó", Rol rol = Rol.Administrador, decimal? visto = null)
    {
        var r = await _cob.MarcarIncobrableAsync(factura, motivo, "admin1", "Ana Admin", rol, visto);
        _bd.Db.ChangeTracker.Clear();
        return r;
    }

    private async Task<Resultado> Volver(int factura, Rol rol = Rol.Administrador)
    {
        var r = await _cob.VolverACobrarAsync(factura, "admin1", rol);
        _bd.Db.ChangeTracker.Clear();
        return r;
    }

    // ---------- Antigüedad (HU-112) ----------
    [Theory] // vence a los 30 días: el mismo día todavía está al día (RN-74)
    [InlineData(29, "al-dia", 0)]
    [InlineData(30, "al-dia", 0)]
    [InlineData(31, "1-30", 1)]
    [InlineData(60, "1-30", 30)]
    [InlineData(61, "31-60", 31)]
    [InlineData(90, "31-60", 60)]
    [InlineData(91, "61-90", 61)]
    [InlineData(120, "61-90", 90)]
    [InlineData(121, "mas-90", 91)]
    [InlineData(500, "mas-90", 470)]
    public async Task Cada_deuda_cae_en_el_tramo_de_sus_dias_de_atraso(int dias, string tramo, int atraso)
    {
        await ACredito("300");
        Dias(dias);
        Assert.Equal(tramo, Assert.Single(await _cob.AntiguedadAsync(), t => t.Monto > 0).Tramo.Clave);
        Assert.Equal(atraso, Assert.Single(await _cob.DeudoresAsync()).Atraso);
        Assert.Equal((700m, 700m), Assert.Single(await _cob.DeudoresAsync(Tramo.De(tramo))) is { } d ? (d.EnTramo, d.Debe) : default);
        Assert.Empty(await _cob.DeudoresAsync(Tramo.Todos.First(t => t.Clave != tramo)));
    }

    [Fact]
    public async Task Los_tramos_suman_el_total_y_el_filtro_dice_cuanto_de_cada_cliente_esta_en_el_tramo()
    {
        var ana = _bd.ClienteRegistrado("Ana Díaz", "809-555-0199");
        await ACredito();
        await ACredito("400", ana);
        Dias(45); // 15 días de atraso
        await ACredito("100");
        var tramos = await _cob.AntiguedadAsync();
        Assert.Equal(["al-dia", "1-30", "31-60", "61-90", "mas-90"], tramos.Select(t => t.Tramo.Clave));
        Assert.Equal((900m, 1, 1), (tramos[0].Monto, tramos[0].Facturas, tramos[0].Clientes));
        Assert.Equal((1600m, 2, 2), (tramos[1].Monto, tramos[1].Facturas, tramos[1].Clientes));
        var total = await _cob.TotalAsync();
        Assert.Equal((total.Total, total.Vencido), (tramos.Sum(t => t.Monto), tramos.Skip(1).Sum(t => t.Monto)));
        var vencidos = await _cob.DeudoresAsync(Tramo.De("1-30"));
        Assert.Equal(1600m, vencidos.Sum(d => d.EnTramo));
        Assert.Equal((1000m, 1900m), vencidos.Single(d => d.ClienteId == _juan) is var j ? (j.EnTramo, j.Debe) : default);
        Assert.Null(Tramo.De("otro"));
    }

    // ---------- Estado de cuenta (HU-113) ----------
    [Fact]
    public async Task El_estado_de_cuenta_lleva_el_saldo_linea_por_linea_y_termina_en_lo_que_debe()
    {
        await ACredito("300");
        Dias(5);
        await CobrarOk("200");
        Dias(1);
        await ACredito();
        var e = (await _cob.EstadoDeCuentaAsync(_juan, null, null))!;
        Assert.Equal([(1000m, 1000m), (-300m, 700m), (-200m, 500m), (1000m, 1500m)], e.Movimientos.Select(m => (m.Monto, m.Saldo)));
        Assert.StartsWith("Factura", e.Movimientos[0].Concepto);
        Assert.StartsWith("Abono", e.Movimientos[1].Concepto);
        Assert.StartsWith("Pago", e.Movimientos[2].Concepto);
        Assert.Equal((0m, 1500m, 1500m), (e.SaldoAnterior, e.SaldoFinal, e.Cuenta.Debe));
        Assert.Null(await _cob.EstadoDeCuentaAsync(9999, null, null));
    }

    [Fact]
    public async Task Con_fechas_lo_anterior_se_resume_en_un_saldo()
    {
        var dia1 = Hoy;
        await ACredito("300");
        Dias(5);
        await CobrarOk("200");
        Dias(5);
        await CobrarOk("100");
        var desde = (await _cob.EstadoDeCuentaAsync(_juan, dia1.AddDays(1), null))!;
        Assert.Equal((700m, 2, 400m), (desde.SaldoAnterior, desde.Movimientos.Count, desde.SaldoFinal));
        var entre = (await _cob.EstadoDeCuentaAsync(_juan, dia1.AddDays(5), dia1.AddDays(5)))!; // los dos días entran
        Assert.Equal((700m, 1, 500m, 400m), (entre.SaldoAnterior, entre.Movimientos.Count, entre.SaldoFinal, entre.Cuenta.Debe));
        var vacio = (await _cob.EstadoDeCuentaAsync(_juan, dia1.AddDays(6), dia1.AddDays(8)))!;
        Assert.Equal((500m, 0, 500m), (vacio.SaldoAnterior, vacio.Movimientos.Count, vacio.SaldoFinal));
        Assert.Equal(Hoy, (await _cob.EstadoDeCuentaAsync(_juan, null, Hoy.AddDays(90)))!.Hasta); // no hay futuro que mostrar
    }

    [Fact] // RN-75
    public async Task Lo_revertido_y_lo_cancelado_no_sale_en_el_estado_de_cuenta()
    {
        var id = await ACredito();
        var cobro = await CobrarOk("400");
        Ok(await Revertir(cobro));
        var otra = await ACredito();
        Ok(await _can.CancelarDirectamenteAsync(otra, "Error", "admin1", Rol.Administrador));
        _bd.Db.ChangeTracker.Clear();
        var e = (await _cob.EstadoDeCuentaAsync(_juan, null, null))!;
        Assert.Contains((await _cob.DeFacturaAsync(id))!.NumeroFormato, Assert.Single(e.Movimientos).Concepto);
        Assert.Equal((1000m, 1000m), (e.SaldoFinal, e.Cuenta.Debe));
    }

    // ---------- Incobrables (HU-114) ----------
    [Fact]
    public async Task Dar_por_incobrable_saca_la_deuda_y_no_toca_ventas_margen_ni_caja()
    {
        var id = await ACredito("300");
        var (antes, caja) = (await Tablero(), await Resumen());
        Ok(await Perder(id, visto: 700m));
        var d = (await _cob.DeFacturaAsync(id))!;
        Assert.Equal((0m, 700m, 300m, false, true, false), (d.Saldo, d.Incobrable, d.Cobrado, d.Pagada, d.EsIncobrable, d.Cobrable));
        Assert.Equal("A crédito · incobrable", d.Texto);
        Assert.Empty(await _cob.DeudoresAsync());
        Assert.Equal((0m, 0m, 700m), await _cob.DeClienteAsync(_juan) is var t ? (t.Total, t.Vencido, t.Incobrable) : default);

        var luego = await Tablero();
        Assert.Equal((antes.Ventas.Totales.Total, antes.Graficos!.Margen.Periodo.Monto, antes.Cobrado), (luego.Ventas.Totales.Total, luego.Graficos!.Margen.Periodo.Monto, luego.Cobrado));
        Assert.Equal((0m, 700m, 0m), (antes.Perdido, luego.Perdido, luego.PorCobrar.Total));
        Assert.Equal(caja, await Resumen());

        var e = (await _cob.EstadoDeCuentaAsync(_juan, null, null))!;
        Assert.Equal((-700m, 0m), e.Movimientos[^1] is var m ? (m.Monto, m.Saldo) : default);
        var fila = Assert.Single(await _cob.IncobrablesAsync());
        Assert.Equal((id, 700m, "Se mudó", "Ana Admin", "Juan Pérez"), (fila.FacturaId, fila.Datos.Monto, fila.Datos.Motivo, fila.Datos.UsuarioNombre, fila.Cliente));
        Assert.Contains(await _bd.Db.AuditLogs.ToListAsync(), a => a.Accion == "Deuda.Incobrable" && a.Usuario == "admin1");
    }

    [Fact]
    public async Task La_perdida_es_del_dia_en_que_se_marca()
    {
        var id = await ACredito();
        Dias(40);
        Ok(await Perder(id));
        Assert.Equal(1000m, (await Tablero()).Perdido);
        Dias(1);
        Assert.Equal((0m, 1000m), ((await Tablero()).Perdido, (await Tablero("7d")).Perdido));
    }

    [Fact]
    public async Task Solo_el_administrador_y_con_motivo()
    {
        var id = await ACredito();
        foreach (var rol in new[] { Rol.Cajero, Rol.Lavador })
        {
            Assert.Equal(CobroService.SoloAdministradorIncobrable, (await Perder(id, rol: rol)).Errores["General"]);
            Assert.Equal(CobroService.SoloAdministradorIncobrable, (await Volver(id, rol)).Errores["General"]);
        }
        foreach (var motivo in new[] { null, "  ", new string('x', 301) }) Assert.True((await Perder(id, motivo)).Errores.ContainsKey("Motivo"));
        Assert.Equal(1000m, await Saldo(id));
    }

    [Fact]
    public async Task No_se_da_por_incobrable_lo_que_no_se_debe()
    {
        var (_, contado) = await Facturar(null);
        Assert.Equal(CobroService.NadaQuePerder, (await Perder(contado!.Value)).Errores["General"]);
        var id = await ACredito();
        Assert.Equal(CobroService.DeudaCambio, (await Perder(id, visto: 900m)).Errores["General"]); // CL-87
        await CobrarOk("1000");
        Assert.Equal(CobroService.NadaQuePerder, (await Perder(id)).Errores["General"]);

        var otra = await ACredito();
        Ok(await Perder(otra));
        Assert.Equal(CobroService.YaIncobrable, (await Perder(otra)).Errores["General"]);
        var solicitada = await ACredito();
        Ok(await _can.SolicitarAsync(solicitada, "cajero1", Rol.Cajero));
        _bd.Db.ChangeTracker.Clear();
        Assert.Equal(CobroService.ConCancelacionSolicitada, (await Perder(solicitada)).Errores["General"]);
    }

    [Fact] // CL-88
    public async Task Si_el_cliente_viene_a_pagar_se_vuelve_a_poner_por_cobrar()
    {
        var id = await ACredito("300");
        Ok(await Perder(id));
        Assert.Equal(CobroService.NadaQueCobrar, (await Cobrar("700")).R.Errores["General"]);
        Ok(await Volver(id));
        Assert.Equal(CobroService.NoEsIncobrable, (await Volver(id)).Errores["General"]);
        Assert.Equal((700m, 0m), (await Saldo(id), (await Tablero()).Perdido));
        Assert.Equal(2, (await _cob.EstadoDeCuentaAsync(_juan, null, null))!.Movimientos.Count);
        await CobrarOk("200");
        Ok(await Perder(id, "Otra vez")); // la segunda pérdida es por lo que queda
        Assert.Equal(500m, Assert.Single(await _cob.IncobrablesAsync()).Datos.Monto);
        Assert.Equal(2, await _bd.Db.DeudasIncobrables.CountAsync()); // la primera queda como historial
    }

    [Fact] // CL-86
    public async Task No_se_revierte_un_cobro_de_una_deuda_incobrable()
    {
        var id = await ACredito();
        var cobro = await CobrarOk("400");
        Ok(await Perder(id));
        var numero = (await _bd.Db.Facturas.AsNoTracking().SingleAsync(f => f.Id == id)).Numero;
        Assert.Equal(CobroService.ConIncobrable(numero), (await Revertir(cobro)).Errores["General"]);
        Ok(await Volver(id));
        Ok(await Revertir(cobro));
        Assert.Equal(1000m, await Saldo(id));
    }

    [Fact] // CL-89
    public async Task Si_se_cancela_la_factura_deja_de_ser_una_perdida()
    {
        var id = await ACredito();
        Ok(await Perder(id));
        Ok(await _can.CancelarDirectamenteAsync(id, "Error", "admin1", Rol.Administrador));
        _bd.Db.ChangeTracker.Clear();
        Assert.Equal((0m, 0m), ((await Tablero()).Perdido, (await _cob.TotalAsync()).Incobrable));
        Assert.Empty(await _cob.IncobrablesAsync());
    }

    [Fact]
    public async Task La_base_no_deja_editar_ni_borrar_una_deuda_incobrable()
    {
        Ok(await Perder(await ACredito()));
        (await _bd.Db.DeudasIncobrables.SingleAsync()).Monto = 1m;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _bd.Db.SaveChangesAsync());
        _bd.Db.ChangeTracker.Clear();
        _bd.Db.Remove(await _bd.Db.DeudasIncobrables.SingleAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => _bd.Db.SaveChangesAsync());
    }
}
