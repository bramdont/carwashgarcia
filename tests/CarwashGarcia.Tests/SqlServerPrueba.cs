using CarwashGarcia.Web.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>
/// SQL Server para pruebas: la variable de entorno CG_TEST_SQLSERVER trae la cadena de un servidor local o de CI
/// (por ejemplo, el contenedor mcr.microsoft.com/mssql/server:2022-latest). Las pruebas crean y borran sus propias bases.
/// Nunca se usa Azure SQL: crear bases allí tiene costo, así que esas cadenas se rechazan.
/// </summary>
public static class SqlServerPrueba
{
    public const string Variable = "CG_TEST_SQLSERVER";

    public static string? Cadena => Environment.GetEnvironmentVariable(Variable);

    public static string? MotivoOmision =>
        string.IsNullOrWhiteSpace(Cadena) ? $"Defina {Variable} con la cadena de un SQL Server de pruebas para ejecutarla."
        : Cadena.Contains("database.windows.net", StringComparison.OrdinalIgnoreCase) ? $"{Variable} apunta a Azure SQL: use un SQL Server local o de CI."
        : null;

    /// <summary>Opciones de una base nueva y exclusiva, con los mismos reintentos que la aplicación en Azure.</summary>
    public static DbContextOptions<SqlServerAppDbContext> OpcionesBaseNueva()
    {
        var cadena = new SqlConnectionStringBuilder(Cadena) { InitialCatalog = $"cg_pruebas_{Guid.NewGuid():N}" }.ConnectionString;
        return new DbContextOptionsBuilder<SqlServerAppDbContext>().UseSqlServer(cadena, o => o.EnableRetryOnFailure()).Options;
    }
}

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute() => Skip = SqlServerPrueba.MotivoOmision;
}

public sealed class SqlServerTheoryAttribute : TheoryAttribute
{
    public SqlServerTheoryAttribute() => Skip = SqlServerPrueba.MotivoOmision;
}
