using System.Text.RegularExpressions;

namespace CarwashGarcia.Tests;

/// <summary>HU-93 (RNF-34): toda tabla del portal debe poder leerse completa en el celular.</summary>
public class TablasTests
{
    private static readonly string Paginas =
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "CarwashGarcia.Web", "Pages");

    [Fact]
    public void Toda_tabla_visible_esta_dentro_de_un_marco_cg_tabla()
    {
        var sinMarco = new List<string>();
        foreach (var archivo in Directory.EnumerateFiles(Paginas, "*.cshtml", SearchOption.AllDirectories))
        {
            if (Path.GetFileName(archivo) is "Imprimir.cshtml" or "Recibo.cshtml" or "Estado.cshtml") continue; // lo que se imprime tiene su propio formato
            var texto = File.ReadAllText(archivo);
            foreach (Match t in Regex.Matches(texto, "<table"))
            {
                var marco = Regex.Match(texto[..t.Index], "<div class=\"([^\"]*)\">\\s*$").Groups[1].Value.Split(' ');
                if (!marco.Contains("cg-tabla") && !marco.Contains("sr-only")) sinMarco.Add($"{Path.GetFileName(Path.GetDirectoryName(archivo))}/{Path.GetFileName(archivo)}");
            }
        }
        Assert.Empty(sinMarco);
    }
}
