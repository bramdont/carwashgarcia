using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>HU-106: agregar productos a una factura ya generada, en otra factura unida a ella, y cancelarlas por separado o juntas.</summary>
public class ProductosAgregadosTests : IDisposable
{
    private const int Sencillo = 1, Carro = 2;

    private readonly BaseDatos _bd = new();
    private readonly FacturaService _fac;
    private readonly CancelacionService _can;
    private readonly PagoService _pagos;
    private readonly Usuario _luis;
    private readonly int _refresco;

    public ProductosAgregadosTests()
    {
        _fac = new FacturaService(_bd.Db, _bd.Reloj);
        _can = new CancelacionService(_bd.Db, _bd.Reloj);
        _pagos = new PagoService(_bd.Db, _bd.Reloj);
        Ok(new CajaService(_bd.Db, _bd.Reloj).AbrirAsync("1000", "cajero1", Rol.Cajero).GetAwaiter().GetResult());
        _luis = _bd.AgregarUsuario("luis", "Secreta123", Rol.Lavador, nombre: "Luis Lavador");
        Ok(_bd.Catalogo.RegistrarAsync(CampoDinero.Tarifa, Sencillo, Carro, "500", "admin1", Rol.Administrador).GetAwaiter().GetResult());
        Ok(_bd.Catalogo.RegistrarAsync(CampoDinero.ValorPago, Sencillo, Carro, "200", "admin1", Rol.Administrador).GetAwaiter().GetResult());
        Ok(new InventarioService(_bd.Db, _bd.Reloj).CrearAsync("Refresco", "75", "10", false, "cajero1", Rol.Cajero).GetAwaiter().GetResult());
        _refresco = _bd.Db.Productos.Single(p => p.Nombre == "Refresco").Id;
    }

    public void Dispose() => _bd.Dispose();

    private static void Ok(Resultado r) => Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));

    private LavadaFila Lavada() => new() { LavadoId = Sencillo, VehiculoId = Carro, LavadorId = _luis.Id };

    private async Task<Factura> DelLavador(int? cliente = null, bool itbis = false)
    {
        var (r, id) = await _fac.GenerarAsync(new BorradorFactura(cliente, itbis, MetodoPago.Efectivo, null, [Lavada()], []), "luis", "Luis Lavador", Rol.Lavador);
        Ok(r);
        return (await _fac.ObtenerAsync(id!.Value))!;
    }

    private Task<(Resultado Resultado, int? FacturaId)> Agregar(int a, int cantidad = 2, Rol rol = Rol.Cajero, int? cliente = null, bool itbis = false,
        MetodoPago metodo = MetodoPago.Tarjeta, decimal? visto = null, LavadaFila[]? lavadas = null) =>
        _fac.GenerarAsync(new BorradorFactura(cliente, itbis, metodo, null, lavadas ?? [], cantidad == 0 ? [] : [new ProductoFila { ProductoId = _refresco, Cantidad = cantidad }],
            TotalVisto: visto, FacturaOrigenId: a), "ana", "Ana Cajera", rol);

    private async Task<Factura> Agregada(int a, int cantidad = 2)
    {
        var (r, id) = await Agregar(a, cantidad);
        Ok(r);
        return (await _fac.ObtenerAsync(id!.Value))!;
    }

    private async Task<EstadoFactura> EstadoDe(Factura f) { _bd.Db.ChangeTracker.Clear(); return (await _fac.ObtenerAsync(f.Id))!.Estado; }
    private int Existencias() => _bd.Db.Productos.AsNoTracking().Single(p => p.Id == _refresco).Existencias;

    private async Task PagarALuis()
    {
        var periodo = new Periodo(Periodo.Hoy(_bd.Reloj).AddDays(-29), Periodo.Hoy(_bd.Reloj));
        var (c, calculo) = await _pagos.CalcularAsync(_luis.Id, periodo, Rol.Administrador);
        Ok(c);
        Ok((await _pagos.RegistrarAsync(_luis.Id, calculo!.Periodo, calculo.Firma, "admin1", Rol.Administrador, OrigenPago.Fuera)).Resultado);
        _bd.Db.ChangeTracker.Clear();
    }

    private async Task Turno(int aperturaId, EstadoApertura estado)
    {
        await _bd.Db.Aperturas.Where(a => a.Id == aperturaId).ExecuteUpdateAsync(s => s.SetProperty(a => a.Estado, estado));
        _bd.Db.ChangeTracker.Clear();
    }

    // ---------- Agregar ----------
    [Fact]
    public async Task Crea_otra_factura_unida_sin_tocar_la_del_lavador()
    {
        var cliente = _bd.ClienteRegistrado("María Gómez");
        var lavada = await DelLavador(cliente, itbis: true);
        var productos = await Agregada(lavada.Id);

        Assert.Equal((lavada.Id, lavada.Numero + 1, lavada.AperturaId), (productos.FacturaOrigenId, productos.Numero, productos.AperturaId));
        Assert.Equal(("María Gómez", cliente, true), (productos.Cliente, productos.ClienteId, productos.AplicaItbis)); // heredados (RN-65)
        Assert.Equal((150m, 27m, 177m), (productos.Subtotal, productos.Itbis, productos.Total));
        Assert.Equal((MetodoPago.Tarjeta, "Ana Cajera"), (productos.MetodoPago, productos.CajeroNombre));
        Assert.Equal(8, Existencias());

        var despues = (await _fac.ObtenerAsync(lavada.Id))!;
        Assert.Equal((lavada.Total, MetodoPago.Efectivo, "Luis Lavador", null), (despues.Total, despues.MetodoPago, despues.CajeroNombre, despues.FacturaOrigenId));
        Assert.Empty(despues.Productos);
        Assert.Equal(200m, Assert.Single(await _fac.LavadasVigentes().ToListAsync()).ValorPago); // el pago al lavador no cambia
        Assert.Contains($"\"unidaA\":\"{lavada.NumeroFormato}\"", (await _bd.Db.AuditLogs.SingleAsync(a => a.Accion == "Factura.Generar" && a.EntidadId == productos.Id.ToString())).ValorNuevo);
    }

    [Fact]
    public async Task El_cliente_y_el_ITBIS_que_envie_la_pantalla_no_cuentan()
    {
        var lavada = await DelLavador();
        var otro = _bd.ClienteRegistrado("Otro Cliente");
        var (r, id) = await Agregar(lavada.Id, cliente: otro, itbis: true);
        Ok(r);
        var f = (await _fac.ObtenerAsync(id!.Value))!;
        Assert.Equal((FacturaService.ClienteGeneral, null, false, 0m), (f.Cliente, f.ClienteId, f.AplicaItbis, f.Itbis));
    }

    [Fact] // el cliente pudo darse de baja o cambiar de nombre después de la lavada
    public async Task Conserva_el_cliente_de_la_primera_aunque_ya_no_este_activo()
    {
        var cliente = _bd.ClienteRegistrado("Rosa Baja");
        var lavada = await DelLavador(cliente);
        await _bd.Db.Clientes.Where(c => c.Id == cliente).ExecuteUpdateAsync(s => s.SetProperty(c => c.Activo, false).SetProperty(c => c.Nombre, "Rosa Nueva"));
        Assert.Equal("Rosa Baja", (await Agregada(lavada.Id)).Cliente);
    }

    [Fact]
    public async Task Agregar_varias_veces_une_todas_a_la_primera()
    {
        var lavada = await DelLavador();
        var a = await Agregada(lavada.Id);
        var b = await Agregada(a.Id, 1); // se pulsó desde la de los productos
        Assert.Equal(lavada.Id, b.FacturaOrigenId);
        foreach (var f in new[] { lavada, a, b })
            Assert.Equal([lavada.Id, a.Id, b.Id], (await _fac.GrupoAsync((await _fac.ObtenerAsync(f.Id))!, Rol.Cajero)).Select(x => x.Id));
    }

    [Fact]
    public async Task Solo_cajero_y_administrador_agregan_y_solo_productos()
    {
        var lavada = await DelLavador();
        Assert.Contains(FacturaService.SoloCajaAgrega, (await Agregar(lavada.Id, rol: Rol.Lavador)).Resultado.Errores.Values);
        Assert.Contains(FacturaService.SoloProductosAlAgregar, (await Agregar(lavada.Id, lavadas: [Lavada()])).Resultado.Errores.Values);
        Assert.Contains(FacturaService.SinProductosQueAgregar, (await Agregar(lavada.Id, cantidad: 0)).Resultado.Errores.Values);
        Assert.False((await Agregar(99999)).Resultado.Ok);
        Assert.Equal(FacturaService.SoloCajaAgrega, (await _fac.ParaAgregarProductosAsync(lavada.Id, Rol.Lavador)).Problema);
        Assert.Equal(1, await _bd.Db.Facturas.CountAsync());
        Ok((await Agregar(lavada.Id, rol: Rol.Administrador)).Resultado);
    }

    [Fact]
    public async Task No_se_agrega_a_una_cancelada_ni_con_solicitud_pendiente_pero_si_tras_rechazarla()
    {
        var lavada = await DelLavador();
        Ok(await _can.SolicitarAsync(lavada.Id, "ana", Rol.Cajero));
        Assert.Contains(FacturaService.SolicitadaAlAgregar, (await Agregar(lavada.Id)).Resultado.Errores.Values);
        Ok(await _can.ResolverAsync((await _can.SolicitudPendienteAsync(lavada.Id))!.Id, false, null, "admin1", Rol.Administrador));
        await Agregada(lavada.Id);
        Ok(await _can.CancelarDirectamenteAsync(lavada.Id, "error", "admin1", Rol.Administrador));
        Assert.Contains(FacturaService.CanceladaAlAgregar, (await Agregar(lavada.Id)).Resultado.Errores.Values);
        Assert.Equal(FacturaService.CanceladaAlAgregar, (await _fac.ParaAgregarProductosAsync(lavada.Id, Rol.Cajero)).Problema);
    }

    [Fact]
    public async Task No_se_agrega_si_el_turno_de_la_primera_ya_se_cerro_aunque_haya_otro_abierto()
    {
        var lavada = await DelLavador();
        await Turno(lavada.AperturaId, EstadoApertura.Cerrada);
        Assert.Contains(CajaService.CajaCerrada, (await Agregar(lavada.Id)).Resultado.Errores.Values);
        _bd.Reloj.Avanzar(TimeSpan.FromDays(1));
        Ok(await new CajaService(_bd.Db, _bd.Reloj).AbrirAsync("500", "cajero1", Rol.Cajero));
        Assert.Contains(FacturaService.TurnoCerradoAlAgregar, (await Agregar(lavada.Id)).Resultado.Errores.Values);
        Assert.Equal(1, await _bd.Db.Facturas.CountAsync());
        Assert.Equal(10, Existencias());
    }

    [Fact] // La lista ofrece agregar exactamente en las mismas facturas que el detalle
    public async Task La_lista_dice_a_cuales_se_les_puede_agregar()
    {
        async Task<Dictionary<int, bool>> Lista(Rol rol = Rol.Cajero, string actor = "ana") =>
            (await _fac.ListarVisiblesAsync(actor, rol)).ToDictionary(f => f.Id, f => f.AdmiteProductos);
        async Task ComoElDetalle()
        {
            foreach (var (id, admite) in await Lista())
                Assert.Equal((await _fac.ParaAgregarProductosAsync(id, Rol.Cajero)).Problema is null, admite);
        }

        var (sola, unida, pedida) = (await DelLavador(), await DelLavador(), await DelLavador());
        var productos = await Agregada(unida.Id);
        Ok(await _can.SolicitarAsync(pedida.Id, "ana", Rol.Cajero));
        Assert.Equal(new() { [sola.Id] = true, [unida.Id] = true, [productos.Id] = true, [pedida.Id] = false }, await Lista());
        await ComoElDetalle();
        Assert.All((await Lista(Rol.Lavador, "luis")).Values, Assert.False); // el lavador no agrega productos

        // Cancelada la primera, tampoco a la de los productos, aunque esa siga vigente. Se busca sola: la primera no está en la página.
        Ok(await _can.CancelarDirectamenteAsync(unida.Id, "error", "admin1", Rol.Administrador));
        Assert.False(Assert.Single(await _fac.ListarVisiblesAsync("ana", Rol.Cajero, productos.Numero)).AdmiteProductos);
        await ComoElDetalle();

        // Con el turno cerrado, a ninguna; las del turno siguiente, sí.
        await Turno(sola.AperturaId, EstadoApertura.CierreEnviado);
        Assert.All((await Lista()).Values, Assert.False);
        _bd.Reloj.Avanzar(TimeSpan.FromDays(1));
        Ok(await new CajaService(_bd.Db, _bd.Reloj).AbrirAsync("500", "cajero1", Rol.Cajero));
        var nueva = await DelLavador();
        Assert.Equal([nueva.Id], (await Lista()).Where(f => f.Value).Select(f => f.Key));
        await ComoElDetalle();
    }

    [Fact] // CL-69: el total se comprueba con el ITBIS de la primera factura
    public async Task El_total_que_vio_quien_cobra_se_comprueba_igual()
    {
        var lavada = await DelLavador(itbis: true);
        Assert.False((await Agregar(lavada.Id, visto: 150m)).Resultado.Ok);
        Ok((await Agregar(lavada.Id, visto: 177m)).Resultado);
    }

    [Fact]
    public async Task La_union_no_se_puede_cambiar_despues()
    {
        var f = await Agregada((await DelLavador()).Id);
        _bd.Db.ChangeTracker.Clear();
        (await _bd.Db.Facturas.SingleAsync(x => x.Id == f.Id)).FacturaOrigenId = null;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _bd.Db.SaveChangesAsync());
    }

    // ---------- Consulta ----------
    [Fact]
    public async Task La_lista_muestra_la_union_a_la_caja_y_no_al_lavador()
    {
        var lavada = await DelLavador();
        var productos = await Agregada(lavada.Id);
        var suelta = await DelLavador();

        var lista = (await _fac.ListarVisiblesAsync("ana", Rol.Cajero)).ToDictionary(f => f.Id);
        Assert.Equal((productos.Id, false), (Assert.Single(lista[lavada.Id].Unidas).Id, lista[lavada.Id].Unidas[0].EsPrimera));
        Assert.Equal((lavada.Id, true), (Assert.Single(lista[productos.Id].Unidas).Id, lista[productos.Id].Unidas[0].EsPrimera));
        Assert.Empty(lista[suelta.Id].Unidas);
        // Buscando solo una, la otra se encuentra igual.
        Assert.Single(Assert.Single(await _fac.ListarVisiblesAsync("ana", Rol.Cajero, productos.Numero)).Unidas);

        var delLavador = await _fac.ListarVisiblesAsync("luis", Rol.Lavador);
        Assert.Equal(2, delLavador.Count);
        Assert.All(delLavador, f => Assert.Empty(f.Unidas));
        Assert.Empty(await _fac.GrupoAsync(lavada, Rol.Lavador));
        Assert.Null(await _fac.ObtenerVisibleAsync(productos.Id, "luis", Rol.Lavador));
    }

    // ---------- Cancelar ----------
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sin_la_casilla_se_cancela_solo_la_elegida(bool laLavada)
    {
        var lavada = await DelLavador();
        var productos = await Agregada(lavada.Id);
        var (elegida, otra) = laLavada ? (lavada, productos) : (productos, lavada);
        Ok(await _can.CancelarDirectamenteAsync(elegida.Id, "se devolvió", "admin1", Rol.Administrador));

        Assert.Equal((EstadoFactura.Cancelada, EstadoFactura.Generada), (await EstadoDe(elegida), await EstadoDe(otra)));
        Assert.Equal(otra.Total, await _fac.FacturasDelCierre(lavada.AperturaId).Select(f => f.Total).SingleAsync());
        Assert.Equal(laLavada ? 8 : 10, Existencias());
        Assert.Equal(laLavada ? 0 : 1, await _fac.LavadasVigentes().CountAsync());
        Assert.Equal(!laLavada, (await Agregar(lavada.Id)).Resultado.Ok); // a la lavada vigente se le puede volver a agregar
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Con_la_casilla_se_cancelan_todas_con_el_mismo_motivo(bool desdeLaLavada)
    {
        var lavada = await DelLavador();
        var a = await Agregada(lavada.Id, 2);
        var b = await Agregada(lavada.Id, 3); // el mismo producto en dos facturas: las existencias vuelven completas
        Assert.Equal(5, Existencias());
        Ok(await _can.CancelarDirectamenteAsync(desdeLaLavada ? lavada.Id : b.Id, "el cliente se fue", "admin1", Rol.Administrador, incluirUnidas: true));

        foreach (var f in new[] { lavada, a, b })
        {
            Assert.Equal(EstadoFactura.Cancelada, await EstadoDe(f));
            Assert.Equal("el cliente se fue", (await _can.ObtenerCancelacionAsync(f.Id))!.Motivo);
        }
        Assert.Equal(10, Existencias());
        Assert.Empty(await _fac.FacturasDelCierre(lavada.AperturaId).ToListAsync());
        Assert.Equal(3, await _bd.Db.AuditLogs.CountAsync(x => x.Accion == "Factura.Cancelar"));
    }

    [Fact]
    public async Task Si_la_lavada_ya_se_pago_no_se_cancela_ninguna_sin_el_descuento()
    {
        var lavada = await DelLavador();
        var productos = await Agregada(lavada.Id);
        await PagarALuis();

        var r = await _can.CancelarDirectamenteAsync(productos.Id, "x", "admin1", Rol.Administrador, incluirUnidas: true);
        Assert.Contains($"La factura unida {lavada.NumeroFormato} tiene lavadas que ya se pagaron", Assert.Single(r.Errores.Values));
        Assert.Equal((EstadoFactura.Generada, EstadoFactura.Generada), (await EstadoDe(lavada), await EstadoDe(productos)));
        Assert.Equal(8, Existencias());

        Ok(await _can.CancelarDirectamenteAsync(productos.Id, "x", "admin1", Rol.Administrador, descontarPagadas: true, incluirUnidas: true));
        Assert.Equal((EstadoFactura.Cancelada, EstadoFactura.Cancelada), (await EstadoDe(lavada), await EstadoDe(productos)));
        Assert.Equal(200m, Assert.Single(await _bd.Db.DescuentosPendientes.AsNoTracking().ToListAsync()).Monto);
    }

    [Fact]
    public async Task Solo_los_productos_se_cancelan_sin_descuento_aunque_la_lavada_este_pagada()
    {
        var lavada = await DelLavador();
        var productos = await Agregada(lavada.Id);
        await PagarALuis();
        Ok(await _can.CancelarDirectamenteAsync(productos.Id, "x", "admin1", Rol.Administrador));
        Assert.Empty(await _bd.Db.DescuentosPendientes.ToListAsync());
        Assert.Equal(EstadoFactura.Generada, await EstadoDe(lavada));
    }

    [Fact]
    public async Task Una_ya_cancelada_no_impide_cancelar_las_demas_juntas()
    {
        var lavada = await DelLavador();
        var a = await Agregada(lavada.Id);
        var b = await Agregada(lavada.Id);
        Ok(await _can.CancelarDirectamenteAsync(a.Id, "primero", "admin1", Rol.Administrador));
        Ok(await _can.CancelarDirectamenteAsync(lavada.Id, "después", "admin1", Rol.Administrador, incluirUnidas: true));
        Assert.Equal(EstadoFactura.Cancelada, await EstadoDe(b));
        Assert.Equal("primero", (await _can.ObtenerCancelacionAsync(a.Id))!.Motivo);
        Assert.Equal(10, Existencias());
    }

    [Fact]
    public async Task Con_el_cierre_enviado_no_se_cancela_ninguna()
    {
        var lavada = await DelLavador();
        var productos = await Agregada(lavada.Id);
        await Turno(lavada.AperturaId, EstadoApertura.CierreEnviado);
        Assert.False((await _can.CancelarDirectamenteAsync(lavada.Id, "x", "admin1", Rol.Administrador, incluirUnidas: true)).Ok);
        Assert.False((await _can.SolicitarAsync(productos.Id, "ana", Rol.Cajero, incluirUnidas: true)).Ok);
        Assert.Equal((EstadoFactura.Generada, EstadoFactura.Generada), (await EstadoDe(lavada), await EstadoDe(productos)));
    }

    // ---------- Solicitudes del cajero ----------
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task El_cajero_solicita_las_dos_juntas_y_se_resuelven_juntas(bool aprobar)
    {
        var lavada = await DelLavador();
        var productos = await Agregada(lavada.Id);
        Ok(await _can.SolicitarAsync(productos.Id, "ana", Rol.Cajero, incluirUnidas: true));
        Assert.Equal((EstadoFactura.CancelacionSolicitada, EstadoFactura.CancelacionSolicitada), (await EstadoDe(lavada), await EstadoDe(productos)));
        Assert.Equal(2, await _can.ContarPendientesAsync());
        Assert.True((await _can.SolicitudPendienteAsync(lavada.Id))!.IncluirUnidas);

        // Sin indicar la casilla vale lo que marcó el cajero.
        Ok(await _can.ResolverAsync((await _can.SolicitudPendienteAsync(lavada.Id))!.Id, aprobar, "revisado", "admin1", Rol.Administrador));
        var final = aprobar ? EstadoFactura.Cancelada : EstadoFactura.Generada;
        Assert.Equal((final, final), (await EstadoDe(lavada), await EstadoDe(productos)));
        Assert.Equal(0, await _can.ContarPendientesAsync());
        Assert.Equal(aprobar ? 10 : 8, Existencias());
        if (aprobar) Assert.Equal("ana", (await _can.ObtenerCancelacionAsync(productos.Id))!.SolicitadaPor);
    }

    [Fact]
    public async Task El_administrador_puede_aprobar_solo_una_y_la_otra_sigue_pendiente()
    {
        var lavada = await DelLavador();
        var productos = await Agregada(lavada.Id);
        Ok(await _can.SolicitarAsync(lavada.Id, "ana", Rol.Cajero, incluirUnidas: true));
        Ok(await _can.ResolverAsync((await _can.SolicitudPendienteAsync(productos.Id))!.Id, true, "solo los productos", "admin1", Rol.Administrador, incluirUnidas: false));
        Assert.Equal((EstadoFactura.CancelacionSolicitada, EstadoFactura.Cancelada), (await EstadoDe(lavada), await EstadoDe(productos)));
    }

    [Fact] // la otra no tenía solicitud: se cancela como una cancelación directa
    public async Task El_administrador_puede_incluir_la_unida_que_nadie_solicito()
    {
        var lavada = await DelLavador();
        var productos = await Agregada(lavada.Id);
        Ok(await _can.SolicitarAsync(lavada.Id, "ana", Rol.Cajero));
        Assert.Equal(EstadoFactura.Generada, await EstadoDe(productos));
        Ok(await _can.ResolverAsync((await _can.SolicitudPendienteAsync(lavada.Id))!.Id, true, "todo", "admin1", Rol.Administrador, incluirUnidas: true));
        Assert.Equal((EstadoFactura.Cancelada, EstadoFactura.Cancelada), (await EstadoDe(lavada), await EstadoDe(productos)));
        Assert.Null((await _can.ObtenerCancelacionAsync(productos.Id))!.SolicitadaPor);
    }

    [Fact]
    public async Task Rechazar_no_toca_una_solicitud_hecha_aparte()
    {
        var lavada = await DelLavador();
        var productos = await Agregada(lavada.Id);
        Ok(await _can.SolicitarAsync(lavada.Id, "ana", Rol.Cajero));
        Ok(await _can.SolicitarAsync(productos.Id, "ana", Rol.Cajero));
        Ok(await _can.ResolverAsync((await _can.SolicitudPendienteAsync(lavada.Id))!.Id, false, null, "admin1", Rol.Administrador, incluirUnidas: true));
        Assert.Equal((EstadoFactura.Generada, EstadoFactura.CancelacionSolicitada), (await EstadoDe(lavada), await EstadoDe(productos)));
    }

    [Fact]
    public async Task Con_una_solicitud_pendiente_en_la_unida_no_se_cancelan_juntas_directamente()
    {
        var lavada = await DelLavador();
        var productos = await Agregada(lavada.Id);
        Ok(await _can.SolicitarAsync(productos.Id, "ana", Rol.Cajero));
        var r = await _can.CancelarDirectamenteAsync(lavada.Id, "x", "admin1", Rol.Administrador, incluirUnidas: true);
        Assert.Contains(productos.NumeroFormato, Assert.Single(r.Errores.Values));
        Assert.False((await _can.SolicitarAsync(lavada.Id, "ana", Rol.Cajero, incluirUnidas: true)).Ok);
        Assert.Equal(EstadoFactura.Generada, await EstadoDe(lavada));
        Ok(await _can.CancelarDirectamenteAsync(lavada.Id, "x", "admin1", Rol.Administrador)); // sola, sí
    }
}
