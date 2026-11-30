using System.Text.RegularExpressions;

namespace CarwashGarcia.Tests;

/// <summary>
/// Bugs de QA del dashboard (EP-13). Vigilan los archivos estáticos que el navegador interpreta; el comportamiento visual se
/// comprobó en el navegador (ver los tickets).
/// </summary>
public class BugsQaDashboardTests
{
    private static string Web(string ruta) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "CarwashGarcia.Web", "wwwroot", ruta));

    /// <summary>SCRUM-808 (HU-85 CA-5): la tabla compacta se decide por el ancho de la tarjeta, no del cuerpo.</summary>
    [Fact]
    public void Scrum808_TablaDeCierresSeCompactaPorElAnchoDeLaTarjeta()
    {
        var css = Web(Path.Combine("css", "dashboard.css"));

        Assert.Matches(@"\.cg-c-cierres\s*\{\s*container-type:\s*inline-size;", css);
        Assert.DoesNotMatch(@"\.cg-cierres\s*\{[^}]*container-type", css);
        // El borde de 1 px por lado no cuenta: tarjeta de menos de 520 px = contenido de hasta 517 px.
        Assert.Contains("@container (max-width: 517px)", css);
        Assert.Contains("@container (max-width: 417px)", css);
    }

    /// <summary>SCRUM-806 (HU-82) y SCRUM-807 (HU-84): los tooltips no llevan dos puntos entre la etiqueta y el monto.</summary>
    [Fact]
    public void Scrum806y807_TooltipsSinDosPuntos()
    {
        var js = Web(Path.Combine("js", "dashboard-graficos.js"));

        Assert.DoesNotContain("'Total: '", js);
        Assert.DoesNotContain("generado: ", js);
        Assert.DoesNotMatch(@"\+\s*': '\s*\+", js);
        Assert.Contains("'Total ' + base.monto(", js);
        Assert.Contains("'Valor de pago generado ' + base.monto(", js);
    }
}
