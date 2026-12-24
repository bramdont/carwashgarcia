using System.Net;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>EP-06 sobre la aplicación completa: permisos por URL y flujo de solicitud, aprobación y cancelación.</summary>
public class IntegracionCancelacionTests : IClassFixture<AppFactory>
{
    private const int Sencillo = 1, Carro = 2;
    private readonly AppFactory _app;

    public IntegracionCancelacionTests(AppFactory app)
    {
        _app = app;
        Servicio(db =>
        {
            if (!db.Aperturas.Any(a => a.Estado == EstadoApertura.Abierta))
                db.Aperturas.Add(new AperturaCaja { FechaUtc = _app.Reloj.Ahora.UtcDateTime, Usuario = "semilla", FondoInicial = 0m });
            if (!db.Combinaciones.Any(c => c.TipoLavadoId == Sencillo && c.TipoVehiculoId == Carro))
                db.Combinaciones.Add(new Combinacion { TipoLavadoId = Sencillo, TipoVehiculoId = Carro, Tarifa = 250m, ValorPago = 100m });
            db.SaveChanges();
        });
    }

    private void Servicio(Action<AppDbContext> accion) => _app.Servicio(sp => { accion(sp.GetRequiredService<AppDbContext>()); return 0; });
    private T Leer<T>(Func<AppDbContext, T> f) => _app.Servicio(sp => f(sp.GetRequiredService<AppDbContext>()));

    private async Task<(HttpClient Cliente, string Usuario)> Sesion(Rol rol)
    {
        var usuario = "u" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);
        return (c, usuario);
    }

    private int NuevoProducto(string nombre, int existencias = 20)
    {
        var p = new Producto { Nombre = nombre, Precio = 100m, Existencias = existencias };
        Servicio(db => { db.Productos.Add(p); db.SaveChanges(); });
        return p.Id;
    }

    /// <summary>Genera una factura real (lavada y, si se pide, producto) por el servicio de facturación.</summary>
    private Factura NuevaFactura(int? productoId = null, int cantidad = 1) => _app.Servicio(sp =>
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var lavador = _app.AgregarUsuario("l" + Guid.NewGuid().ToString("N")[..8], "Secreta123", Rol.Lavador);
        var lavadas = new[] { new LavadaFila { LavadoId = Sencillo, VehiculoId = Carro, LavadorId = lavador.Id } };
        var productos = productoId is { } p ? new[] { new ProductoFila { ProductoId = p, Cantidad = cantidad } } : [];
        var (r, id) = sp.GetRequiredService<FacturaService>()
            .GenerarAsync(new BorradorFactura(null, false, MetodoPago.Efectivo, null, lavadas, productos), "cajero-semilla", "Cajero Semilla", Rol.Cajero)
            .GetAwaiter().GetResult();
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return db.Facturas.AsNoTracking().Single(f => f.Id == id);
    });

    private static Task<HttpResponseMessage> Post(HttpClient c, int facturaId, string handler, params (string, string)[] campos) =>
        Http.PostAsync(c, $"/Facturas/Detalle/{facturaId}", $"/Facturas/Detalle/{facturaId}?handler={handler}", campos);

    private EstadoFactura Estado(int id) => Leer(db => db.Facturas.AsNoTracking().Single(f => f.Id == id).Estado);

    /// <summary>Paga al lavador de la factura (con todas sus lavadas pendientes), como lo hace la pantalla de pagos.</summary>
    private void PagarLavadorDe(Factura f) => _app.Servicio(sp =>
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var lavadorId = db.FacturaLavadas.AsNoTracking().Single(l => l.FacturaId == f.Id).LavadorId;
        var pagos = sp.GetRequiredService<PagoService>();
        var hoy = Periodo.Hoy(_app.Reloj);
        var periodo = new Periodo(hoy.AddDays(-29), hoy);
        var (_, calculo) = pagos.CalcularAsync(lavadorId, periodo, Rol.Administrador).GetAwaiter().GetResult();
        var (r, _) = pagos.RegistrarAsync(lavadorId, periodo, calculo!.Firma, "admin-semilla", Rol.Administrador, OrigenPago.Fuera).GetAwaiter().GetResult();
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return 0;
    });

    private List<DescuentoPendiente> DescuentosDe(Factura f) => Leer(db => db.DescuentosPendientes.AsNoTracking()
        .Where(d => db.FacturaLavadas.Any(l => l.Id == d.OrigenFacturaLavadaId && l.FacturaId == f.Id)).ToList());

    // ---------- Permisos por URL ----------
    [Fact]
    public async Task Solo_el_administrador_ve_las_solicitudes_de_cancelacion()
    {
        var (admin, _) = await Sesion(Rol.Administrador);
        var (cajero, _) = await Sesion(Rol.Cajero);
        var (lavador, _) = await Sesion(Rol.Lavador);

        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/Solicitudes")).StatusCode);
        Assert.StartsWith("/AccesoDenegado", (await cajero.GetAsync("/Solicitudes")).Ruta());
        Assert.StartsWith("/AccesoDenegado", (await lavador.GetAsync("/Solicitudes")).Ruta());
        Assert.StartsWith("/Login", (await _app.NuevoCliente().GetAsync("/Solicitudes")).Ruta());

        Assert.Contains("Bandeja de solicitudes", await admin.TextoAsync("/Portal/Administrador"));
        Assert.DoesNotContain("Bandeja de solicitudes", await cajero.TextoAsync("/Portal/Cajero"));
    }

    // ---------- HU-37 solicitar ----------
    [Fact]
    public async Task El_cajero_solicita_la_cancelacion_y_llega_a_la_lista_y_al_panel_del_administrador()
    {
        var f = NuevaFactura();
        var (cajero, usuarioCajero) = await Sesion(Rol.Cajero);

        var detalle = await cajero.TextoAsync($"/Facturas/Detalle/{f.Id}");
        Assert.Contains("Solicitar cancelación", detalle);
        Assert.DoesNotContain("Cancelar factura", detalle); // el cajero no cancela directamente

        var r = await Post(cajero, f.Id, "Solicitar");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal(EstadoFactura.CancelacionSolicitada, Estado(f.Id));

        var despues = await cajero.TextoAsync($"/Facturas/Detalle/{f.Id}");
        Assert.Contains("Solicitud de cancelación enviada al administrador.", despues);
        Assert.Contains("Cancelación solicitada", despues);
        Assert.Contains("Está esperando la decisión del administrador.", despues);
        Assert.DoesNotContain("handler=Solicitar", despues); // ya no puede pedirla otra vez

        var (admin, _) = await Sesion(Rol.Administrador);
        var lista = await admin.TextoAsync("/Solicitudes");
        Assert.Contains(f.NumeroFormato, lista);
        Assert.Contains(usuarioCajero, lista);
        Assert.Matches(@"Cancelaciones <b>[1-9]\d*</b>", await admin.TextoAsync("/Portal/Administrador")); // DSH-05 del dashboard (HU-81)
        Assert.Contains("Cancelación solicitada", await admin.TextoAsync("/Facturas")); // y el estado en el listado
    }

    // ---------- HU-38 aprobar o rechazar ----------
    [Fact]
    public async Task El_administrador_aprueba_con_motivo_y_la_factura_queda_cancelada_con_todos_sus_datos()
    {
        var producto = NuevoProducto("Cera" + Guid.NewGuid().ToString("N")[..6], existencias: 20);
        var f = NuevaFactura(producto, cantidad: 3);
        Assert.Equal(17, Leer(db => db.Productos.Single(p => p.Id == producto).Existencias));
        var (cajero, usuarioCajero) = await Sesion(Rol.Cajero);
        await Post(cajero, f.Id, "Solicitar");
        var (admin, usuarioAdmin) = await Sesion(Rol.Administrador);
        var solicitudId = Leer(db => db.SolicitudesCancelacion.Single(s => s.FacturaId == f.Id && s.Estado == EstadoSolicitud.Pendiente).Id);

        // sin motivo se rechaza y la factura sigue esperando
        var sinMotivo = await Post(admin, f.Id, "Aprobar", ("solicitudId", solicitudId.ToString()), ("Motivo", ""));
        Assert.Equal(HttpStatusCode.OK, sinMotivo.StatusCode);
        Assert.Contains("El motivo de la cancelación es obligatorio.", await sinMotivo.Content.TextoAsync());
        Assert.Equal(EstadoFactura.CancelacionSolicitada, Estado(f.Id));

        var ok = await Post(admin, f.Id, "Aprobar", ("solicitudId", solicitudId.ToString()), ("Motivo", "Cobro duplicado"));
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        Assert.Equal(EstadoFactura.Cancelada, Estado(f.Id));
        Assert.Equal(20, Leer(db => db.Productos.Single(p => p.Id == producto).Existencias)); // el producto regresó al almacén

        var html = await admin.TextoAsync($"/Facturas/Detalle/{f.Id}");
        Assert.Contains("Solicitud aprobada: la factura quedó cancelada.", html);
        Assert.Contains("Factura cancelada", html);
        Assert.Contains("Cobro duplicado", html);
        Assert.Contains(usuarioCajero, html);  // quién la solicitó
        Assert.Contains(usuarioAdmin, html);   // quién la autorizó
        Assert.DoesNotContain("Aprobar y cancelar", html);

        // La factura se conserva y se imprime marcada como cancelada.
        Assert.Contains("FACTURA CANCELADA", await admin.TextoAsync($"/Facturas/Imprimir/{f.Id}"));
        Assert.Contains("Cancelada", await admin.TextoAsync("/Facturas?Numero=" + f.Numero));
        // El historial del almacén muestra la venta y la cancelación vinculadas a la factura (HU-22).
        var historial = await admin.TextoAsync($"/Almacen/Historial/{producto}");
        Assert.Contains($"Venta · factura {f.NumeroFormato}", historial);
        Assert.Contains($"Cancelación · factura {f.NumeroFormato}", historial);
    }

    [Fact]
    public async Task El_administrador_rechaza_y_la_factura_vuelve_a_Generada()
    {
        var f = NuevaFactura();
        var (cajero, _) = await Sesion(Rol.Cajero);
        await Post(cajero, f.Id, "Solicitar");
        var (admin, _) = await Sesion(Rol.Administrador);
        var solicitudId = Leer(db => db.SolicitudesCancelacion.Single(s => s.FacturaId == f.Id).Id);

        var r = await Post(admin, f.Id, "Rechazar", ("solicitudId", solicitudId.ToString()), ("Motivo", ""));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal(EstadoFactura.Generada, Estado(f.Id));
        var html = await admin.TextoAsync($"/Facturas/Detalle/{f.Id}");
        Assert.Contains("Solicitud rechazada: la factura vuelve a Generada.", html);
        Assert.Contains("Generada", html);
        Assert.DoesNotContain("Factura cancelada", html);
        Assert.DoesNotContain(f.NumeroFormato, await admin.TextoAsync("/Solicitudes"));
    }

    // ---------- HU-39 cancelar directamente ----------
    [Fact]
    public async Task El_administrador_cancela_directamente_con_motivo_obligatorio()
    {
        var f = NuevaFactura();
        var (admin, usuarioAdmin) = await Sesion(Rol.Administrador);
        var detalle = await admin.TextoAsync($"/Facturas/Detalle/{f.Id}");
        Assert.Contains("Cancelar factura", detalle);
        Assert.DoesNotContain("Solicitar cancelación", detalle); // el administrador no solicita, cancela

        var sinMotivo = await Post(admin, f.Id, "Cancelar", ("Motivo", " "));
        Assert.Contains("El motivo de la cancelación es obligatorio.", await sinMotivo.Content.TextoAsync());
        Assert.Equal(EstadoFactura.Generada, Estado(f.Id));

        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, f.Id, "Cancelar", ("Motivo", "Error al digitar el vehículo"))).StatusCode);
        Assert.Equal(EstadoFactura.Cancelada, Estado(f.Id));
        var html = await admin.TextoAsync($"/Facturas/Detalle/{f.Id}");
        Assert.Contains("Error al digitar el vehículo", html);
        Assert.Contains("cancelación directa", html);
        Assert.Contains(usuarioAdmin, html);
    }

    [Fact] // un POST directo del cajero a las acciones del administrador se rechaza
    public async Task El_cajero_no_puede_cancelar_ni_resolver_con_un_post_directo()
    {
        var f = NuevaFactura();
        var (cajero, _) = await Sesion(Rol.Cajero);

        var cancelar = await Post(cajero, f.Id, "Cancelar", ("Motivo", "Quiero cancelarla"));
        Assert.Equal(HttpStatusCode.OK, cancelar.StatusCode);
        Assert.Contains(CancelacionService.SoloAdministrador, await cancelar.Content.TextoAsync());
        Assert.Equal(EstadoFactura.Generada, Estado(f.Id));

        await Post(cajero, f.Id, "Solicitar");
        var solicitudId = Leer(db => db.SolicitudesCancelacion.Single(s => s.FacturaId == f.Id).Id);
        var aprobar = await Post(cajero, f.Id, "Aprobar", ("solicitudId", solicitudId.ToString()), ("Motivo", "Me la apruebo"));
        Assert.Contains(CancelacionService.SoloAdministrador, await aprobar.Content.TextoAsync());
        Assert.Equal(EstadoFactura.CancelacionSolicitada, Estado(f.Id));
    }

    [Fact] // el administrador solo ve los controles de aprobar cuando hay una solicitud pendiente
    public async Task El_detalle_muestra_al_administrador_los_controles_de_aprobar_y_rechazar_si_hay_solicitud()
    {
        var f = NuevaFactura();
        var (cajero, _) = await Sesion(Rol.Cajero);
        await Post(cajero, f.Id, "Solicitar");
        var (admin, _) = await Sesion(Rol.Administrador);

        var html = await admin.TextoAsync($"/Facturas/Detalle/{f.Id}");
        Assert.Contains("Aprobar y cancelar", html);
        Assert.Contains("Rechazar solicitud", html);
        Assert.Contains("Apruébela con un motivo o recházela.", html);
        Assert.DoesNotContain("Cancelar esta factura", html); // la cancelación directa no se ofrece con una solicitud pendiente
    }

    // ---------- HU-40 cierres ----------
    [Fact]
    public async Task Una_factura_de_un_cierre_enviado_no_se_puede_solicitar_ni_cancelar()
    {
        var f = NuevaFactura();
        void Poner(EstadoApertura e) => Servicio(db => { db.Aperturas.Single(a => a.Id == f.AperturaId).Estado = e; db.SaveChanges(); });
        var (cajero, _) = await Sesion(Rol.Cajero);
        var (admin, _) = await Sesion(Rol.Administrador);

        Poner(EstadoApertura.CierreEnviado);
        try
        {
            var solicitud = await Post(cajero, f.Id, "Solicitar");
            Assert.Equal(HttpStatusCode.OK, solicitud.StatusCode);
            Assert.Contains("cierre de caja pendiente de aprobación", await solicitud.Content.TextoAsync());
            var directa = await Post(admin, f.Id, "Cancelar", ("Motivo", "Motivo"));
            Assert.Contains("cierre de caja pendiente de aprobación", await directa.Content.TextoAsync());
            Assert.Equal(EstadoFactura.Generada, Estado(f.Id));
        }
        finally { Poner(EstadoApertura.Abierta); }
    }

    // ---------- Casos de borde ----------
    [Fact]
    public async Task Una_factura_cancelada_no_ofrece_mas_acciones_y_una_inexistente_da_404()
    {
        var f = NuevaFactura();
        var (admin, _) = await Sesion(Rol.Administrador);
        await Post(admin, f.Id, "Cancelar", ("Motivo", "Error"));

        var html = await admin.TextoAsync($"/Facturas/Detalle/{f.Id}");
        Assert.DoesNotContain("Cancelar esta factura", html);
        Assert.DoesNotContain("Solicitar cancelación", html);
        var otra = await Post(admin, f.Id, "Cancelar", ("Motivo", "Otra vez"));
        Assert.Contains("ya está cancelada", await otra.Content.TextoAsync());

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/Facturas/Detalle/999999")).StatusCode);
    }

    // ---------- HU-41 cancelar una factura con lavadas ya pagadas ----------
    [Fact] // CP-HU41-01 y CP-HU41-02: la casilla aparece solo con lavadas pagadas; sin marcarla se bloquea y marcándola se descuenta
    public async Task El_administrador_ve_la_casilla_si_hay_lavadas_pagadas_y_sin_marcarla_la_cancelacion_se_bloquea()
    {
        var sinPago = NuevaFactura();
        var f = NuevaFactura();
        PagarLavadorDe(f);
        var (admin, _) = await Sesion(Rol.Administrador);

        Assert.DoesNotContain("Cancelar y descontar del pago siguiente", await admin.TextoAsync($"/Facturas/Detalle/{sinPago.Id}"));
        var detalle = await admin.TextoAsync($"/Facturas/Detalle/{f.Id}");
        Assert.Contains("Cancelar y descontar del pago siguiente", detalle);
        Assert.Contains("ya pagada", detalle);

        var bloqueada = await Post(admin, f.Id, "Cancelar", ("Motivo", "Error"));
        Assert.Equal(HttpStatusCode.OK, bloqueada.StatusCode);
        Assert.Contains(CancelacionService.LavadasPagadas, await bloqueada.Content.TextoAsync());
        Assert.Equal(EstadoFactura.Generada, Estado(f.Id));
        Assert.Empty(DescuentosDe(f));

        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, f.Id, "Cancelar", ("Motivo", "Error"), ("DescontarPagadas", "true"))).StatusCode);
        Assert.Equal(EstadoFactura.Cancelada, Estado(f.Id));
        var d = Assert.Single(DescuentosDe(f));
        Assert.Equal((100m, EstadoAjuste.Pendiente), (d.Monto, d.Estado));
    }

    [Fact] // CP-HU41-03: la casilla está al solicitar (cajero) y llega precargada al administrador, que decide al aprobar
    public async Task El_cajero_marca_la_casilla_al_solicitar_y_llega_precargada_al_administrador()
    {
        var f = NuevaFactura();
        PagarLavadorDe(f);
        var (cajero, _) = await Sesion(Rol.Cajero);
        Assert.Contains("Cancelar y descontar del pago siguiente", await cajero.TextoAsync($"/Facturas/Detalle/{f.Id}"));

        var bloqueada = await Post(cajero, f.Id, "Solicitar");
        Assert.Contains(CancelacionService.LavadasPagadas, await bloqueada.Content.TextoAsync());
        Assert.Equal(EstadoFactura.Generada, Estado(f.Id));

        Assert.Equal(HttpStatusCode.Redirect, (await Post(cajero, f.Id, "Solicitar", ("DescontarPagadas", "true"))).StatusCode);
        Assert.Equal(EstadoFactura.CancelacionSolicitada, Estado(f.Id));

        var (admin, _) = await Sesion(Rol.Administrador);
        var detalle = await admin.TextoAsync($"/Facturas/Detalle/{f.Id}");
        Assert.Matches("name=\"DescontarPagadas\" value=\"true\" checked", detalle); // precargada con lo que marcó el cajero

        var solicitudId = Leer(db => db.SolicitudesCancelacion.Single(s => s.FacturaId == f.Id && s.Estado == EstadoSolicitud.Pendiente).Id);
        var aprobada = await Post(admin, f.Id, "Aprobar", ("solicitudId", solicitudId.ToString()), ("Motivo", "Error"), ("DescontarPagadas", "true"));
        Assert.Equal(HttpStatusCode.Redirect, aprobada.StatusCode);
        Assert.Equal(EstadoFactura.Cancelada, Estado(f.Id));
        Assert.Single(DescuentosDe(f));
    }
}
