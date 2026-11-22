namespace CarwashGarcia.Tests;

/// <summary>
/// Con SQL Server la aplicación usa una estrategia de reintentos (para los fallos transitorios de Azure SQL) y esa estrategia
/// no permite abrir transacciones a mano: hay que hacerlo con BaseDatos.EnTransaccionAsync. SQLite no tiene esa restricción,
/// así que un servicio que abra su propia transacción pasa todas las pruebas locales y falla en SQL Server (le pasó a EP-07).
/// Esta prueba cierra ese hueco revisando el código fuente.
/// </summary>
public class TransaccionesTests
{
    private static string RaizDelRepositorio()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CarwashGarcia.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio (CarwashGarcia.slnx).");
    }

    [Fact]
    public void Ningun_archivo_de_la_aplicacion_abre_transacciones_a_mano_fuera_del_ayudante()
    {
        var web = Path.Combine(RaizDelRepositorio(), "src", "CarwashGarcia.Web");
        var archivos = Directory.EnumerateFiles(web, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}")
                     && Path.GetFileName(f) != "BaseDatos.cs") // el ayudante es el único que puede abrirlas
            .ToList();
        Assert.True(archivos.Count > 10, "La búsqueda no encontró los archivos de la aplicación; revise la ruta.");

        var infractores = archivos.Where(f => File.ReadAllText(f).Contains("Database.BeginTransaction", StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(web, f)).ToList();
        Assert.True(infractores.Count == 0,
            "Estos archivos abren una transacción con db.Database.BeginTransaction*; use db.EnTransaccionAsync (BaseDatos.cs) para que " +
            "funcione con la estrategia de reintentos de SQL Server: " + string.Join(", ", infractores));
    }
}
