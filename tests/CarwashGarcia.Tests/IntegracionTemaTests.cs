using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using CarwashGarcia.Web.Domain;

namespace CarwashGarcia.Tests;

/// <summary>
/// Modo claro y modo oscuro: cada pantalla trae el botón para cambiarlo, el modo guardado se aplica antes de pintar y cada
/// color de Tailwind tiene su valor en las dos paletas.
/// </summary>
public class IntegracionTemaTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _app;

    public IntegracionTemaTests(AppFactory app) => _app = app;

    private static string Web(string ruta) =>
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "CarwashGarcia.Web", "wwwroot", ruta);

    private static string Estilos(string archivo) =>
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "CarwashGarcia.Web", "Estilos", archivo);

    [Fact]
    public async Task El_inicio_de_sesion_trae_el_boton_y_aplica_el_tema_guardado_antes_de_pintar()
    {
        var html = await _app.NuevoCliente().TextoAsync("/Login");

        Assert.Contains("data-cambiar-tema", html);
        Assert.Contains("<html class=\"dark\"", html); // por omisión, el modo oscuro de siempre
        Assert.Contains("localStorage.getItem('tema') === 'claro'", html);
        Assert.Matches(new Regex(@"/css/tema\.css\?v="), html);
        Assert.Matches(new Regex(@"/js/tema\.js\?v="), html);
        Assert.Matches(new Regex(@"/css/tailwind\.css\?v="), html);
        // El script que aplica el tema va antes de Tailwind, para que no parpadee.
        Assert.True(html.IndexOf("localStorage.getItem('tema')", StringComparison.Ordinal) < html.IndexOf("/css/tailwind.css", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(Rol.Administrador, "/Portal/Administrador")]
    [InlineData(Rol.Cajero, "/Portal/Cajero")]
    [InlineData(Rol.Lavador, "/Portal/Lavador")]
    public async Task Todas_las_pantallas_con_sesion_traen_el_boton_de_tema(Rol rol, string inicio)
    {
        var usuario = "t" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);

        var html = await c.TextoAsync(inicio);

        Assert.Contains("data-cambiar-tema", html);
        Assert.Contains("/css/tema.css", html);
    }

    [Fact]
    public async Task Los_archivos_del_tema_se_sirven()
    {
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/css/tema.css")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/js/tema.js")).StatusCode);
    }

    [Fact]
    public void Cada_color_de_tailwind_tiene_valor_en_el_modo_claro_y_en_el_oscuro()
    {
        var cfg = JsonDocument.Parse(File.ReadAllText(Estilos("tema-tailwind.json"))).RootElement;
        var colores = cfg.GetProperty("theme").GetProperty("extend").GetProperty("colors").EnumerateObject().ToList();
        Assert.NotEmpty(colores);

        var css = File.ReadAllText(Web(Path.Combine("css", "tema.css")));
        var claro = Variables(Bloque(css, ":root {"));
        var oscuro = Variables(Bloque(css, ":root.dark {"));

        foreach (var c in colores)
        {
            Assert.Equal($"rgb(var(--c-{c.Name}) / <alpha-value>)", c.Value.GetString());
            Assert.True(claro.ContainsKey(c.Name), $"Falta --c-{c.Name} en el modo claro.");
            Assert.True(oscuro.ContainsKey(c.Name), $"Falta --c-{c.Name} en el modo oscuro.");
        }
        Assert.Equal(colores.Count, claro.Count);
        Assert.Equal(colores.Count, oscuro.Count);
        // Modo oscuro «Noche de agua» (maqueta 3, azul noche); el claro «Agua clara» (maqueta 1) cambia el fondo.
        Assert.Equal("10 21 34", oscuro["background"]);
        Assert.NotEqual(oscuro["background"], claro["background"]);
    }

    private static string Bloque(string css, string inicio)
    {
        var i = css.IndexOf(inicio, StringComparison.Ordinal);
        Assert.True(i >= 0, $"No está el bloque {inicio}");
        return css[i..css.IndexOf('}', i)];
    }

    private static Dictionary<string, string> Variables(string bloque) =>
        Regex.Matches(bloque, @"--c-([a-z-]+):\s*(\d{1,3} \d{1,3} \d{1,3});")
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
}
