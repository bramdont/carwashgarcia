using System.Net;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>EP-04 sobre la aplicación completa: permisos por URL y apertura de caja desde la pantalla.</summary>
public class IntegracionCajaTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _app;
    public IntegracionCajaTests(AppFactory app)
    {
        _app = app;
        // La apertura vigente es global: cada prueba parte con la caja cerrada.
        _app.Servicio(sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            db.Aperturas.RemoveRange(db.Aperturas);
            db.SaveChanges();
            return 0;
        });
    }

    private async Task<HttpClient> Sesion(Rol rol)
    {
        var usuario = "u" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);
        return c;
    }

    private List<AperturaCaja> Aperturas() => _app.Servicio(sp => sp.GetRequiredService<AppDbContext>().Aperturas.AsNoTracking().ToList());

    private static Task<HttpResponseMessage> Abrir(HttpClient c, string fondo) =>
        Http.PostAsync(c, "/Caja", "/Caja", ("Fondo", fondo));

    // ---------- Permisos por URL ----------
    [Fact]
    public async Task Cajero_y_administrador_entran_a_caja_y_la_ven_en_el_menu()
    {
        foreach (var (rol, portal) in new[] { (Rol.Cajero, "/Portal/Cajero"), (Rol.Administrador, "/Portal/Administrador") })
        {
            var c = await Sesion(rol);
            Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/Caja")).StatusCode);
            Assert.Contains("Caja", await c.TextoAsync(portal));
        }
    }

    [Fact]
    public async Task El_lavador_no_entra_a_caja_y_sin_sesion_va_al_login()
    {
        var lavador = await Sesion(Rol.Lavador);
        Assert.StartsWith("/AccesoDenegado", (await lavador.GetAsync("/Caja")).Ruta());
        var post = await Http.PostAsync(lavador, "/Portal/Lavador", "/Caja", ("Fondo", "100"));
        Assert.StartsWith("/AccesoDenegado", post.Ruta());
        Assert.Empty(Aperturas());
        Assert.StartsWith("/Login", (await _app.NuevoCliente().GetAsync("/Caja")).Ruta());
        Assert.DoesNotContain("lock_open", await lavador.TextoAsync("/Portal/Lavador")); // sin opción de caja en su menú
    }

    // ---------- HU-24 ----------
    [Fact]
    public async Task El_cajero_abre_la_caja_y_la_pantalla_muestra_quien_cuando_y_con_cuanto()
    {
        var cajero = await Sesion(Rol.Cajero);
        var cerrada = await cajero.TextoAsync("/Caja");
        Assert.Contains("La caja está cerrada", cerrada);
        Assert.Contains("Abrir caja", cerrada);

        var r = await Abrir(cajero, "500,50");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        var abierta = await cajero.TextoAsync("/Caja");
        Assert.Contains("Caja abierta. Ya se puede facturar.", abierta);
        Assert.Contains("RD$ 500.50", abierta);
        Assert.DoesNotContain("Abrir caja", abierta); // ya no se ofrece abrir otra

        var a = Assert.Single(Aperturas());
        Assert.Equal((500.50m, EstadoApertura.Abierta), (a.FondoInicial, a.Estado));
        Assert.Equal(_app.Reloj.Ahora.UtcDateTime, a.FechaUtc);
    }

    [Fact]
    public async Task El_administrador_tambien_puede_abrir_la_caja()
    {
        var admin = await Sesion(Rol.Administrador);
        Assert.Equal(HttpStatusCode.Redirect, (await Abrir(admin, "0")).StatusCode);
        Assert.Equal(0m, Assert.Single(Aperturas()).FondoInicial);
    }

    [Fact] // CL-35
    public async Task Abrir_otra_caja_mientras_hay_una_abierta_se_rechaza_en_pantalla()
    {
        var cajero = await Sesion(Rol.Cajero);
        await Abrir(cajero, "100");
        var otro = await Sesion(Rol.Administrador);
        // Su pantalla ya no trae el formulario, pero un POST directo igual se rechaza y se explica por qué.
        var r = await Abrir(otro, "999");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var html = await r.Content.TextoAsync();
        Assert.Contains("Ya hay una caja abierta por", html);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(html, "Ya hay una caja abierta por")); // un solo aviso
        Assert.Equal(100m, Assert.Single(Aperturas()).FondoInicial);
    }

    [Fact]
    public async Task Un_fondo_invalido_muestra_el_error_y_conserva_lo_escrito()
    {
        var cajero = await Sesion(Rol.Cajero);
        var r = await Abrir(cajero, "abc");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var html = await r.Content.TextoAsync();
        Assert.Contains("Escriba el fondo inicial en RD$", html);
        Assert.Contains("value=\"abc\"", html);
        Assert.Empty(Aperturas());
    }

    // ---------- HU-25: estado visible en los paneles ----------
    [Fact]
    public async Task Los_paneles_avisan_que_hay_que_abrir_la_caja_y_luego_muestran_la_apertura()
    {
        var cajero = await Sesion(Rol.Cajero);
        var admin = await Sesion(Rol.Administrador);
        Assert.Contains(CajaService.CajaCerrada, await cajero.TextoAsync("/Portal/Cajero"));
        // En el Panel de administración el estado de la caja es la tarjeta DSH-03 del dashboard (HU-80).
        Assert.Contains("Caja sin abrir", await admin.TextoAsync("/Portal/Administrador"));

        await Abrir(cajero, "300");
        var html = await cajero.TextoAsync("/Portal/Cajero");
        Assert.DoesNotContain(CajaService.CajaCerrada, html);
        Assert.Contains("Caja abierta", html);
        Assert.Contains("fondo inicial RD$ 300.00", html);
        var panel = await admin.TextoAsync("/Portal/Administrador"); // el administrador ve la misma apertura
        Assert.DoesNotContain("Caja sin abrir", panel);
        Assert.Contains("fondo <b>RD$300.00</b>", panel);
    }

    [Fact]
    public async Task Con_el_cierre_enviado_los_paneles_vuelven_a_pedir_abrir_la_caja()
    {
        var cajero = await Sesion(Rol.Cajero);
        await Abrir(cajero, "300");
        _app.Servicio(sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            db.Aperturas.Single().Estado = EstadoApertura.CierreEnviado; // lo hará EP-07
            db.SaveChanges();
            return 0;
        });
        Assert.Contains(CajaService.CajaCerrada, await cajero.TextoAsync("/Portal/Cajero"));
        Assert.Equal(HttpStatusCode.Redirect, (await Abrir(cajero, "50")).StatusCode); // y se puede abrir la siguiente
        Assert.Equal(2, Aperturas().Count);
    }
}
