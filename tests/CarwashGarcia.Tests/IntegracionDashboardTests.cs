using System.Net;
using System.Text.RegularExpressions;
using CarwashGarcia.Web.Domain;

namespace CarwashGarcia.Tests;

/// <summary>EP-13: el dashboard en el Panel de administración (HU-76, HU-78): distribución, acceso por rol y consulta de datos.</summary>
public class IntegracionDashboardTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _app;
    public IntegracionDashboardTests(AppFactory app) => _app = app;

    private async Task<HttpClient> Sesion(Rol rol)
    {
        var usuario = "d" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);
        return c;
    }

    private static HttpRequestMessage Consulta(string periodo)
    {
        var m = new HttpRequestMessage(HttpMethod.Get, $"/Portal/Administrador?handler=Panel&periodo={periodo}");
        m.Headers.Add("X-Requested-With", "XMLHttpRequest");
        return m;
    }

    [Fact] // CP-HU76-01 · CA-1: las tres filas de la maqueta, en orden
    public async Task El_panel_de_administracion_muestra_el_dashboard_con_la_distribucion_de_la_maqueta()
    {
        var html = await (await Sesion(Rol.Administrador)).TextoAsync("/Portal/Administrador");

        var orden = Regex.Matches(html, "data-dsh=\"(DSH-\\d\\d)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(["DSH-01", "DSH-02", "DSH-03", "DSH-04", "DSH-05", "DSH-06", "DSH-07", "DSH-08", "DSH-10", "DSH-09"], orden);
        Assert.Contains("<h1 class=\"font-headline-lg text-headline-lg tracking-tight\">Panel de administración</h1>", html);
        Assert.Contains("aria-current=\"true\"", html); // el periodo por defecto queda marcado
        Assert.Matches("data-periodo-opcion=\"hoy\" aria-current=\"true\"", html);
        Assert.Contains(">Hoy</a>", html);
        Assert.Contains(">Últimos 7 días</a>", html);
        Assert.Contains(">Últimos 30 días</a>", html);
        Assert.Contains(">AHORA</span>", html);
        Assert.Contains(">HOY</span>", html);
        Assert.Contains("Actualizar", html);
    }

    [Theory] // CP-HU76-04 · CA-3 y CA-4: el encabezado muestra el rango y los elementos de periodo su etiqueta
    [InlineData("7d", "7 DÍAS", 6)]
    [InlineData("30d", "30 DÍAS", 29)]
    public async Task El_periodo_elegido_cambia_el_rango_y_la_etiqueta(string periodo, string etiqueta, int diasAtras)
    {
        var hoy = DateOnly.FromDateTime(_app.Reloj.Ahora.UtcDateTime.ToLocalTime());
        var html = await (await Sesion(Rol.Administrador)).TextoAsync($"/Portal/Administrador?periodo={periodo}");
        Assert.Contains($"{hoy.AddDays(-diasAtras):dd/MM/yyyy} – {hoy:dd/MM/yyyy}", html);
        Assert.Equal(5, Regex.Matches(html, $">{etiqueta}</span>").Count); // DSH-01, 02, 07, 08 y 09
        Assert.Equal(5, Regex.Matches(html, ">AHORA</span>").Count); // DSH-03 a 06 y DSH-10
    }

    [Theory] // CP-HU76-08 · CA-6 (CL-46): el cajero y el lavador no abren el dashboard
    [InlineData(Rol.Cajero)]
    [InlineData(Rol.Lavador)]
    public async Task Solo_el_administrador_abre_el_dashboard(Rol rol)
    {
        var r = await (await Sesion(rol)).GetAsync("/Portal/Administrador");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.StartsWith("/AccesoDenegado", r.Ruta());
    }

    [Theory] // CP-HU76-09 · CA-6 (RNF-29): la consulta de datos del botón Actualizar valida el rol en el servidor
    [InlineData(Rol.Cajero)]
    [InlineData(Rol.Lavador)]
    public async Task La_consulta_de_datos_rechaza_a_quien_no_es_administrador(Rol rol)
    {
        var r = await (await Sesion(rol)).SendAsync(Consulta("hoy"));
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        var cuerpo = await r.Content.ReadAsStringAsync();
        Assert.DoesNotContain("RD$", cuerpo);
        Assert.DoesNotContain("data-dsh", cuerpo);
    }

    [Fact] // CP-HU76-07 · CA-5: la consulta devuelve solo el contenido del dashboard, sin el layout ni el menú
    public async Task La_consulta_de_datos_devuelve_solo_el_contenido_del_dashboard()
    {
        var r = await (await Sesion(Rol.Administrador)).SendAsync(Consulta("30d"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var html = await r.Content.TextoAsync();
        Assert.Contains("data-dsh=\"DSH-01\"", html);
        Assert.Contains("data-periodo=\"30d\"", html);
        Assert.DoesNotContain("<html", html);
        Assert.DoesNotContain("menu-lateral", html);
        Assert.True(r.Headers.CacheControl?.NoStore);
    }

    [Fact] // CP-HU76-10 · CA-7: con el módulo de reportes (REP-01, REP-05 y REP-06), la opción del menú y el botón Ir a Reportes
    public async Task El_dashboard_ofrece_reportes_cuando_existe_el_modulo()
    {
        Assert.True(CarwashGarcia.Web.Services.CatalogoReportes.HayModulo);
        var html = await (await Sesion(Rol.Administrador)).TextoAsync("/Portal/Administrador");
        Assert.Contains("href=\"/Reportes\"", html);
        Assert.Matches("data-ir-reportes[^>]*>\\s*<span[^>]*>bar_chart</span>\\s*Ir a Reportes", html);
    }

    [Fact] // CP-HU76-13 y 14 · CA-9: el panel del administrador ya no trae los indicadores de HU-23 y HU-52; el del cajero sí el de HU-23
    public async Task El_dashboard_reemplaza_los_indicadores_del_panel_del_administrador()
    {
        var admin = await (await Sesion(Rol.Administrador)).TextoAsync("/Portal/Administrador");
        Assert.DoesNotContain("indicador-solicitudes", admin);
        Assert.DoesNotContain("registre las entradas que faltan", admin);
        Assert.Contains("href=\"/Solicitudes\"", admin); // DSH-05 abre la bandeja
        Assert.Contains("href=\"/Almacen?negativos=true\"", admin); // DSH-06 abre la lista de RF-134
        Assert.DoesNotContain("data-dsh", await (await Sesion(Rol.Cajero)).TextoAsync("/Portal/Cajero"));
    }

    [Fact] // CP-HU78-01 y 03 · CA-1 y CA-2 (RNF-32): Chart.js (MIT) se sirve desde el propio servidor, sin CDN
    public async Task La_libreria_de_graficos_se_sirve_desde_el_propio_servidor()
    {
        var c = await Sesion(Rol.Administrador);
        var html = await c.TextoAsync("/Portal/Administrador");
        Assert.Matches(new Regex(@"<script src=""/lib/chartjs/chart\.umd\.min\.js\?v="), html);
        Assert.Matches(new Regex(@"<script src=""/js/graficos\.js\?v="), html);
        Assert.DoesNotMatch(new Regex(@"<script[^>]+src=""https?://[^""]*(chart|jsdelivr|unpkg|cdnjs)", RegexOptions.IgnoreCase), html);

        var lib = await c.GetAsync("/lib/chartjs/chart.umd.min.js");
        Assert.Equal(HttpStatusCode.OK, lib.StatusCode);
        Assert.Contains("Chart.js v4", await lib.Content.ReadAsStringAsync());
        var licencia = await c.GetAsync("/lib/chartjs/LICENSE.md");
        Assert.Contains("The MIT License", await licencia.Content.ReadAsStringAsync());
    }
}
