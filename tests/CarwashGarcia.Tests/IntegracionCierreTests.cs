using System.Net;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>EP-07 sobre la aplicación completa: permisos por URL y el flujo del cierre en cada pantalla.</summary>
public class IntegracionCierreTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _app;
    private int _apertura;

    public IntegracionCierreTests(AppFactory app)
    {
        _app = app;
        // La base se comparte entre las pruebas de la clase: cada una parte de cero cierres pendientes y una apertura nueva.
        Servicio(db =>
        {
            foreach (var a in db.Aperturas.Where(a => a.Estado != EstadoApertura.Cerrada)) a.Estado = EstadoApertura.Cerrada;
            foreach (var c in db.Cierres.Where(c => c.Estado == EstadoCierre.Pendiente)) c.Estado = EstadoCierre.Rechazado;
            foreach (var c in db.Cierres.Where(c => c.Estado == EstadoCierre.Aprobado)) c.FechaResolucionUtc = c.FechaResolucionUtc!.Value.AddYears(-1);
            foreach (var s in db.SolicitudesCancelacion.Where(s => s.Estado == EstadoSolicitud.Pendiente)) s.Estado = EstadoSolicitud.Rechazada;
            db.SaveChanges();
        });
        _apertura = NuevaApertura(1000m);
    }

    private void Servicio(Action<AppDbContext> accion) => _app.Servicio(sp => { accion(sp.GetRequiredService<AppDbContext>()); return 0; });
    private T Leer<T>(Func<AppDbContext, T> f) => _app.Servicio(sp => f(sp.GetRequiredService<AppDbContext>()));

    private int NuevaApertura(decimal fondo)
    {
        var a = new AperturaCaja { FechaUtc = _app.Reloj.Ahora.UtcDateTime, Usuario = "semilla", FondoInicial = fondo };
        Servicio(db => { db.Aperturas.Add(a); db.SaveChanges(); });
        return a.Id;
    }

    private async Task<HttpClient> Sesion(Rol rol)
    {
        var usuario = "u" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);
        return c;
    }

    /// <summary>Factura solo de un producto cuyo precio es el total pedido (sin ITBIS), por el servicio de facturación.</summary>
    private Factura Facturar(decimal total, MetodoPago metodo = MetodoPago.Efectivo) => _app.Servicio(sp =>
    {
        var producto = new Producto { Nombre = "P" + Guid.NewGuid().ToString("N")[..10], Precio = total, Existencias = 50 };
        var db = sp.GetRequiredService<AppDbContext>();
        db.Productos.Add(producto);
        db.SaveChanges();
        var (r, id) = sp.GetRequiredService<FacturaService>()
            .GenerarAsync(new BorradorFactura(null, false, metodo, null, [], [new ProductoFila { ProductoId = producto.Id, Cantidad = 1 }]), "cajero-semilla", "Cajero Semilla", Rol.Cajero)
            .GetAwaiter().GetResult();
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return db.Facturas.AsNoTracking().Single(f => f.Id == id);
    });

    private static Task<HttpResponseMessage> Post(HttpClient c, int aperturaId, string handler, params (string, string)[] campos) =>
        Http.PostAsync(c, $"/Cierre/Detalle/{aperturaId}", $"/Cierre/Detalle/{aperturaId}?handler={handler}", campos);

    private CierreCaja Ultimo(int aperturaId) => Leer(db => db.Cierres.AsNoTracking().Where(c => c.AperturaId == aperturaId).OrderByDescending(c => c.Id).First());

    private async Task<CierreCaja> Enviado(HttpClient cajero, int aperturaId, string conteo, string comentario = "")
    {
        var r = await Post(cajero, aperturaId, "Enviar", ("Conteo", conteo), ("Comentario", comentario));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        return Ultimo(aperturaId);
    }

    // ---------- Permisos y módulo separado (HU-43 criterio 1) ----------
    [Fact]
    public async Task Cajero_y_administrador_ven_el_cierre_de_caja_como_modulo_separado_de_facturar()
    {
        foreach (var (rol, portal) in new[] { (Rol.Cajero, "/Portal/Cajero"), (Rol.Administrador, "/Portal/Administrador") })
        {
            var c = await Sesion(rol);
            var menu = await c.TextoAsync(portal);
            Assert.Contains("Cierre de caja", menu);
            Assert.Contains("Facturar", menu); // son dos opciones distintas
            var pagina = await c.TextoAsync("/Cierre");
            Assert.Contains("Cierre de caja", pagina);
            Assert.DoesNotContain("Generar factura", pagina); // y la pantalla de cierre no es la de facturar
            Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"/Cierre/Detalle/{_apertura}")).StatusCode);
        }
    }

    [Fact]
    public async Task El_lavador_no_entra_al_cierre_y_sin_sesion_va_al_login_y_una_apertura_inexistente_da_404()
    {
        var lavador = await Sesion(Rol.Lavador);
        foreach (var url in new[] { "/Cierre", $"/Cierre/Detalle/{_apertura}" })
            Assert.StartsWith("/AccesoDenegado", (await lavador.GetAsync(url)).Ruta());
        var post = await Http.PostAsync(lavador, "/Portal/Lavador", $"/Cierre/Detalle/{_apertura}?handler=Enviar", ("Conteo", "1000"));
        Assert.StartsWith("/AccesoDenegado", post.Ruta());
        Assert.StartsWith("/Login", (await _app.NuevoCliente().GetAsync("/Cierre")).Ruta());
        Assert.Equal(HttpStatusCode.NotFound, ((await (await Sesion(Rol.Cajero)).GetAsync("/Cierre/Detalle/999999"))).StatusCode);
    }

    [Fact] // los botones del módulo (que incluye el mismo panel que el detalle) deben enviar a la página de detalle de la apertura
    public async Task Los_botones_del_modulo_envian_el_cierre_por_el_destino_que_traen_en_el_html()
    {
        Facturar(500m);
        var cajero = await Sesion(Rol.Cajero);
        var html = await cajero.TextoAsync("/Cierre");
        Assert.DoesNotContain("/Cierre?handler=", html); // el destino no puede ser la propia página del módulo
        var destino = System.Text.RegularExpressions.Regex.Match(html, "formaction=\"(/Cierre/Detalle/\\d+\\?handler=Enviar)\"").Groups[1].Value;
        Assert.Equal($"/Cierre/Detalle/{_apertura}?handler=Enviar", destino);
        Assert.Contains($"/Cierre/Detalle/{_apertura}?handler=Calcular", html);

        // y enviarlo por ese destino realmente envía el cierre
        var token = await Http.TokenAsync(cajero, "/Cierre");
        var r = await cajero.PostAsync(destino, new FormUrlEncodedContent([new("Conteo", "1500"), new("Comentario", ""), new("__RequestVerificationToken", token)]));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal(EstadoCierre.Pendiente, Ultimo(_apertura).Estado);
    }

    [Fact] // lo mismo para los botones de corregir, aprobar y rechazar del detalle
    public async Task Los_botones_de_corregir_aprobar_y_rechazar_apuntan_al_detalle_de_la_apertura()
    {
        Facturar(500m);
        var cajero = await Sesion(Rol.Cajero);
        await Enviado(cajero, _apertura, "1500");
        var admin = await Sesion(Rol.Administrador);
        var html = await admin.TextoAsync($"/Cierre/Detalle/{_apertura}");
        foreach (var handler in new[] { "Corregir", "Aprobar", "Rechazar" })
            Assert.Contains($"formaction=\"/Cierre/Detalle/{_apertura}?handler={handler}\"", html);
    }

    // ---------- HU-43 resumen ----------
    [Fact]
    public async Task El_modulo_muestra_los_totales_la_diferencia_y_el_efectivo_esperado()
    {
        Facturar(300m); Facturar(150m); Facturar(708m, MetodoPago.Tarjeta); Facturar(250m, MetodoPago.Transferencia);
        var cajero = await Sesion(Rol.Cajero);
        var html = await cajero.TextoAsync("/Cierre");
        Assert.Contains($"Apertura n.º {_apertura}", html);
        foreach (var texto in new[] { "RD$450.00", "RD$708.00", "RD$250.00", "RD$1,408.00", "RD$1,450.00", "RD$1,000.00" })
            Assert.Contains(texto, html);
        Assert.Contains("Efectivo esperado", html);
        Assert.DoesNotContain("pagos a lavadores", html); // el cierre no muestra ni descuenta pagos a lavadores
    }

    // ---------- HU-44 conteo y diferencia ----------
    [Theory]
    [InlineData("1500.00", "RD$0.00", "sin diferencia")]
    [InlineData("1500.01", "RD$0.01", "sobrante")]
    [InlineData("1499.99", "-RD$0.01", "faltante")]
    [InlineData("1400.00", "-RD$100.00", "faltante")]
    public async Task Calcular_muestra_la_diferencia_sin_enviar_nada(string conteo, string diferencia, string tipo)
    {
        Facturar(500m); Facturar(300m, MetodoPago.Tarjeta);
        var cajero = await Sesion(Rol.Cajero);
        var r = await Post(cajero, _apertura, "Calcular", ("Conteo", conteo), ("Comentario", ""));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var html = await r.Content.TextoAsync();
        Assert.Contains("Diferencia:", html);
        Assert.Contains($"{diferencia}</strong> ({tipo})", html); // el monto va en negrita dentro de la frase
        Assert.Equal(0, Leer(db => db.Cierres.Count(c => c.AperturaId == _apertura)));
    }

    [Fact]
    public async Task Enviar_con_diferencia_sin_comentario_pide_el_comentario_y_no_envia()
    {
        Facturar(500m);
        var cajero = await Sesion(Rol.Cajero);
        var r = await Post(cajero, _apertura, "Enviar", ("Conteo", "1499.99"), ("Comentario", ""));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var html = await r.Content.TextoAsync();
        Assert.Contains("escriba un comentario que la explique", html);
        Assert.Contains("value=\"1499.99\"", html); // conserva lo escrito
        Assert.Equal(0, Leer(db => db.Cierres.Count(c => c.AperturaId == _apertura)));
        Assert.Equal(EstadoApertura.Abierta, Leer(db => db.Aperturas.Single(a => a.Id == _apertura).Estado));
    }

    // ---------- HU-45 enviar ----------
    [Fact]
    public async Task El_cajero_envia_el_cierre_y_queda_pendiente_en_la_bandeja_del_administrador()
    {
        Facturar(500m);
        var cajero = await Sesion(Rol.Cajero);
        var c = await Enviado(cajero, _apertura, "1450", "Faltan 50");

        var html = await cajero.TextoAsync($"/Cierre/Detalle/{_apertura}");
        Assert.Contains("Cierre enviado. Queda pendiente de aprobación", html);
        Assert.Contains("Pendiente de aprobación", html);
        Assert.Contains("-RD$50.00", html);
        Assert.Contains("Faltan 50", html);
        Assert.DoesNotContain("Enviar cierre", html); // ya no se ofrece enviarlo otra vez
        Assert.DoesNotContain("Aprobar cierre", html); // y el cajero no lo aprueba

        var admin = await Sesion(Rol.Administrador);
        var bandeja = await admin.TextoAsync("/Solicitudes");
        Assert.Contains($"n.º {_apertura}", bandeja);
        Assert.Contains("RD$500.00", bandeja);
        Assert.Contains("-RD$50.00", bandeja);
        Assert.Contains("Pendiente de aprobación", bandeja);
        Assert.DoesNotContain("Atrasado", bandeja);
        Assert.Matches(@"Cierres <b>[1-9]\d*</b>", await admin.TextoAsync("/Portal/Administrador")); // DSH-05 del dashboard
        Assert.Equal(EstadoApertura.CierreEnviado, Leer(db => db.Aperturas.Single(a => a.Id == _apertura).Estado));
        Assert.Equal(c.Id, Leer(db => db.Cierres.Single(x => x.Id == c.Id).Id));
    }

    [Fact] // CL-13
    public async Task No_se_envia_el_cierre_con_una_cancelacion_pendiente()
    {
        var f = Facturar(500m);
        var cajero = await Sesion(Rol.Cajero);
        _app.Servicio(sp => sp.GetRequiredService<CancelacionService>().SolicitarAsync(f.Id, "cajero1", Rol.Cajero).GetAwaiter().GetResult().Ok);
        var r = await Post(cajero, _apertura, "Enviar", ("Conteo", "1500"), ("Comentario", ""));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("solicitudes de cancelación pendientes", await r.Content.TextoAsync());
        Assert.Equal(0, Leer(db => db.Cierres.Count(c => c.AperturaId == _apertura)));
    }

    // ---------- HU-46 corregir ----------
    [Fact]
    public async Task El_cajero_corrige_fondo_conteo_y_comentario_y_la_diferencia_se_recalcula()
    {
        Facturar(500m);
        var cajero = await Sesion(Rol.Cajero);
        var c = await Enviado(cajero, _apertura, "1450", "Faltan 50");

        var html = await cajero.TextoAsync($"/Cierre/Detalle/{_apertura}");
        Assert.Contains("name=\"Fondo\"", html); // se editan los datos del cajero...
        Assert.Contains("name=\"Conteo\"", html);
        Assert.Contains("name=\"Comentario\"", html);
        Assert.DoesNotContain("name=\"TotalEfectivo\"", html); // ...y los totales no son editables

        var r = await Post(cajero, _apertura, "Corregir", ("cierreId", c.Id.ToString()), ("Fondo", "1000"), ("Conteo", "1480"), ("Comentario", "Faltan 20"));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        var corregido = Ultimo(_apertura);
        Assert.Equal((-20m, "Faltan 20"), (corregido.Diferencia, corregido.Comentario));
        var despues = await cajero.TextoAsync($"/Cierre/Detalle/{_apertura}");
        Assert.Contains("Corrección guardada", despues);
        Assert.Contains("-RD$20.00", despues);

        var error = await Post(cajero, _apertura, "Corregir", ("cierreId", c.Id.ToString()), ("Fondo", "1000"), ("Conteo", "1450"), ("Comentario", ""));
        Assert.Contains("escriba un comentario", await error.Content.TextoAsync());
    }

    // ---------- HU-47 aprobar ----------
    [Fact]
    public async Task El_administrador_aprueba_desde_el_detalle_y_el_cierre_queda_definitivo()
    {
        var f = Facturar(500m);
        var cajero = await Sesion(Rol.Cajero);
        var c = await Enviado(cajero, _apertura, "1500");
        var admin = await Sesion(Rol.Administrador);

        var detalle = await admin.TextoAsync($"/Cierre/Detalle/{_apertura}");
        Assert.Contains("Aprobar cierre", detalle);
        Assert.Contains("Rechazar cierre", detalle);

        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, _apertura, "Aprobar", ("cierreId", c.Id.ToString()))).StatusCode);
        Assert.Equal(EstadoCierre.Aprobado, Ultimo(_apertura).Estado);
        var html = await admin.TextoAsync($"/Cierre/Detalle/{_apertura}");
        Assert.Contains("Cierre aprobado: es definitivo.", html);
        Assert.Contains("Aprobado por", html);
        Assert.DoesNotContain("Guardar corrección", html); // un cierre aprobado no ofrece corrección
        Assert.DoesNotContain("Aprobar cierre", html);

        // sus facturas ya no se pueden cancelar (QA CP-HU47-01)
        var cancelar = await Http.PostAsync(admin, $"/Facturas/Detalle/{f.Id}", $"/Facturas/Detalle/{f.Id}?handler=Cancelar", ("Motivo", "Intento"));
        Assert.Contains("La factura pertenece a un cierre de caja ya aprobado y no se puede cancelar.", await cancelar.Content.TextoAsync());
    }

    [Fact]
    public async Task El_cajero_no_puede_aprobar_ni_rechazar_con_un_post_directo()
    {
        Facturar(500m);
        var cajero = await Sesion(Rol.Cajero);
        var c = await Enviado(cajero, _apertura, "1500");
        foreach (var handler in new[] { "Aprobar", "Rechazar" })
        {
            var r = await Post(cajero, _apertura, handler, ("cierreId", c.Id.ToString()), ("Motivo", "Quiero"));
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.Contains(CierreService.SoloAdministrador, await r.Content.TextoAsync());
        }
        Assert.Equal(EstadoCierre.Pendiente, Ultimo(_apertura).Estado);
    }

    [Fact] // CL-39
    public async Task Aprobar_un_cierre_con_uno_anterior_pendiente_se_rechaza_e_indica_cual_falta()
    {
        var cajero = await Sesion(Rol.Cajero);
        await Enviado(cajero, _apertura, "1000");
        var segunda = NuevaApertura(500m);
        var c2 = await Enviado(cajero, segunda, "500");
        var admin = await Sesion(Rol.Administrador);

        var r = await Post(admin, segunda, "Aprobar", ("cierreId", c2.Id.ToString()));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var html = await r.Content.TextoAsync();
        Assert.Contains($"debe resolver el de la apertura n.º {_apertura}", html);
        Assert.Contains("pendiente de aprobación", html);
        Assert.Equal(EstadoCierre.Pendiente, Ultimo(segunda).Estado);
    }

    [Fact] // CL-15, HU-90: dos turnos del mismo día
    public async Task Los_cierres_de_dos_turnos_se_aprueban_el_mismo_dia_y_se_ven_juntos()
    {
        var cajero = await Sesion(Rol.Cajero);
        var c1 = await Enviado(cajero, _apertura, "1000");
        var detalle = await cajero.TextoAsync($"/Cierre/Detalle/{_apertura}");
        Assert.Contains("Abrir el siguiente turno", detalle); // no hay caja abierta
        var caja = await cajero.TextoAsync("/Caja");
        Assert.Contains("RD$1,000.00", caja); // lo contado en el turno anterior, como referencia
        Assert.Contains("Se abrirá el <strong>Turno ", caja);

        var segunda = NuevaApertura(500m);
        Assert.DoesNotContain("Abrir el siguiente turno", await cajero.TextoAsync($"/Cierre/Detalle/{_apertura}")); // ya está abierto
        var c2 = await Enviado(cajero, segunda, "500");
        var admin = await Sesion(Rol.Administrador);

        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, _apertura, "Aprobar", ("cierreId", c1.Id.ToString()))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, segunda, "Aprobar", ("cierreId", c2.Id.ToString()))).StatusCode);
        Assert.Equal(EstadoCierre.Aprobado, Ultimo(segunda).Estado);

        var html = await admin.TextoAsync("/Cierre");
        Assert.Contains("Total del día", html);
        Assert.Contains("Turno ", html);
    }

    [Fact] // HU-47 criterio 5 y HU-49: la bandeja no tiene aprobación masiva
    public async Task La_bandeja_no_ofrece_seleccion_ni_aprobacion_masiva_y_marca_los_atrasados()
    {
        var cajero = await Sesion(Rol.Cajero);
        await Enviado(cajero, _apertura, "1000");
        var segunda = NuevaApertura(500m);
        await Enviado(cajero, segunda, "500");
        var admin = await Sesion(Rol.Administrador);

        var html = await admin.GetStringAsync("/Solicitudes");
        Assert.DoesNotContain("type=\"checkbox\"", html);                  // no se pueden seleccionar varios
        Assert.DoesNotContain("handler=Aprobar", html);                    // ni hay un botón de aprobar en la lista
        Assert.DoesNotContain("Aprobar todos", html);
        // una fila "Revisar" por cierre pendiente (la sección de cancelaciones no tiene filas)
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(html, ">Revisar<").Count);
        Assert.DoesNotContain("Atrasado", html);

        _app.Reloj.Avanzar(TimeSpan.FromHours(24) + TimeSpan.FromMinutes(1)); // HU-49: más de 24 horas
        admin = await Sesion(Rol.Administrador); // la sesión del administrador expira a los 30 minutos (HU-08)
        var tarde = await admin.TextoAsync("/Solicitudes");
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(tarde, "Atrasado").Count);
    }

    // ---------- HU-48 rechazar y rehacer ----------
    [Fact]
    public async Task El_administrador_rechaza_el_cierre_y_el_cajero_lo_rehace_el_mismo_dia()
    {
        var f = Facturar(500m);
        var cajero = await Sesion(Rol.Cajero);
        var c = await Enviado(cajero, _apertura, "1500");
        var admin = await Sesion(Rol.Administrador);

        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, _apertura, "Rechazar", ("cierreId", c.Id.ToString()), ("Motivo", "Falta revisar el conteo"))).StatusCode);
        Assert.Equal(EstadoCierre.Rechazado, Ultimo(_apertura).Estado);

        var html = await cajero.TextoAsync($"/Cierre/Detalle/{_apertura}");
        Assert.Contains("Cierre rechazado: rehágalo", html);
        Assert.Contains("Cierre rechazado por", html);
        Assert.Contains("Falta revisar el conteo", html);
        Assert.Contains("Enviar cierre", html); // el cajero puede rehacerlo
        Assert.Contains("Cierres de hoy por rehacer", await cajero.TextoAsync("/Cierre"));             // y el módulo lo advierte
        Assert.Contains("Rechazado", await cajero.TextoAsync("/Cierre"));                              // se conserva consultable

        // la factura quedó libre para cancelarse (QA CP-HU48-01)
        var cancelar = await Http.PostAsync(admin, $"/Facturas/Detalle/{f.Id}", $"/Facturas/Detalle/{f.Id}?handler=Cancelar", ("Motivo", "Liberada"));
        Assert.Equal(HttpStatusCode.Redirect, cancelar.StatusCode);

        var rehecho = await Enviado(cajero, _apertura, "1000"); // sin la factura cancelada: esperado = fondo 1000
        Assert.Equal((EstadoCierre.Pendiente, 0m), (rehecho.Estado, rehecho.TotalGeneral));
    }

    // ---------- HU-50 advertencias ----------
    [Fact]
    public async Task El_modulo_advierte_de_aperturas_con_dias_sin_cierre_y_no_advierte_si_todo_esta_al_dia()
    {
        var cajero = await Sesion(Rol.Cajero);
        Assert.DoesNotContain("Cierres pendientes de días anteriores", await cajero.TextoAsync("/Cierre"));

        _app.Reloj.Avanzar(TimeSpan.FromDays(2));
        var html = await cajero.TextoAsync("/Cierre");
        Assert.Contains("Cierres pendientes de días anteriores", html);
        Assert.Contains($"apertura n.º {_apertura} se abrió el", html);
        Assert.Contains("todos esos días", html);
    }

    [Fact]
    public async Task Sin_caja_abierta_el_modulo_lo_dice_y_enlaza_a_Caja()
    {
        Servicio(db => { db.Aperturas.Single(a => a.Id == _apertura).Estado = EstadoApertura.Cerrada; db.SaveChanges(); });
        var cajero = await Sesion(Rol.Cajero);
        var html = await cajero.TextoAsync("/Cierre");
        Assert.Contains("No hay una caja abierta", html);
        Assert.Contains("Ir a Caja", html);
    }
}
