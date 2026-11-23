using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>EP-06: cancelación de facturas sobre la base real (SQLite en memoria).</summary>
public class CancelacionServiceTests : IDisposable
{
    private const int Sencillo = 1, Carro = 2;

    private readonly BaseDatos _bd = new();
    private readonly FacturaService _fac;
    private readonly CancelacionService _can;
    private readonly InventarioService _inv;
    private readonly Usuario _lavador;

    public CancelacionServiceTests()
    {
        _fac = new FacturaService(_bd.Db, _bd.Reloj);
        _can = new CancelacionService(_bd.Db, _bd.Reloj);
        _inv = new InventarioService(_bd.Db, _bd.Reloj);
        Assert.True(new CajaService(_bd.Db, _bd.Reloj).AbrirAsync("1000", "cajero1", Rol.Cajero).GetAwaiter().GetResult().Ok);
        _lavador = _bd.AgregarUsuario("lavador1", "Secreta123", Rol.Lavador, nombre: "Luis Lavador");
        Assert.True(_bd.Catalogo.RegistrarAsync(CampoDinero.Tarifa, Sencillo, Carro, "250", "admin1", Rol.Administrador).GetAwaiter().GetResult().Ok);
        Assert.True(_bd.Catalogo.RegistrarAsync(CampoDinero.ValorPago, Sencillo, Carro, "100", "admin1", Rol.Administrador).GetAwaiter().GetResult().Ok);
    }

    public void Dispose() => _bd.Dispose();

    private async Task<int> NuevoProducto(string nombre, int existencias = 10, string precio = "100")
    {
        Assert.True((await _inv.CrearAsync(nombre, precio, existencias.ToString(), false, "cajero1", Rol.Cajero)).Ok);
        return await _bd.Db.Productos.Where(p => p.Nombre == nombre).Select(p => p.Id).SingleAsync();
    }

    /// <summary>Genera una factura con una lavada y, opcionalmente, un producto.</summary>
    private async Task<Factura> Facturar(int? productoId = null, int cantidad = 1, string actor = "cajero1")
    {
        var lavadas = new[] { new LavadaFila { LavadoId = Sencillo, VehiculoId = Carro, LavadorId = _lavador.Id } };
        var productos = productoId is { } p ? new[] { new ProductoFila { ProductoId = p, Cantidad = cantidad } } : [];
        var (r, id) = await _fac.GenerarAsync(new BorradorFactura(null, false, MetodoPago.Efectivo, null, lavadas, productos), actor, "Nombre " + actor, Rol.Cajero);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return (await _fac.ObtenerAsync(id!.Value))!;
    }

    private async Task<Factura> Recargar(int id) { _bd.Db.ChangeTracker.Clear(); return (await _fac.ObtenerAsync(id))!; }

    private async Task<int> Existencias(int productoId) => (await _inv.ObtenerAsync(productoId))!.Existencias;

    private async Task CambiarApertura(int aperturaId, EstadoApertura estado)
    {
        _bd.Db.ChangeTracker.Clear();
        (await _bd.Db.Aperturas.SingleAsync(a => a.Id == aperturaId)).Estado = estado;
        await _bd.Db.SaveChangesAsync();
    }

    private async Task<int> SolicitudPendienteDe(int facturaId) => (await _can.SolicitudPendienteAsync(facturaId))!.Id;

    // ---------- HU-37 solicitar la cancelación ----------
    [Fact] // criterios 1 y 2
    public async Task El_cajero_solicita_y_la_factura_pasa_a_Cancelacion_solicitada_y_llega_al_administrador()
    {
        var f = await Facturar();
        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(20));
        var r = await _can.SolicitarAsync(f.Id, "ana", Rol.Cajero);
        Assert.True(r.Ok);

        Assert.Equal(EstadoFactura.CancelacionSolicitada, (await Recargar(f.Id)).Estado);
        var s = await _can.SolicitudPendienteAsync(f.Id);
        Assert.Equal(("ana", EstadoSolicitud.Pendiente, _bd.Reloj.Ahora.UtcDateTime), (s!.Solicitante, s.Estado, s.FechaUtc));

        var bandeja = Assert.Single(await _can.PendientesAsync());
        Assert.Equal((f.Id, f.Numero, f.Total, "ana"), (bandeja.FacturaId, bandeja.FacturaNumero, bandeja.Total, bandeja.Solicitante));
        Assert.Equal(1, await _can.ContarPendientesAsync());
        Assert.Single(await _bd.Db.AuditLogs.Where(a => a.Accion == "Factura.SolicitarCancelacion" && a.Usuario == "ana").ToListAsync());
    }

    [Fact]
    public async Task Solo_el_cajero_solicita_el_administrador_cancela_directamente_y_el_lavador_no_puede()
    {
        var f = await Facturar();
        Assert.Equal(CancelacionService.SoloCajero, (await _can.SolicitarAsync(f.Id, "admin1", Rol.Administrador)).Errores["General"]);
        Assert.Equal(CancelacionService.SinPermisoSolicitar, (await _can.SolicitarAsync(f.Id, "luis", Rol.Lavador)).Errores["General"]);
        Assert.Equal(EstadoFactura.Generada, (await Recargar(f.Id)).Estado);
        Assert.Equal(0, await _can.ContarPendientesAsync());
    }

    [Fact]
    public async Task No_se_puede_solicitar_dos_veces_ni_sobre_una_cancelada_ni_sobre_una_inexistente()
    {
        var f = await Facturar();
        Assert.True((await _can.SolicitarAsync(f.Id, "ana", Rol.Cajero)).Ok);
        Assert.Contains("ya tiene una solicitud de cancelación pendiente", (await _can.SolicitarAsync(f.Id, "ana", Rol.Cajero)).Errores["General"]);
        Assert.Single(await _can.PendientesAsync());

        var otra = await Facturar();
        Assert.True((await _can.CancelarDirectamenteAsync(otra.Id, "Error de captura", "admin1", Rol.Administrador)).Ok);
        Assert.Contains("ya está cancelada", (await _can.SolicitarAsync(otra.Id, "ana", Rol.Cajero)).Errores["General"]);
        Assert.Equal("La factura no existe.", (await _can.SolicitarAsync(9999, "ana", Rol.Cajero)).Errores["General"]);
    }

    [Fact] // criterio 3 (CL-14): si se rechaza, vuelve a Generada y sigue en el cierre
    public async Task Si_se_rechaza_la_factura_vuelve_a_Generada_y_sigue_en_su_cierre()
    {
        var f = await Facturar();
        await _can.SolicitarAsync(f.Id, "ana", Rol.Cajero);
        _bd.Reloj.Avanzar(TimeSpan.FromHours(1));

        var r = await _can.ResolverAsync(await SolicitudPendienteDe(f.Id), aprobar: false, "  Es correcta  ", "admin1", Rol.Administrador);
        Assert.True(r.Ok);

        var despues = await Recargar(f.Id);
        Assert.Equal((EstadoFactura.Generada, f.AperturaId), (despues.Estado, despues.AperturaId));
        Assert.Contains(await _fac.FacturasDelCierre(f.AperturaId).ToListAsync(), x => x.Id == f.Id); // sigue en el cierre
        Assert.Null(await _can.ObtenerCancelacionAsync(f.Id));
        Assert.Empty(await _can.PendientesAsync());

        var s = await _bd.Db.SolicitudesCancelacion.AsNoTracking().SingleAsync();
        Assert.Equal((EstadoSolicitud.Rechazada, "admin1", "Es correcta", _bd.Reloj.Ahora.UtcDateTime), (s.Estado, s.ResueltaPor, s.Motivo, s.FechaResolucionUtc));
        Assert.Single(await _bd.Db.AuditLogs.Where(a => a.Accion == "Factura.RechazarCancelacion").ToListAsync());
        Assert.Equal(0, await _bd.Db.Cancelaciones.CountAsync());

        // y se puede volver a solicitar
        Assert.True((await _can.SolicitarAsync(f.Id, "ana", Rol.Cajero)).Ok);
    }

    // ---------- HU-38 aprobar o rechazar ----------
    [Fact] // criterio 1
    public async Task Al_aprobar_el_motivo_es_obligatorio_y_sin_motivo_no_cambia_nada()
    {
        var f = await Facturar();
        await _can.SolicitarAsync(f.Id, "ana", Rol.Cajero);
        var id = await SolicitudPendienteDe(f.Id);

        foreach (var motivo in new[] { null, "", "   " })
            Assert.Equal(CancelacionService.MotivoObligatorio, (await _can.ResolverAsync(id, true, motivo, "admin1", Rol.Administrador)).Errores["Motivo"]);
        Assert.Equal(EstadoFactura.CancelacionSolicitada, (await Recargar(f.Id)).Estado);
        Assert.Equal(EstadoSolicitud.Pendiente, (await _bd.Db.SolicitudesCancelacion.AsNoTracking().SingleAsync()).Estado);
        Assert.False((await _can.ResolverAsync(id, true, new string('x', 301), "admin1", Rol.Administrador)).Ok);
    }

    [Fact] // criterio 3: quién solicitó, quién resolvió, fecha y motivo
    public async Task Al_aprobar_se_registra_quien_solicito_quien_resolvio_fecha_y_motivo()
    {
        var f = await Facturar();
        await _can.SolicitarAsync(f.Id, "ana", Rol.Cajero);
        _bd.Reloj.Avanzar(TimeSpan.FromHours(2));
        Assert.True((await _can.ResolverAsync(await SolicitudPendienteDe(f.Id), true, " Cliente se equivocó de vehículo ", "admin1", Rol.Administrador)).Ok);

        var s = await _bd.Db.SolicitudesCancelacion.AsNoTracking().SingleAsync();
        Assert.Equal(("ana", EstadoSolicitud.Aprobada, "admin1", "Cliente se equivocó de vehículo", _bd.Reloj.Ahora.UtcDateTime),
            (s.Solicitante, s.Estado, s.ResueltaPor, s.Motivo, s.FechaResolucionUtc));
        var c = (await _can.ObtenerCancelacionAsync(f.Id))!;
        Assert.Equal(("Cliente se equivocó de vehículo", "ana", "admin1", _bd.Reloj.Ahora.UtcDateTime), (c.Motivo, c.SolicitadaPor, c.AutorizadaPor, c.FechaUtc));
        Assert.Equal(EstadoFactura.Cancelada, (await Recargar(f.Id)).Estado);
        Assert.Empty(await _can.PendientesAsync());
    }

    [Fact]
    public async Task Solo_el_administrador_resuelve_y_una_solicitud_resuelta_no_se_resuelve_de_nuevo()
    {
        var f = await Facturar();
        await _can.SolicitarAsync(f.Id, "ana", Rol.Cajero);
        var id = await SolicitudPendienteDe(f.Id);

        Assert.Equal(CancelacionService.SoloAdministrador, (await _can.ResolverAsync(id, true, "Motivo", "ana", Rol.Cajero)).Errores["General"]);
        Assert.Equal(CancelacionService.SoloAdministrador, (await _can.ResolverAsync(id, false, null, "luis", Rol.Lavador)).Errores["General"]);
        Assert.Equal(EstadoFactura.CancelacionSolicitada, (await Recargar(f.Id)).Estado);

        Assert.True((await _can.ResolverAsync(id, false, null, "admin1", Rol.Administrador)).Ok); // rechazo sin motivo: permitido
        Assert.Equal("La solicitud ya fue resuelta.", (await _can.ResolverAsync(id, true, "Motivo", "admin1", Rol.Administrador)).Errores["General"]);
        Assert.Equal("La solicitud no existe.", (await _can.ResolverAsync(9999, true, "Motivo", "admin1", Rol.Administrador)).Errores["General"]);
        Assert.Equal(EstadoFactura.Generada, (await Recargar(f.Id)).Estado);
    }

    // ---------- HU-39 cancelar directamente ----------
    [Fact] // criterio 1
    public async Task El_administrador_cancela_directamente_y_el_motivo_es_obligatorio()
    {
        var f = await Facturar();
        Assert.Equal(CancelacionService.MotivoObligatorio, (await _can.CancelarDirectamenteAsync(f.Id, "  ", "admin1", Rol.Administrador)).Errores["Motivo"]);
        Assert.Equal(EstadoFactura.Generada, (await Recargar(f.Id)).Estado);

        Assert.True((await _can.CancelarDirectamenteAsync(f.Id, "Error de captura", "admin1", Rol.Administrador)).Ok);
        var c = (await _can.ObtenerCancelacionAsync(f.Id))!;
        Assert.Equal(("Error de captura", (string?)null, "admin1"), (c.Motivo, c.SolicitadaPor, c.AutorizadaPor)); // nadie la solicitó
        Assert.Equal(EstadoFactura.Cancelada, (await Recargar(f.Id)).Estado);
        Assert.Equal(0, await _bd.Db.SolicitudesCancelacion.CountAsync()); // sin solicitud previa
    }

    [Fact]
    public async Task Solo_el_administrador_cancela_directamente_y_no_si_hay_solicitud_pendiente_o_ya_esta_cancelada()
    {
        var f = await Facturar();
        Assert.Equal(CancelacionService.SoloAdministrador, (await _can.CancelarDirectamenteAsync(f.Id, "Motivo", "ana", Rol.Cajero)).Errores["General"]);
        Assert.Equal(EstadoFactura.Generada, (await Recargar(f.Id)).Estado);

        await _can.SolicitarAsync(f.Id, "ana", Rol.Cajero);
        Assert.Contains("apruébela o recházela", (await _can.CancelarDirectamenteAsync(f.Id, "Motivo", "admin1", Rol.Administrador)).Errores["General"]);

        var otra = await Facturar();
        Assert.True((await _can.CancelarDirectamenteAsync(otra.Id, "Motivo", "admin1", Rol.Administrador)).Ok);
        Assert.Contains("ya está cancelada", (await _can.CancelarDirectamenteAsync(otra.Id, "Otra vez", "admin1", Rol.Administrador)).Errores["General"]);
        Assert.Equal("La factura no existe.", (await _can.CancelarDirectamenteAsync(9999, "Motivo", "admin1", Rol.Administrador)).Errores["General"]);
        Assert.Equal(1, await _bd.Db.Cancelaciones.CountAsync());
    }

    [Fact] // criterio 2: mismas validaciones y efectos que una aprobada
    public async Task Cancelar_directamente_y_aprobar_aplican_los_mismos_efectos()
    {
        var p = await NuevoProducto("Cera", existencias: 10);
        var directa = await Facturar(p, 3);
        var aprobada = await Facturar(p, 2);
        Assert.Equal(5, await Existencias(p));

        await _can.SolicitarAsync(aprobada.Id, "ana", Rol.Cajero);
        await _can.ResolverAsync(await SolicitudPendienteDe(aprobada.Id), true, "Motivo A", "admin1", Rol.Administrador);
        await _can.CancelarDirectamenteAsync(directa.Id, "Motivo B", "admin1", Rol.Administrador);

        Assert.Equal(10, await Existencias(p));
        var entradas = await _bd.Db.Movimientos.AsNoTracking().Where(m => m.Origen == OrigenMovimiento.Cancelacion).OrderBy(m => m.FacturaId).ToListAsync();
        Assert.Equal(2, entradas.Count);
        Assert.All(entradas, m => Assert.Equal((TipoMovimiento.Entrada, "admin1"), (m.Tipo, m.Usuario)));
        Assert.Equal(2, await _bd.Db.AuditLogs.CountAsync(a => a.Accion == "Factura.Cancelar"));
    }

    // ---------- HU-40 cierres ----------
    [Theory] // criterio 1 (CL-09)
    [InlineData(EstadoApertura.CierreEnviado, "pendiente de aprobación")]
    [InlineData(EstadoApertura.Cerrada, "ya aprobado")]
    public async Task No_se_cancela_una_factura_de_un_cierre_pendiente_o_aprobado_y_se_informa_el_motivo(EstadoApertura estado, string texto)
    {
        var p = await NuevoProducto("Cera", existencias: 10);
        var f = await Facturar(p, 2);
        await CambiarApertura(f.AperturaId, estado);

        foreach (var r in new[]
        {
            await _can.SolicitarAsync(f.Id, "ana", Rol.Cajero),
            await _can.CancelarDirectamenteAsync(f.Id, "Motivo", "admin1", Rol.Administrador),
        })
        {
            Assert.False(r.Ok);
            Assert.Contains(texto, r.Errores["General"]);
        }
        // nada cambió
        Assert.Equal(EstadoFactura.Generada, (await Recargar(f.Id)).Estado);
        Assert.Equal(8, await Existencias(p));
        Assert.Equal(0, await _bd.Db.Cancelaciones.CountAsync() + await _bd.Db.SolicitudesCancelacion.CountAsync());
        Assert.Equal(0, await _bd.Db.Movimientos.CountAsync(m => m.Origen == OrigenMovimiento.Cancelacion));
    }

    [Fact] // la solicitud pendiente no se puede aprobar si el cierre se envió después; queda pendiente para rechazarla
    public async Task Aprobar_una_solicitud_cuyo_cierre_ya_se_envio_se_rechaza_y_la_solicitud_sigue_pendiente()
    {
        var f = await Facturar();
        await _can.SolicitarAsync(f.Id, "ana", Rol.Cajero);
        await CambiarApertura(f.AperturaId, EstadoApertura.CierreEnviado);

        var r = await _can.ResolverAsync(await SolicitudPendienteDe(f.Id), true, "Motivo", "admin1", Rol.Administrador);
        Assert.Contains("cierre de caja pendiente de aprobación", r.Errores["General"]);
        Assert.Equal(EstadoFactura.CancelacionSolicitada, (await Recargar(f.Id)).Estado);
        Assert.Equal(1, await _can.ContarPendientesAsync());
        Assert.True((await _can.ResolverAsync(await SolicitudPendienteDe(f.Id), false, null, "admin1", Rol.Administrador)).Ok); // rechazar sí se puede
    }

    [Fact] // criterio 2 (CL-10): si el cierre se rechaza, la apertura deja de estar enviada y la factura queda libre
    public async Task Si_el_cierre_se_rechaza_la_factura_queda_libre_y_se_puede_cancelar()
    {
        var f = await Facturar();
        await CambiarApertura(f.AperturaId, EstadoApertura.CierreEnviado);
        Assert.False((await _can.CancelarDirectamenteAsync(f.Id, "Motivo", "admin1", Rol.Administrador)).Ok);

        await CambiarApertura(f.AperturaId, EstadoApertura.Abierta); // EP-07 devolverá la apertura a este estado al rechazar el cierre
        Assert.True((await _can.CancelarDirectamenteAsync(f.Id, "Motivo", "admin1", Rol.Administrador)).Ok);
    }

    // ---------- HU-42 efectos ----------
    [Fact] // criterio 1
    public async Task Cancelar_regresa_los_productos_al_almacen_con_una_entrada_por_cada_uno_vinculada_a_la_factura()
    {
        var a = await NuevoProducto("Prod A", existencias: 10);
        var b = await NuevoProducto("Prod B", existencias: 4);
        var lavadas = new[] { new LavadaFila { LavadoId = Sencillo, VehiculoId = Carro, LavadorId = _lavador.Id } };
        var (r, id) = await _fac.GenerarAsync(new BorradorFactura(null, false, MetodoPago.Efectivo, null, lavadas,
            [new ProductoFila { ProductoId = a, Cantidad = 3 }, new ProductoFila { ProductoId = b, Cantidad = 4 }]), "cajero1", "Cajero", Rol.Cajero);
        Assert.True(r.Ok);
        Assert.Equal((7, 0), (await Existencias(a), await Existencias(b)));

        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(7));
        Assert.True((await _can.CancelarDirectamenteAsync(id!.Value, "Devolución", "admin1", Rol.Administrador)).Ok);

        Assert.Equal((10, 4), (await Existencias(a), await Existencias(b)));
        var numero = (await _fac.ObtenerAsync(id.Value))!.NumeroFormato;
        var entradas = await _bd.Db.Movimientos.AsNoTracking().Where(m => m.Origen == OrigenMovimiento.Cancelacion).OrderBy(m => m.ProductoId).ToListAsync();
        Assert.Equal([3, 4], entradas.Select(m => m.Cantidad));
        Assert.All(entradas, m => Assert.Equal((TipoMovimiento.Entrada, id.Value, $"Cancelación factura {numero}", "admin1", _bd.Reloj.Ahora.UtcDateTime),
            (m.Tipo, m.FacturaId, m.Motivo, m.Usuario, m.FechaUtc)));
    }

    [Fact] // también cuando la venta dejó el producto en negativo o el producto ya se dio de baja
    public async Task Cancelar_devuelve_las_existencias_aunque_hayan_quedado_negativas_o_el_producto_este_de_baja()
    {
        var p = await NuevoProducto("Shampoo", existencias: 2);
        var f = await Facturar(p, 5); // queda en -3
        Assert.Equal(-3, await Existencias(p));
        await _inv.DarDeBajaAsync(p, "admin1", Rol.Administrador);

        Assert.True((await _can.CancelarDirectamenteAsync(f.Id, "Error", "admin1", Rol.Administrador)).Ok);
        Assert.Equal(2, await Existencias(p));
    }

    [Fact] // criterios 2 y 3 (y la base de 4): la factura cancelada sale de los pendientes de pago y del cierre
    public async Task La_factura_cancelada_sale_de_los_pendientes_de_pago_y_del_cierre_pero_el_administrador_la_sigue_viendo()
    {
        var f1 = await Facturar();
        var f2 = await Facturar();
        Assert.Equal(2, await _fac.LavadasVigentes().CountAsync(l => l.LavadorId == _lavador.Id));
        Assert.Equal(2, await _fac.FacturasDelCierre(f1.AperturaId).CountAsync());

        Assert.True((await _can.CancelarDirectamenteAsync(f1.Id, "Error", "admin1", Rol.Administrador)).Ok);

        Assert.Equal([f2.Id], await _fac.LavadasVigentes().Where(l => l.LavadorId == _lavador.Id).Select(l => l.FacturaId).ToListAsync());
        Assert.Equal([f2.Id], await _fac.FacturasDelCierre(f1.AperturaId).Select(f => f.Id).ToListAsync());
        // Sin el filtro, la lavada cancelada sigue consultable (con su estado) para el administrador (criterio 4).
        Assert.Equal(2, await _bd.Db.FacturaLavadas.CountAsync(l => l.LavadorId == _lavador.Id));
        Assert.Equal(EstadoFactura.Cancelada, (await Recargar(f1.Id)).Estado);
    }

    [Fact] // criterio 5
    public async Task La_factura_cancelada_se_conserva_completa_y_su_numero_no_se_reutiliza()
    {
        var p = await NuevoProducto("Cera");
        var f = await Facturar(p, 2);
        Assert.True((await _can.CancelarDirectamenteAsync(f.Id, "Error", "admin1", Rol.Administrador)).Ok);

        var guardada = await Recargar(f.Id);
        Assert.Equal((EstadoFactura.Cancelada, f.Numero, f.Total, 1, 1), (guardada.Estado, guardada.Numero, guardada.Total, guardada.Lavadas.Count, guardada.Productos.Count));
        Assert.Equal(f.Numero + 1, (await Facturar()).Numero); // el siguiente número es nuevo
        Assert.Equal(2, await _bd.Db.Facturas.CountAsync());
    }

    [Fact] // criterio 6
    public async Task La_cancelacion_queda_en_la_bitacora_con_motivo_solicitante_y_autorizador()
    {
        var f = await Facturar();
        await _can.SolicitarAsync(f.Id, "ana", Rol.Cajero);
        await _can.ResolverAsync(await SolicitudPendienteDe(f.Id), true, "Cobro duplicado", "admin1", Rol.Administrador);

        var a = await _bd.Db.AuditLogs.AsNoTracking().SingleAsync(x => x.Accion == "Factura.Cancelar");
        Assert.Equal(("Factura", f.Id.ToString(), "admin1"), (a.Entidad, a.EntidadId, a.Usuario));
        Assert.Contains("CancelacionSolicitada", a.ValorAnterior);
        Assert.Contains("Cancelada", a.ValorNuevo);
        Assert.Contains("Cobro duplicado", a.ValorNuevo);
        Assert.Contains("ana", a.ValorNuevo);
        Assert.Contains("admin1", a.ValorNuevo);
    }

    // ---------- Integridad ----------
    [Fact]
    public async Task Una_factura_no_se_cancela_dos_veces_ni_el_registro_de_cancelacion_se_modifica()
    {
        var f = await Facturar();
        Assert.True((await _can.CancelarDirectamenteAsync(f.Id, "Primera", "admin1", Rol.Administrador)).Ok);

        _bd.Db.ChangeTracker.Clear();
        _bd.Db.Cancelaciones.Add(new Cancelacion { FacturaId = f.Id, Motivo = "Segunda", AutorizadaPor = "admin2", FechaUtc = _bd.Reloj.Ahora.UtcDateTime });
        await Assert.ThrowsAsync<DbUpdateException>(() => _bd.Db.SaveChangesAsync()); // índice único: una cancelación por factura

        _bd.Db.ChangeTracker.Clear();
        (await _bd.Db.Cancelaciones.SingleAsync()).Motivo = "Cambiado";
        await Assert.ThrowsAsync<InvalidOperationException>(() => _bd.Db.SaveChangesAsync());
        _bd.Db.ChangeTracker.Clear();
        _bd.Db.Cancelaciones.Remove(await _bd.Db.Cancelaciones.SingleAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => _bd.Db.SaveChangesAsync());

        _bd.Db.ChangeTracker.Clear();
        Assert.Equal("Primera", (await _can.ObtenerCancelacionAsync(f.Id))!.Motivo);
    }

    [Fact]
    public async Task La_base_impide_dos_solicitudes_pendientes_de_la_misma_factura()
    {
        var f = await Facturar();
        await _can.SolicitarAsync(f.Id, "ana", Rol.Cajero);
        _bd.Db.ChangeTracker.Clear();
        _bd.Db.SolicitudesCancelacion.Add(new SolicitudCancelacion { FacturaId = f.Id, Solicitante = "otro", FechaUtc = _bd.Reloj.Ahora.UtcDateTime });
        await Assert.ThrowsAsync<DbUpdateException>(() => _bd.Db.SaveChangesAsync());
    }

    // ---------- HU-22 criterio 2 ----------
    [Fact]
    public async Task El_historial_del_producto_muestra_la_factura_vinculada_a_la_venta_y_a_la_cancelacion()
    {
        var p = await NuevoProducto("Cera", existencias: 10);
        var f = await Facturar(p, 2);
        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(5));
        await _can.CancelarDirectamenteAsync(f.Id, "Error", "admin1", Rol.Administrador);

        var h = await _inv.HistorialAsync(p);
        var cancelacion = h.First(m => m.Origen == OrigenMovimiento.Cancelacion);
        var venta = h.First(m => m.Origen == OrigenMovimiento.Venta);
        Assert.Equal((TipoMovimiento.Entrada, f.Numero, f.Id), (cancelacion.Tipo, cancelacion.FacturaNumero, cancelacion.FacturaId));
        Assert.Equal((TipoMovimiento.Salida, f.Numero), (venta.Tipo, venta.FacturaNumero));
        Assert.Equal(OrigenMovimiento.Cancelacion, h[0].Origen); // la cancelación es lo más reciente
    }
}
