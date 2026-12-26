using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CarwashGarcia.Tests;

/// <summary>EP-14, etapa 2 (HU-107 a HU-111): facturar a crédito, cobrar, revertir, y que la caja, el cierre y el dashboard cuadren.</summary>
public partial class CreditoTests : IDisposable
{
    private const int Sencillo = 1, Carro = 2;
    private readonly BaseDatos _bd = new();
    private readonly FacturaService _fac;
    private readonly CobroService _cob;
    private readonly CierreService _cie;
    private readonly CajaService _caj;
    private readonly CancelacionService _can;
    private readonly Usuario _luis;
    private readonly int _juan, _refresco;

    public CreditoTests()
    {
        _fac = new FacturaService(_bd.Db, _bd.Reloj);
        _cob = new CobroService(_bd.Db, _bd.Reloj);
        _cie = new CierreService(_bd.Db, _bd.Reloj);
        _caj = new CajaService(_bd.Db, _bd.Reloj);
        _can = new CancelacionService(_bd.Db, _bd.Reloj);
        _luis = _bd.AgregarUsuario("luis", "Secreta123", Rol.Lavador, nombre: "Luis Lavador");
        _juan = _bd.ClienteRegistrado("Juan Pérez");
        Ok(_bd.Catalogo.RegistrarAsync(CampoDinero.Tarifa, Sencillo, Carro, "1000", "admin1", Rol.Administrador).GetAwaiter().GetResult());
        Ok(_bd.Catalogo.RegistrarAsync(CampoDinero.ValorPago, Sencillo, Carro, "100", "admin1", Rol.Administrador).GetAwaiter().GetResult());
        var p = new Producto { Nombre = "Refresco", Precio = 50m, Existencias = 20, Activo = true };
        _bd.Db.Productos.Add(p);
        _bd.Db.SaveChanges();
        _refresco = p.Id;
        Abrir().GetAwaiter().GetResult();
    }

    public void Dispose() => _bd.Dispose();

    // ---------- Soporte ----------
    private static void Ok(Resultado r) => Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
    private DateOnly Hoy => Periodo.Hoy(_bd.Reloj);

    private async Task<int> Abrir(string fondo = "500")
    {
        Ok(await _caj.AbrirAsync(fondo, "cajero1", Rol.Cajero));
        _bd.Db.ChangeTracker.Clear();
        return (await _caj.VigenteAsync())!.Id;
    }

    private async Task<int> Vigente() => (await _caj.VigenteAsync())!.Id;
    private async Task<ResumenCierre> Resumen(int? apertura = null) => (await _cie.ResumenAsync(apertura ?? await Vigente()))!;

    /// <summary>Cierra el turno abierto con el conteo que cuadra y lo aprueba.</summary>
    private async Task<int> Cerrar()
    {
        var a = await Vigente();
        Ok(await _cie.EnviarAsync(a, (await Resumen(a)).EfectivoEsperado.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), null, "cajero1", Rol.Cajero));
        _bd.Db.ChangeTracker.Clear();
        return a;
    }

    private async Task<(Resultado R, int? Id)> Facturar(CreditoPedido? credito, int? cliente = null, MetodoPago metodo = MetodoPago.Efectivo, Rol rol = Rol.Cajero, string? referencia = null, int? origen = null)
    {
        var b = new BorradorFactura(origen is null ? cliente ?? (credito is null ? null : _juan) : null, false, metodo, referencia,
            origen is null ? [new LavadaFila { LavadoId = Sencillo, VehiculoId = Carro, LavadorId = _luis.Id }] : [],
            origen is null ? [] : [new ProductoFila { ProductoId = _refresco, Cantidad = 2 }], FacturaOrigenId: origen, Credito: credito);
        var r = await _fac.GenerarAsync(b, rol == Rol.Lavador ? "luis" : "cajero1", rol == Rol.Lavador ? "Luis Lavador" : "Carla Cajera", rol);
        _bd.Db.ChangeTracker.Clear();
        return r;
    }

    private async Task<int> ACredito(string? abono = null, int? cliente = null, MetodoPago metodo = MetodoPago.Efectivo)
    {
        var (r, id) = await Facturar(new CreditoPedido(null, abono), cliente, metodo);
        Ok(r);
        return id!.Value;
    }

    private async Task<(Resultado R, int? Id)> Cobrar(string monto, MetodoPago metodo = MetodoPago.Efectivo, params int[] facturas)
    {
        var r = await _cob.RegistrarAsync(_juan, monto, metodo, null, facturas, "cajero1", "Carla Cajera", Rol.Cajero);
        _bd.Db.ChangeTracker.Clear();
        return r;
    }

    private async Task<int> CobrarOk(string monto, MetodoPago metodo = MetodoPago.Efectivo, params int[] facturas)
    {
        var (r, id) = await Cobrar(monto, metodo, facturas);
        Ok(r);
        return id!.Value;
    }

    private async Task<Resultado> Revertir(int id, bool? sale = null, Rol rol = Rol.Administrador, string? motivo = "Se cobró dos veces")
    {
        var r = await _cob.RevertirAsync(id, motivo, "admin1", rol, sale);
        _bd.Db.ChangeTracker.Clear();
        return r;
    }

    private async Task<decimal> Saldo(int factura) => (await _cob.DeFacturaAsync(factura))!.Saldo;
    private async Task<DatosDashboard> Tablero(string periodo = "hoy") => (await new DashboardService(_bd.Db, _bd.Reloj).CalcularAsync(periodo, Rol.Administrador)).Datos!;

    // ---------- Facturar a crédito (HU-107) ----------
    [Fact]
    public async Task A_credito_crea_la_deuda_por_el_total_y_no_entra_dinero_a_la_caja()
    {
        var id = await ACredito();
        var d = (await _cob.DeFacturaAsync(id))!;
        Assert.Equal((1000m, 0m, 1000m, Hoy.AddDays(30), "Juan Pérez", false), (d.Monto, d.Cobrado, d.Saldo, d.Vencimiento, d.Cliente, d.Pagada));
        Assert.Empty(await _bd.Db.Cobros.ToListAsync());
        var r = await Resumen();
        Assert.Equal((0m, 1000m, 1000m, 500m), (r.Efectivo, r.Credito, r.TotalGeneral, r.EfectivoEsperado));
        Assert.Contains("A cr", (await _bd.Db.AuditLogs.AsNoTracking().SingleAsync(a => a.Accion == "Factura.Generar")).ValorNuevo);
        Assert.Empty(await _bd.Db.AvisosCredito.ToListAsync()); // el aviso es solo cuando lo da un lavador
    }

    [Theory] // El ejemplo del plan: RD$1,000 con abono de RD$300
    [InlineData(MetodoPago.Efectivo, 800)]
    [InlineData(MetodoPago.Tarjeta, 500)]
    public async Task El_abono_inicial_es_un_cobro_y_solo_el_efectivo_entra_en_el_cuadre(MetodoPago metodo, decimal esperado)
    {
        var id = await ACredito("300", metodo: metodo);
        Assert.Equal(700m, await Saldo(id));
        var c = await _bd.Db.Cobros.AsNoTracking().SingleAsync();
        Assert.Equal((300m, metodo, true, "Juan Pérez"), (c.Monto, c.Metodo, c.AbonoInicial, c.Cliente));
        var r = await Resumen();
        Assert.Equal((1000m, 0m, 0m, 300m, esperado), (r.TotalGeneral, r.Efectivo, r.Tarjeta, r.Cobros.Total, r.EfectivoEsperado));
        Assert.Equal(metodo == MetodoPago.Efectivo ? 1 : 0, await _bd.Db.MovimientosCaja.CountAsync());
    }

    [Fact] // RN-67
    public async Task A_credito_exige_un_cliente_registrado_y_al_contado_no()
    {
        var b = new BorradorFactura(null, false, MetodoPago.Efectivo, null, [new LavadaFila { LavadoId = Sencillo, VehiculoId = Carro, LavadorId = _luis.Id }], [], Credito: new CreditoPedido());
        var (r, _) = await _fac.GenerarAsync(b, "cajero1", "Carla", Rol.Cajero);
        Assert.Equal(CobroService.ClienteObligatorio, r.Errores["ClienteId"]);
        Assert.Empty(await _bd.Db.Facturas.ToListAsync());
        Ok((await _fac.GenerarAsync(b with { Credito = null }, "cajero1", "Carla", Rol.Cajero)).Item1);
        Assert.Empty(await _bd.Db.CuentasPorCobrar.ToListAsync());
    }

    [Theory]
    [InlineData("1000", CobroService.AbonoCubreTodo)] // CL-81
    [InlineData("1500", CobroService.AbonoCubreTodo)]
    [InlineData("-5", CobroService.AbonoInvalido)]
    [InlineData("abc", CobroService.AbonoInvalido)]
    public async Task Un_abono_que_no_vale_no_genera_nada(string abono, string mensaje)
    {
        var (r, _) = await Facturar(new CreditoPedido(null, abono));
        Assert.Equal(mensaje, r.Errores["Abono"]);
        Assert.Empty(await _bd.Db.Facturas.ToListAsync());
        Assert.Empty(await _bd.Db.CuentasPorCobrar.ToListAsync());
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(365, true)]
    [InlineData(366, false)]
    public async Task El_vencimiento_va_de_hoy_a_un_anio(int dias, bool vale)
    {
        var (r, id) = await Facturar(new CreditoPedido(Hoy.AddDays(dias)));
        Assert.Equal(vale, r.Ok);
        if (vale) Assert.Equal(Hoy.AddDays(dias), (await _cob.DeFacturaAsync(id!.Value))!.Vencimiento);
        else Assert.Contains("Vence", r.Errores.Keys);
    }

    [Fact] // RF-229
    public async Task El_credito_de_un_lavador_avisa_al_administrador()
    {
        // Sin abono no hay método que justificar; con abono en tarjeta, la referencia sigue siendo obligatoria (RF-175).
        Ok((await Facturar(new CreditoPedido(), metodo: MetodoPago.Tarjeta, rol: Rol.Lavador)).R);
        Assert.Equal(FacturaService.ReferenciaObligatoria, (await Facturar(new CreditoPedido(null, "100"), metodo: MetodoPago.Tarjeta, rol: Rol.Lavador)).R.Errores["Referencia"]);
        Ok((await Facturar(new CreditoPedido(null, "100"), metodo: MetodoPago.Tarjeta, rol: Rol.Lavador, referencia: "A-1")).R);

        Assert.Equal(2, await _cob.ContarAvisosAsync());
        var avisos = await _cob.AvisosAsync(Rol.Administrador);
        Assert.Equal([900m, 1000m], avisos.Select(a => a.Monto));
        Assert.Equal(("Luis Lavador", "Juan Pérez"), (avisos[0].UsuarioNombre, avisos[0].Cliente));
        Assert.Equal("A-1", (await _bd.Db.Cobros.AsNoTracking().SingleAsync()).Referencia);
        Assert.Empty(await _cob.AvisosAsync(Rol.Cajero));
        Assert.False((await _cob.MarcarAvisosVistosAsync(avisos[0].Id, "cajero1", Rol.Cajero)).Ok);
        Ok(await _cob.MarcarAvisosVistosAsync(avisos[1].Id, "admin1", Rol.Administrador)); // solo hasta el más antiguo
        Assert.Equal(1, await _cob.ContarAvisosAsync());
    }

    [Fact] // HU-106 + HU-107
    public async Task Los_productos_agregados_tambien_pueden_ir_a_credito_al_mismo_cliente()
    {
        var lavada = (await Facturar(null, _juan)).Id!.Value;
        var (r, productos) = await Facturar(new CreditoPedido(), origen: lavada);
        Ok(r);
        Assert.Equal((100m, "Juan Pérez"), ((await _cob.DeFacturaAsync(productos!.Value))!.Saldo, (await _cob.DeFacturaAsync(productos.Value))!.Cliente));
        Assert.Null(await _cob.DeFacturaAsync(lavada));

        var general = (await Facturar(null)).Id!.Value;
        Assert.Equal(FacturaService.CreditoSinCliente, (await Facturar(new CreditoPedido(), origen: general)).R.Errores["General"]);
        Ok(await _cob.PasarACreditoAsync(general, _juan, null, "cajero1", Rol.Cajero)); // ahora sí hay a quién cobrarle
        Ok((await Facturar(new CreditoPedido(), origen: general)).R);
    }

    // ---------- Pasar a crédito (HU-110) ----------
    [Fact]
    public async Task Pasar_a_credito_saca_el_dinero_del_turno_sin_tocar_la_factura()
    {
        var id = (await Facturar(null)).Id!.Value;
        var antes = System.Text.Json.JsonSerializer.Serialize(await _bd.Db.Facturas.AsNoTracking().SingleAsync());
        Assert.Equal(1500m, (await Resumen()).EfectivoEsperado);

        Assert.Equal(CobroService.ClienteObligatorio, (await _cob.PasarACreditoAsync(id, null, null, "cajero1", Rol.Cajero)).Errores["ClienteId"]);
        Assert.False((await _cob.PasarACreditoAsync(id, _juan, null, "luis", Rol.Lavador)).Ok);
        Ok(await _cob.PasarACreditoAsync(id, _juan, null, "cajero1", Rol.Cajero));
        _bd.Db.ChangeTracker.Clear();

        var r = await Resumen();
        Assert.Equal((500m, 0m, 1000m, 1000m), (r.EfectivoEsperado, r.Efectivo, r.Credito, r.TotalGeneral)); // la venta no cambia
        Assert.Equal(antes, System.Text.Json.JsonSerializer.Serialize(await _bd.Db.Facturas.AsNoTracking().SingleAsync()));
        Assert.True((await _cob.DeFacturaAsync(id))!.PasadaDespues);
        Assert.Equal(1, await _bd.Db.AuditLogs.CountAsync(a => a.Accion == "Factura.PasarACredito"));
        Assert.Equal(CobroService.YaEsACredito, (await _cob.PasarACreditoAsync(id, _juan, null, "cajero1", Rol.Cajero)).Errores["General"]);
    }

    [Fact] // RN-72
    public async Task Con_el_turno_cerrado_ya_no_se_pasa_a_credito()
    {
        var id = (await Facturar(null)).Id!.Value;
        await Cerrar();
        await Abrir();
        Assert.Equal(CobroService.TurnoCerrado, (await _cob.PasarACreditoAsync(id, _juan, null, "admin1", Rol.Administrador)).Errores["General"]);
    }

    // ---------- Cobrar (HU-108) ----------
    [Fact]
    public async Task Un_pago_general_va_primero_a_la_factura_mas_antigua()
    {
        var (a, b) = (await ACredito("300"), await ACredito());
        var cobro = await CobrarOk("900");
        Assert.Equal((0m, 800m), (await Saldo(a), await Saldo(b)));
        Assert.True((await _cob.DeFacturaAsync(a))!.Pagada);
        var cuenta = (await _cob.CuentaDeAsync(_juan))!;
        Assert.Equal([700m, 200m], cuenta.Cobros.Single(c => c.Cobro.Id == cobro).Aplicado.Select(x => x.Monto));
        Assert.Equal((800m, 1, 1), (cuenta.Debe, cuenta.Pendientes.Count, cuenta.Pagadas.Count));
        Assert.Equal(500m + 300m + 900m, (await Resumen()).EfectivoEsperado);
    }

    [Fact]
    public async Task Se_puede_elegir_que_factura_pagar_y_nunca_mas_de_lo_que_debe()
    {
        var (a, b) = (await ACredito(), await ACredito());
        await CobrarOk("400", MetodoPago.Transferencia, b);
        Assert.Equal((1000m, 600m), (await Saldo(a), await Saldo(b)));
        Assert.Contains("RD$600.00", (await Cobrar("600.01", facturas: b)).R.Errores["Monto"]);
        Assert.Contains("RD$1,600.00", (await Cobrar("1600.01")).R.Errores["Monto"]);
        foreach (var malo in new[] { "", "0", "-1", "10.555", "x" }) Assert.Equal(CobroService.MontoInvalido, (await Cobrar(malo)).R.Errores["Monto"]);
        Assert.Equal(1, await _bd.Db.Cobros.CountAsync());
        await CobrarOk("1600");
        Assert.Equal(CobroService.NadaQueCobrar, (await Cobrar("1")).R.Errores["General"]);
        Assert.Empty(await _cob.DeudoresAsync());
    }

    [Fact]
    public async Task No_se_cobra_sin_permiso_sin_caja_ni_sobre_una_deuda_que_cambio()
    {
        var id = await ACredito();
        Assert.Equal(CobroService.SinPermiso, (await _cob.RegistrarAsync(_juan, "10", MetodoPago.Efectivo, null, [], "luis", "Luis", Rol.Lavador)).Resultado.Errores["General"]);
        Assert.Equal(CobroService.DeudaCambio, (await _cob.RegistrarAsync(_juan, "10", MetodoPago.Efectivo, null, [], "cajero1", "C", Rol.Cajero, debeVisto: 999m)).Resultado.Errores["General"]);
        var maria = _bd.ClienteRegistrado("María", "809-555-0199");
        var deMaria = await ACredito(cliente: maria);
        Assert.Equal(CobroService.DeudaCambio, (await Cobrar("10", facturas: [id, deMaria])).R.Errores["General"]); // una factura de otro cliente
        await Cerrar();
        Assert.Equal(CobroService.SinCaja, (await Cobrar("10")).R.Errores["General"]);
        Assert.Empty(await _bd.Db.Cobros.ToListAsync());
    }

    [Fact] // La venta es del lunes y el dinero del viernes
    public async Task Cobrar_en_otro_turno_suma_a_esa_caja_y_no_a_sus_ventas()
    {
        var id = await ACredito("300");
        var primero = await Cerrar();
        var hoy = await Tablero();
        Assert.Equal((1000m, 300m, 700m), (hoy.Ventas.VentasNetas, hoy.Cobrado, hoy.PorCobrar.Total));

        _bd.Reloj.Avanzar(TimeSpan.FromDays(4));
        await Abrir("100");
        await CobrarOk("700");
        var r = await Resumen();
        Assert.Equal((0m, 0, 700m, 800m), (r.TotalGeneral, r.Facturas, r.Cobros.Efectivo, r.EfectivoEsperado));
        var viernes = await Tablero();
        Assert.Equal((0m, 700m, 0m, 800m), (viernes.Ventas.VentasNetas, viernes.Cobrado, viernes.PorCobrar.Total, viernes.Caja!.EfectivoEsperado));
        Assert.True((await _cob.DeFacturaAsync(id))!.Pagada);

        // El primer cierre quedó como se envió.
        var c = await _bd.Db.Cierres.AsNoTracking().SingleAsync(x => x.AperturaId == primero);
        Assert.Equal((1000m, 1000m, 0m, 300m, 800m, 0m), (c.TotalGeneral, c.TotalCredito, c.TotalEfectivo, c.CobrosEfectivo, c.EfectivoEsperado, c.Diferencia));
        var panel = (await _cie.PanelAsync(primero, false))!;
        Assert.Equal((1000m, 300m, 1, 0), (panel.Credito, panel.Cobros.Efectivo, panel.MovimientosCobros.Count, panel.MovimientosLavadores.Count));
    }

    [Fact]
    public async Task Corregir_el_fondo_de_un_cierre_conserva_lo_cobrado()
    {
        await ACredito("300");
        var a = await Cerrar();
        var c = await _bd.Db.Cierres.AsNoTracking().SingleAsync(x => x.AperturaId == a);
        Ok(await _cie.CorregirAsync(c.Id, "600", "900", null, "cajero1", Rol.Cajero));
        _bd.Db.ChangeTracker.Clear();
        c = await _bd.Db.Cierres.AsNoTracking().SingleAsync(x => x.Id == c.Id);
        Assert.Equal((900m, 0m), (c.EfectivoEsperado, c.Diferencia)); // 600 + 300 cobrados
    }

    [Fact]
    public async Task Por_persona_separa_lo_vendido_a_credito_de_lo_cobrado()
    {
        await ACredito("300");
        Ok((await Facturar(null, rol: Rol.Lavador)).R);
        var p = (await _cie.PanelAsync(await Vigente(), false))!.PorPersona;
        Assert.Equal(["Carla Cajera", "Luis Lavador"], p.Select(x => x.Nombre));
        Assert.Equal((1000m, 0m, 300m), (p[0].Totales.Credito, p[0].Totales.Efectivo, p[0].Cobros.Efectivo));
        Assert.Equal((0m, 1000m, 0m), (p[1].Totales.Credito, p[1].Totales.Efectivo, p[1].Cobros.Total));
    }

    // ---------- Revertir (HU-109) ----------
    [Fact]
    public async Task Revertir_en_el_mismo_turno_devuelve_la_deuda_y_saca_el_efectivo()
    {
        var id = await ACredito();
        var cobro = await CobrarOk("1000");
        Assert.Equal(CobroService.SoloAdministrador, (await Revertir(cobro, rol: Rol.Cajero)).Errores["General"]);
        Assert.Equal(CobroService.MotivoObligatorio, (await Revertir(cobro, motivo: " ")).Errores["Motivo"]);
        Ok(await Revertir(cobro));
        Assert.Equal(1000m, await Saldo(id));
        var r = await Resumen();
        Assert.Equal((0m, 500m), (r.Cobros.Efectivo, r.EfectivoEsperado));
        Assert.Equal(CobroService.YaRevertido, (await Revertir(cobro)).Errores["General"]);
        Assert.Equal(0m, (await Tablero()).Cobrado);
        await CobrarOk("1000"); // se puede volver a cobrar
    }

    [Theory] // CL-83
    [InlineData(true, -300, 200)]
    [InlineData(false, 0, 500)]
    public async Task Revertir_un_cobro_de_un_turno_cerrado_pregunta_de_donde_sale(bool sale, decimal cobros, decimal esperado)
    {
        await ACredito("300");
        var primero = await Cerrar();
        var cobro = (await _bd.Db.Cobros.AsNoTracking().SingleAsync()).Id;
        Assert.Equal(CobroService.SinCajaParaDevolver, (await Revertir(cobro, true)).Errores["SaleDeLaCaja"]);
        await Abrir("500");
        Assert.Equal(CobroService.FaltaDestino, (await Revertir(cobro)).Errores["SaleDeLaCaja"]);
        Ok(await Revertir(cobro, sale));
        var r = await Resumen();
        Assert.Equal((cobros, esperado), (r.Cobros.Efectivo, r.EfectivoEsperado));
        var cerrado = (await _cie.PanelAsync(primero, false))!; // el turno cerrado no cambia, tampoco por persona
        Assert.Equal((300m, 300m), (cerrado.Cobros.Efectivo, cerrado.PorPersona.Single().Cobros.Efectivo));
    }

    [Fact]
    public async Task Revertir_no_deja_la_caja_en_negativo()
    {
        await ACredito("300");
        await Cerrar();
        await Abrir("299.99");
        var cobro = (await _bd.Db.Cobros.AsNoTracking().SingleAsync()).Id;
        Assert.Contains("no alcanza", (await Revertir(cobro, true)).Errores["SaleDeLaCaja"]);
    }

    [Theory] // con tarjeta no hay efectivo que mover: se revierte sin preguntar
    [InlineData(false, 0)]
    [InlineData(true, 300)]
    public async Task Revertir_un_cobro_con_tarjeta_no_pregunta_por_la_caja(bool turnoCerrado, decimal cuentaEnSuTurno)
    {
        var id = await ACredito("300", metodo: MetodoPago.Tarjeta);
        var a = turnoCerrado ? await Cerrar() : await Vigente();
        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(1));
        Ok(await Revertir((await _bd.Db.Cobros.AsNoTracking().SingleAsync()).Id));
        Assert.Equal(1000m, await Saldo(id));
        var panel = (await _cie.PanelAsync(a, false))!;
        Assert.Equal(cuentaEnSuTurno, panel.Cobros.Tarjeta);
        Assert.Equal(cuentaEnSuTurno, panel.PorPersona.Single().Cobros.Tarjeta);
        Assert.Empty(await _bd.Db.MovimientosCaja.ToListAsync());
    }

    // ---------- Cancelar (RN-71) ----------
    [Fact]
    public async Task Con_cobros_vigentes_no_se_cancela_hasta_revertirlos()
    {
        var id = await ACredito("300");
        var mensaje = CancelacionService.ConCobros((await _cob.DeFacturaAsync(id))!, false);
        Assert.Equal(mensaje, (await _can.SolicitarAsync(id, "cajero1", Rol.Cajero)).Errores["General"]);
        Assert.Equal(mensaje, (await _can.CancelarDirectamenteAsync(id, "Error", "admin1", Rol.Administrador)).Errores["General"]);
        _bd.Db.ChangeTracker.Clear();
        Ok(await Revertir((await _bd.Db.Cobros.AsNoTracking().SingleAsync()).Id));
        Ok(await _can.CancelarDirectamenteAsync(id, "Error", "admin1", Rol.Administrador));
        _bd.Db.ChangeTracker.Clear();

        Assert.Equal((0m, false, false), (await Saldo(id), (await _cob.DeFacturaAsync(id))!.Pagada, (await _cob.DeFacturaAsync(id))!.Cobrable));
        Assert.Equal(0m, (await _cob.TotalAsync()).Total);
        Assert.Equal((0m, 0m, 500m), ((await Resumen()).Credito, (await Resumen()).TotalGeneral, (await Resumen()).EfectivoEsperado));
        Assert.Equal(CobroService.NadaQueCobrar, (await Cobrar("10")).R.Errores["General"]);
    }

    [Fact] // CL-84
    public async Task Con_la_cancelacion_solicitada_se_debe_pero_no_se_cobra_ni_se_aprueba_con_cobros()
    {
        var id = await ACredito();
        Ok(await _can.SolicitarAsync(id, "cajero1", Rol.Cajero));
        _bd.Db.ChangeTracker.Clear();
        Assert.Equal(1000m, (await _cob.TotalAsync()).Total);
        Assert.Equal(CobroService.NadaQueCobrar, (await Cobrar("10")).R.Errores["General"]);
        Assert.Equal(CobroService.FacturaNoVigente, (await _cob.PasarACreditoAsync(id, _juan, null, "cajero1", Rol.Cajero)).Errores["General"]);
    }

    [Fact] // las unidas, todas o ninguna
    public async Task Un_cobro_en_la_factura_unida_tambien_impide_cancelar_juntas()
    {
        var lavada = (await Facturar(null, _juan)).Id!.Value;
        var productos = (await Facturar(new CreditoPedido(null, "20"), origen: lavada)).Id!.Value;
        var r = await _can.CancelarDirectamenteAsync(lavada, "Error", "admin1", Rol.Administrador, false, incluirUnidas: true);
        Assert.Equal(CancelacionService.ConCobros((await _cob.DeFacturaAsync(productos))!, true), r.Errores["General"]);
        _bd.Db.ChangeTracker.Clear();
        Assert.Empty(await _bd.Db.Cancelaciones.ToListAsync());
    }

    // ---------- Vencidas, lista, dashboard y pagos ----------
    [Fact]
    public async Task Las_vencidas_salen_primero_y_el_dashboard_las_cuenta()
    {
        var maria = _bd.ClienteRegistrado("María", "809-555-0199");
        await ACredito(cliente: maria);
        Ok((await Facturar(new CreditoPedido(Hoy.AddDays(5), "400"))).R);
        Assert.Equal(["Juan Pérez", "María"], (await _cob.DeudoresAsync()).Select(d => d.Nombre));
        _bd.Reloj.Avanzar(TimeSpan.FromDays(5));
        Assert.Equal(0m, (await _cob.TotalAsync()).Vencido); // el día del vencimiento todavía no
        _bd.Reloj.Avanzar(TimeSpan.FromDays(1));
        Assert.Equal(new TotalPorCobrar(1600m, 600m, 2, 2), (await Tablero()).PorCobrar);
    }

    [Fact] // RN-70, RF-238
    public async Task El_dashboard_y_el_cierre_dan_las_mismas_ventas_con_credito()
    {
        await ACredito("300");
        await Facturar(null, metodo: MetodoPago.Tarjeta);
        var (d, r) = (await Tablero(), await Resumen());
        Assert.Equal((2000m, r.TotalGeneral), (d.Ventas.VentasNetas, d.Ventas.VentasNetas));
        Assert.Equal(["Efectivo", "Tarjeta", "Transferencia", "A crédito"], d.Graficos!.PorMetodo.Select(m => m.Nombre));
        Assert.Equal([0m, 1000m, 0m, 1000m], d.Graficos.PorMetodo.Select(m => m.Monto));
        Assert.Equal(100m, d.Graficos.PorMetodo.Sum(m => m.Porcentaje));
        Assert.Equal(1800m, d.Graficos.Margen.Periodo.Monto); // el margen tampoco baja por ser a crédito
    }

    [Fact] // RF-239
    public async Task La_lista_filtra_las_facturas_a_credito_aparte_de_los_metodos()
    {
        var credito = await ACredito("300");
        var contado = (await Facturar(null)).Id!.Value;
        Task<List<FacturaResumen>> Lista(MetodoPago? m, bool c) => _fac.ListarVisiblesAsync("cajero1", Rol.Cajero, metodo: m, aCredito: c);
        var f = Assert.Single(await Lista(null, true));
        Assert.Equal((credito, 700m, "A crédito"), (f.Id, f.Credito!.Saldo, f.Credito.Texto));
        Assert.Equal(contado, Assert.Single(await Lista(MetodoPago.Efectivo, false)).Id);
        Assert.Equal(2, (await Lista(null, false)).Count);
    }

    [Fact] // RF-240
    public async Task La_lavada_a_credito_se_paga_al_lavador_pero_avisa_que_no_se_ha_cobrado()
    {
        await ACredito();
        await Facturar(null);
        async Task<List<bool>> Marcas() => (await new PagoService(_bd.Db, _bd.Reloj).CalcularAsync(_luis.Id, new Periodo(Hoy, Hoy), Rol.Administrador)).Calculo!.Lavadas.Select(l => l.SinCobrar).ToList();
        Assert.Equal([true, false], await Marcas());
        await CobrarOk("1000");
        Assert.Equal([false, false], await Marcas());
    }

    // ---------- Integridad ----------
    [Fact]
    public async Task Las_deudas_y_los_cobros_no_se_editan_ni_se_borran()
    {
        await ACredito("300");
        async Task Falla(Action<AppDbContext> cambio)
        {
            _bd.Db.ChangeTracker.Clear();
            cambio(_bd.Db);
            await Assert.ThrowsAsync<InvalidOperationException>(() => _bd.Db.SaveChangesAsync());
        }
        await Falla(db => db.CuentasPorCobrar.Single().Monto = 1m);
        await Falla(db => db.CuentasPorCobrar.Remove(db.CuentasPorCobrar.Single()));
        await Falla(db => db.CobroDetalles.Single().Monto = 1m);
        await Falla(db => db.Cobros.Single().Monto = 1m);
        await Falla(db => db.Cobros.Remove(db.Cobros.Single()));
        await Falla(db => db.MovimientosCaja.Remove(db.MovimientosCaja.Single()));
    }
}
