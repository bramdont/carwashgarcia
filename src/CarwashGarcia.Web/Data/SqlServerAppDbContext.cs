using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CarwashGarcia.Web.Data;

/// <summary>
/// El mismo modelo que <see cref="AppDbContext"/> sobre SQL Server. Existe solo para que EF Core guarde aparte
/// sus migraciones (Data/Migrations/SqlServer): las de Data/Migrations son de SQLite y no sirven en SQL Server.
/// Los servicios siguen pidiendo AppDbContext; cuál se usa lo decide Database:Provider (RNF-20).
/// </summary>
public class SqlServerAppDbContext(DbContextOptions<SqlServerAppDbContext> options) : AppDbContext(options);

/// <summary>Permite generar migraciones de SQL Server sin conectarse a ninguna base (dotnet ef ... --context SqlServerAppDbContext).</summary>
public class SqlServerDesignTimeFactory : IDesignTimeDbContextFactory<SqlServerAppDbContext>
{
    public SqlServerAppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SqlServerAppDbContext>()
            .UseSqlServer("Server=localhost;Database=CarwashGarcia_DesignTime;Integrated Security=true;TrustServerCertificate=true")
            .Options);
}

/// <summary>
/// Fábrica de diseño de las migraciones de SQLite (dotnet ef ... --context AppDbContext). Es obligatoria: sin ella EF usaría
/// la fábrica de SQL Server también para AppDbContext, porque es la clase base de SqlServerAppDbContext.
/// </summary>
public class SqliteDesignTimeFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite("Data Source=carwashgarcia.db").Options);
}
