using System.Text.RegularExpressions;

namespace CarwashGarcia.Tests;

/// <summary>
/// HU-86 CA-6 (RNF-31): el texto del dashboard tiene contraste de al menos 4.5:1 (WCAG 2.1 AA) en los dos modos. La medición
/// completa se hizo en el navegador sobre cada texto visible (ver SCRUM-710); esta prueba vigila los pares de colores que usa el
/// dashboard, calculados desde las paletas de wwwroot/css/tema.css, para que un cambio de paleta no los rompa sin aviso.
/// </summary>
public class ContrasteDashboardTests
{
    private const double Minimo = 4.5;

    private static string Web(string ruta) =>
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "CarwashGarcia.Web", "wwwroot", ruta);

    private static Dictionary<string, (double R, double G, double B)> Paleta(bool oscuro)
    {
        var css = File.ReadAllText(Web(Path.Combine("css", "tema.css")));
        var inicio = css.IndexOf(oscuro ? ":root.dark {" : ":root {", StringComparison.Ordinal);
        Assert.True(inicio >= 0);
        var bloque = css[inicio..css.IndexOf('}', inicio)];
        return Regex.Matches(bloque, @"--c-([a-z-]+):\s*(\d{1,3}) (\d{1,3}) (\d{1,3});")
            .ToDictionary(m => m.Groups[1].Value, m => (double.Parse(m.Groups[2].Value), double.Parse(m.Groups[3].Value), double.Parse(m.Groups[4].Value)));
    }

    private static double Luminancia((double R, double G, double B) c)
    {
        static double F(double v) { v /= 255; return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        return 0.2126 * F(c.R) + 0.7152 * F(c.G) + 0.0722 * F(c.B);
    }

    private static double Contraste((double, double, double) a, (double, double, double) b)
    {
        var (l1, l2) = (Luminancia(a), Luminancia(b));
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    /// <summary>Un color con opacidad <paramref name="alfa"/> sobre otro, como lo pinta el navegador.</summary>
    private static (double, double, double) Sobre((double R, double G, double B) arriba, double alfa, (double R, double G, double B) abajo) =>
        (arriba.R * alfa + abajo.R * (1 - alfa), arriba.G * alfa + abajo.G * (1 - alfa), arriba.B * alfa + abajo.B * (1 - alfa));

    [Theory] // CP-HU86-06
    [InlineData(false)]
    [InlineData(true)]
    public void CP_HU86_06_los_textos_del_dashboard_tienen_contraste_minimo_de_4_5(bool oscuro)
    {
        var p = Paleta(oscuro);
        var tarjeta = p["surface-container-low"]; // .cg-card
        var pares = new List<(string Que, double Ratio)>
        {
            ("texto principal", Contraste(p["on-surface"], tarjeta)),
            ("texto secundario y ejes", Contraste(p["on-surface-variant"], tarjeta)),
            ("faltante", Contraste(p["error"], tarjeta)),
            ("sobrante", Contraste(p["success"], tarjeta)),
            // Etiquetas de estado: texto del color sobre el mismo color al 12-14% (.cg-pill-*).
            ("Pendiente", Contraste(p["tertiary"], Sobre(p["tertiary"], 0.14, tarjeta))),
            ("Aprobado", Contraste(p["success"], Sobre(p["success"], 0.14, tarjeta))),
            ("Rechazado / Atrasado", Contraste(p["error"], Sobre(p["error"], 0.12, tarjeta))),
            // Etiqueta HOY / 7 DÍAS / 30 DÍAS / AHORA (.cg-dash-tag).
            ("etiqueta de periodo", Contraste(p["on-surface-variant"], p["surface-container"])),
        };

        var bajos = pares.Where(x => x.Ratio < Minimo).Select(x => $"{x.Que} {x.Ratio:0.00}:1").ToList();
        Assert.True(bajos.Count == 0, $"Contraste menor que {Minimo}:1 en modo {(oscuro ? "oscuro" : "claro")}: {string.Join(", ", bajos)}");
    }

    [Fact] // CP-HU86-06: la tarjeta destacada DSH-01 (solo en modo claro) con texto blanco sobre su degradado
    public void CP_HU86_06_la_tarjeta_destacada_tiene_contraste_en_todo_su_degradado()
    {
        var blanco = (255d, 255d, 255d);
        foreach (var (r, g, b) in new[] { (11d, 95d, 134d), (11d, 119d, 146d) }) // #0B5F86 y #0B7792 de dashboard.css
        {
            Assert.True(Contraste(blanco, (r, g, b)) >= Minimo);
            Assert.True(Contraste(blanco, Sobre((0, 0, 0), 0.14, (r, g, b))) >= Minimo); // etiqueta de periodo con su velo
        }
    }
}
