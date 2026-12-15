using System.Net;
using System.Text.RegularExpressions;
using CarwashGarcia.Web.Domain;

namespace CarwashGarcia.Tests;

/// <summary>
/// SCRUM-805 · RNF-32 (CP-HU78-02): el portal funciona sin internet. Las páginas no piden scripts, hojas de estilo ni
/// fuentes a otros dominios, y Tailwind y las fuentes (Inter y Material Symbols) se sirven desde el propio servidor.
/// </summary>
public class IntegracionRecursosLocalesTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _app;
    public IntegracionRecursosLocalesTests(AppFactory app) => _app = app;

    // src o href de <script> y <link> que apuntan a otro dominio (http://, https:// o //host).
    private static readonly Regex RecursoExterno =
        new(@"<(script|link)\b[^>]*\b(src|href)\s*=\s*[""']?(https?:)?//", RegexOptions.IgnoreCase);

    private async Task<HttpClient> Sesion(Rol rol)
    {
        var usuario = "r" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);
        return c;
    }

    private static void SinRecursosExternos(string html, string pagina)
    {
        var externos = RecursoExterno.Matches(html).Select(m => m.Value).ToList();
        Assert.True(externos.Count == 0, $"{pagina} pide recursos a otro dominio: {string.Join(" | ", externos)}");
        Assert.DoesNotContain("cdn.tailwindcss.com", html);
        Assert.DoesNotContain("fonts.googleapis.com", html);
        Assert.DoesNotContain("text/tailwindcss", html);
        Assert.Matches(new Regex(@"<link rel=""stylesheet"" href=""/css/tailwind\.css\?v="), html);
        Assert.Matches(new Regex(@"<link rel=""stylesheet"" href=""/css/fuentes\.css\?v="), html);
    }

    [Fact]
    public async Task El_inicio_de_sesion_no_pide_recursos_a_otros_dominios() =>
        SinRecursosExternos(await _app.NuevoCliente().TextoAsync("/Login"), "/Login");

    [Theory]
    [InlineData(Rol.Administrador, "/Portal/Administrador")]
    [InlineData(Rol.Cajero, "/Portal/Cajero")]
    [InlineData(Rol.Lavador, "/Portal/Lavador")]
    public async Task Las_pantallas_con_sesion_no_piden_recursos_a_otros_dominios(Rol rol, string inicio) =>
        SinRecursosExternos(await (await Sesion(rol)).TextoAsync(inicio), inicio);

    [Fact]
    public async Task Tailwind_compilado_se_sirve_desde_el_propio_servidor()
    {
        var r = await _app.NuevoCliente().GetAsync("/css/tailwind.css");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var css = await r.Content.ReadAsStringAsync();
        // Capa components de Estilos/tailwind.css y utilidades del tema (Estilos/tema-tailwind.json).
        Assert.Contains(".cg-card{", css);
        Assert.Contains(".cg-btn-primary{", css);
        Assert.Contains(".bg-primary{", css);
        Assert.Contains("rgb(var(--c-primary)", css); // los colores siguen las variables de tema.css (claro y oscuro)
        Assert.DoesNotContain("@apply", css);
        Assert.DoesNotContain("@tailwind", css);
    }

    [Fact]
    public async Task Las_fuentes_se_sirven_desde_el_propio_servidor()
    {
        var c = _app.NuevoCliente();
        var css = await c.TextoAsync("/css/fuentes.css");
        Assert.Contains("font-family: 'Inter'", css);
        Assert.Contains("font-family: 'Material Symbols Outlined'", css);
        Assert.DoesNotMatch(new Regex(@"url\(\s*['""]?(https?:)?//"), css);

        var archivos = Regex.Matches(css, @"url\('\.\./(lib/fuentes/[^']+\.woff2)'\)").Select(m => "/" + m.Groups[1].Value).ToList();
        Assert.Equal(3, archivos.Count); // Inter latin y latin-ext, Material Symbols Outlined
        foreach (var archivo in archivos)
        {
            var r = await c.GetAsync(archivo);
            Assert.True(r.StatusCode == HttpStatusCode.OK, $"{archivo}: {r.StatusCode}");
            Assert.Equal("font/woff2", r.Content.Headers.ContentType?.MediaType);
        }
    }
}
