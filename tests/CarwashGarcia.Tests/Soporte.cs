using System.Text.RegularExpressions;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CarwashGarcia.Tests;

public sealed class RelojPrueba : TimeProvider
{
    public DateTimeOffset Ahora { get; set; } = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Ahora;
    public void Avanzar(TimeSpan t) => Ahora += t;
}

/// <summary>Base SQLite en memoria con el esquema real y los parámetros iniciales.</summary>
public sealed class BaseDatos : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    public AppDbContext Db { get; }
    public RelojPrueba Reloj { get; } = new();
    public IPasswordHasher<Usuario> Hasher { get; } = new PasswordHasher<Usuario>();
    public ConfiguracionService Cfg { get; }
    public AuthService Auth { get; }
    public UsuarioService Usuarios { get; }
    public CatalogoService Catalogo { get; }

    public BaseDatos()
    {
        _conn.Open();
        Db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        Db.Database.EnsureCreated();
        foreach (var (k, v) in ConfiguracionService.ValoresIniciales) Db.Configuraciones.Add(new Configuracion { Clave = k, Valor = v });
        Db.SaveChanges();
        DbSeeder.SembrarCatalogosAsync(Db).GetAwaiter().GetResult();
        Cfg = new ConfiguracionService(Db);
        Auth = new AuthService(Db, Cfg, Hasher, Reloj);
        Usuarios = new UsuarioService(Db, Hasher, Reloj);
        Catalogo = new CatalogoService(Db, Reloj);
    }

    public Usuario AgregarUsuario(string usuario, string contrasena, Rol rol, bool activo = true, string? nombre = null)
    {
        var u = new Usuario { Nombre = nombre ?? "Nombre " + usuario, NombreUsuario = usuario, Rol = rol, Activo = activo };
        u.PasswordHash = Hasher.HashPassword(u, contrasena);
        Db.Usuarios.Add(u);
        Db.SaveChanges();
        return u;
    }

    /// <summary>Id de un cliente registrado, listo para facturarle.</summary>
    public int ClienteRegistrado(string nombre, string telefono = "809-555-0100") => Prueba.Cliente(Db, nombre, telefono);

    public void Dispose() { Db.Dispose(); _conn.Dispose(); }
}

public static class Prueba
{
    public static int Cliente(AppDbContext db, string nombre, string telefono = "809-555-0100")
    {
        var c = new Cliente { Nombre = nombre, Telefono = telefono, RegistradoPor = "semilla", FechaUtc = DateTime.UtcNow };
        db.Clientes.Add(c);
        db.SaveChanges();
        return c.Id;
    }
}

/// <summary>Aplicación completa sobre SQLite en memoria y con reloj controlable.</summary>
public sealed class AppFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    public RelojPrueba Reloj { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Database:EnsureCreated", "true");
        builder.UseSetting("Cookies:SoloHttps", "false"); // el TestServer va por HTTP (ver PlataformaTests para HTTPS)
        builder.ConfigureServices(s =>
        {
            _conn.Open();
            // Desde EF Core 9 la configuración de Program se registra aparte y se sumaría a la de la prueba: se quitan las dos.
            s.RemoveAll<DbContextOptions<AppDbContext>>();
            s.RemoveAll<Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptionsConfiguration<AppDbContext>>();
            s.RemoveAll<TimeProvider>();
            s.AddDbContext<AppDbContext>(o => o.UseSqlite(_conn));
            s.AddSingleton<TimeProvider>(Reloj);
        });
    }

    public T Servicio<T>(Func<IServiceProvider, T> f) { using var scope = Services.CreateScope(); return f(scope.ServiceProvider); }

    public Usuario AgregarUsuario(string usuario, string contrasena, Rol rol, bool activo = true) => Servicio(sp =>
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var u = new Usuario { Nombre = "Nombre " + usuario, NombreUsuario = usuario, Rol = rol, Activo = activo };
        u.PasswordHash = sp.GetRequiredService<IPasswordHasher<Usuario>>().HashPassword(u, contrasena);
        db.Usuarios.Add(u);
        db.SaveChanges();
        return u;
    });

    public HttpClient NuevoCliente() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    protected override void Dispose(bool disposing) { base.Dispose(disposing); if (disposing) _conn.Dispose(); }
}

public static partial class Http
{
    /// <summary>Ruta y query del Location (el servidor lo envía absoluto).</summary>
    public static string Ruta(this HttpResponseMessage r) =>
        r.Headers.Location!.IsAbsoluteUri ? r.Headers.Location.PathAndQuery : r.Headers.Location.OriginalString;

    /// <summary>Cuerpo con las entidades HTML decodificadas (Razor codifica los acentos).</summary>
    public static async Task<string> TextoAsync(this HttpContent c) => System.Net.WebUtility.HtmlDecode(await c.ReadAsStringAsync());
    public static async Task<string> TextoAsync(this HttpClient c, string url) => System.Net.WebUtility.HtmlDecode(await c.GetStringAsync(url));

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenRegex();

    public static async Task<string> TokenAsync(HttpClient c, string url)
    {
        var html = await c.GetStringAsync(url);
        return TokenRegex().Match(html).Groups[1].Value;
    }

    /// <summary>Hace GET de la página para obtener el token antiforgery y luego POST al destino.</summary>
    public static async Task<HttpResponseMessage> PostAsync(HttpClient c, string paginaGet, string urlPost, params (string, string)[] campos)
    {
        var token = await TokenAsync(c, paginaGet);
        var datos = campos.Select(x => new KeyValuePair<string, string>(x.Item1, x.Item2)).Append(new("__RequestVerificationToken", token));
        return await c.PostAsync(urlPost, new FormUrlEncodedContent(datos));
    }

    public static Task<HttpResponseMessage> LoginAsync(HttpClient c, string usuario, string contrasena) =>
        PostAsync(c, "/Login", "/Login", ("NombreUsuario", usuario), ("Contrasena", contrasena));
}
