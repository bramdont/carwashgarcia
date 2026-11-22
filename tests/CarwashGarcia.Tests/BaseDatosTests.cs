using CarwashGarcia.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>RNF-20: el proveedor de base de datos se elige por configuración, sin cambiar el código.</summary>
public class BaseDatosTests
{
    private static ServiceProvider Proveedor(string? proveedor, string? cadena)
    {
        var valores = new Dictionary<string, string?> { ["ConnectionStrings:Default"] = cadena };
        if (proveedor is not null) valores["Database:Provider"] = proveedor;
        var config = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();
        return new ServiceCollection().AddBaseDeDatos(config).BuildServiceProvider();
    }

    [Fact]
    public void Sin_proveedor_configurado_usa_SQLite()
    {
        using var sp = Proveedor(null, "Data Source=:memory:");
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.IsType<AppDbContext>(db);
        Assert.True(db.Database.IsSqlite());
    }

    [Fact]
    public void Con_SqlServer_los_servicios_reciben_el_contexto_de_SQL_Server_con_reintentos()
    {
        using var sp = Proveedor("SqlServer", "Server=tcp:ejemplo.database.windows.net;Database=x;Authentication=Active Directory Default");
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>(); // no se conecta: solo se resuelve
        Assert.IsType<SqlServerAppDbContext>(db);
        Assert.True(db.Database.IsSqlServer());
        Assert.True(db.Database.CreateExecutionStrategy().RetriesOnFailure);
        // Sus migraciones son las de SQL Server, no las de SQLite.
        var migraciones = db.Database.GetMigrations().ToList();
        Assert.NotEmpty(migraciones);
        Assert.DoesNotContain(migraciones, m => m.EndsWith("_Catalogos"));
    }

    [Fact]
    public void El_proveedor_no_distingue_mayusculas()
    {
        using var sp = Proveedor("sqlserver", "Server=localhost;Database=x");
        using var scope = sp.CreateScope();
        Assert.IsType<SqlServerAppDbContext>(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    [Fact]
    public void Un_proveedor_desconocido_falla_al_arrancar_con_un_mensaje_claro()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Proveedor("Oracle", "x"));
        Assert.Contains("Oracle", ex.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Sin_cadena_de_conexion_falla_al_arrancar(string? cadena)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Proveedor("SqlServer", cadena));
        Assert.Contains("ConnectionStrings:Default", ex.Message);
    }
}
