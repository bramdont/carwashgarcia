using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CarwashGarcia.Web.Data;

public static class BaseDatos
{
    public const string Sqlite = "Sqlite";
    public const string SqlServer = "SqlServer";

    /// <summary>
    /// Registra AppDbContext con el proveedor que indique Database:Provider ("Sqlite" por defecto o "SqlServer") y la
    /// cadena ConnectionStrings:Default. Cambiar de base es solo configuración, sin tocar el código (RNF-20).
    /// </summary>
    public static IServiceCollection AddBaseDeDatos(this IServiceCollection services, IConfiguration config)
    {
        var proveedor = config["Database:Provider"] ?? Sqlite;
        var cadena = config.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(cadena))
            throw new InvalidOperationException("Falta la cadena de conexión ConnectionStrings:Default.");

        if (proveedor.Equals(Sqlite, StringComparison.OrdinalIgnoreCase))
            services.AddDbContext<AppDbContext>(o => o.UseSqlite(cadena));
        else if (proveedor.Equals(SqlServer, StringComparison.OrdinalIgnoreCase))
            // Los servicios piden AppDbContext y reciben el contexto de SQL Server, con sus propias migraciones.
            // Los reintentos cubren los fallos transitorios de Azure SQL (por ejemplo, mientras la base serverless se reanuda).
            services.AddDbContext<AppDbContext, SqlServerAppDbContext>(o => o.UseSqlServer(cadena, sql => sql.EnableRetryOnFailure()));
        else
            throw new InvalidOperationException($"Database:Provider '{proveedor}' no es válido. Use '{Sqlite}' o '{SqlServer}'.");
        return services;
    }

    /// <summary>
    /// Pausa breve y aleatoria antes de reintentar tras un conflicto de concurrencia. Sin ella, los escritores que chocaron
    /// reintentan al mismo tiempo y vuelven a chocar; con SQL Server (a diferencia de SQLite, que serializa a los escritores)
    /// eso agotaba los reintentos cuando varios usuarios movían el mismo producto a la vez.
    /// </summary>
    public static Task EsperarReintentoAsync(int intento) => Task.Delay(Random.Shared.Next(10, 40) * intento);

    /// <summary>
    /// Ejecuta <paramref name="trabajo"/> dentro de una transacción y bajo la estrategia de ejecución del proveedor.
    /// Con SQL Server un fallo transitorio repite el bloque completo: antes de cada reintento se limpia el seguimiento,
    /// así que el trabajo debe crear o cargar dentro de sí todo lo que guarda. Con SQLite no hay reintentos.
    /// El trabajo confirma con tx.CommitAsync(); si sale sin confirmar, la transacción se revierte.
    /// </summary>
    public static Task<T> EnTransaccionAsync<T>(this AppDbContext db, Func<IDbContextTransaction, Task<T>> trabajo)
    {
        var intento = 0;
        return db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            if (intento++ > 0) db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync();
            return await trabajo(tx);
        });
    }
}
