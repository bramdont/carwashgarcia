using System.Net;
using CarwashGarcia.Web;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CarwashGarcia.Tests;

/// <summary>Ajustes para ejecutar en un contenedor detrás del proxy de App Service (plan B de despliegue).</summary>
public class PlataformaTests
{
    private static HttpClient Cliente(WebApplicationFactory<Program> f, string baseUrl = "http://localhost") =>
        f.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true, BaseAddress = new Uri(baseUrl) });

    private static IEnumerable<string> Cookies(HttpResponseMessage r) =>
        r.Headers.TryGetValues("Set-Cookie", out var v) ? v : [];

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient c, string usuario, string contrasena, params (string, string)[] encabezados)
    {
        var token = await Http.TokenAsync(c, "/Login");
        var req = new HttpRequestMessage(HttpMethod.Post, "/Login")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["NombreUsuario"] = usuario, ["Contrasena"] = contrasena, ["__RequestVerificationToken"] = token,
            }),
        };
        foreach (var (k, v) in encabezados) req.Headers.TryAddWithoutValidation(k, v);
        return await c.SendAsync(req);
    }

    // ---------- A3. Salud ----------

    [Fact]
    public async Task Health_responde_sin_sesion_y_health_db_comprueba_la_base()
    {
        using var f = new AppFactory();
        var c = f.NuevoCliente();

        var salud = await c.GetAsync(Plataforma.RutaSalud);
        Assert.Equal(HttpStatusCode.OK, salud.StatusCode); // anónimo, pese a la política por defecto que exige sesión
        Assert.Equal("Healthy", await salud.Content.ReadAsStringAsync());

        var db = await c.GetAsync(Plataforma.RutaSaludBaseDatos);
        Assert.Equal(HttpStatusCode.OK, db.StatusCode);
        Assert.Equal("Healthy", await db.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Version_publica_el_commit_de_la_imagen_sin_sesion()
    {
        using var f = new AppFactory().WithWebHostBuilder(b => b.UseSetting("APP_VERSION", "abc1234"));
        var r = await Cliente(f).GetAsync(Plataforma.RutaVersion);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("abc1234", await r.Content.ReadAsStringAsync());

        using var sin = new AppFactory();
        Assert.Equal("desconocida", await sin.NuevoCliente().GetStringAsync(Plataforma.RutaVersion));
    }

    [Fact]
    public async Task Si_la_base_no_responde_health_db_falla_pero_health_sigue_bien()
    {
        // /health no debe tocar la base: App Service lo consulta cada minuto y no dejaría pausarse a la base serverless.
        var ruta = Path.Combine(Path.GetTempPath(), $"cg-salud-{Guid.NewGuid():N}.db");
        using (var crear = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={ruta}").Options))
            crear.Database.EnsureCreated();

        using var f = new FabricaConBase($"Data Source={ruta};Mode=ReadWrite"); // no crea el archivo si falta
        var c = Cliente(f);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync(Plataforma.RutaSaludBaseDatos)).StatusCode);

        SqliteConnection.ClearAllPools();
        File.Delete(ruta); // la base deja de estar disponible

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await c.GetAsync(Plataforma.RutaSaludBaseDatos)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync(Plataforma.RutaSalud)).StatusCode);
    }

    // ---------- A2. HTTPS y cookies ----------

    [Fact]
    public async Task Con_cookies_solo_HTTPS_las_de_sesion_y_antiforgery_son_Secure()
    {
        using var baseF = new AppFactory();
        using var f = baseF.WithWebHostBuilder(b => b.UseSetting("Cookies:SoloHttps", "true"));
        f.Services.GetRequiredService<AppDbContext>(); // fuerza el arranque antes de agregar el usuario
        baseF.AgregarUsuario("cajero1", "Secreta123", Rol.Cajero);
        var c = Cliente(f, "https://localhost");

        var login = await c.GetAsync("/Login");
        Assert.Contains(Cookies(login), k => k.Contains(".AspNetCore.Antiforgery") && k.Contains("secure", StringComparison.OrdinalIgnoreCase));

        var r = await LoginAsync(c, "cajero1", "Secreta123");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains(Cookies(r), k => k.StartsWith("cg.auth=") && k.Contains("secure", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(true, true)]   // detrás del proxy: la petición original fue HTTPS y la cookie se marca Secure
    [InlineData(false, false)] // sin proxy de confianza se ignora el encabezado (no se puede falsificar el esquema)
    public async Task X_Forwarded_Proto_solo_cuenta_con_el_proxy_inverso_habilitado(bool proxyHabilitado, bool esperaSecure)
    {
        using var baseF = new AppFactory();
        using var f = baseF.WithWebHostBuilder(b => b.UseSetting("ProxyInverso:Habilitado", proxyHabilitado.ToString()));
        f.Services.GetRequiredService<AppDbContext>();
        baseF.AgregarUsuario("cajero1", "Secreta123", Rol.Cajero);
        var c = Cliente(f); // HTTP entre el proxy y el contenedor; la cookie usa SameAsRequest en esta fábrica

        var r = await LoginAsync(c, "cajero1", "Secreta123", ("X-Forwarded-Proto", "https"));
        var auth = Assert.Single(Cookies(r), k => k.StartsWith("cg.auth="));
        Assert.Equal(esperaSecure, auth.Contains("secure", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Fuera_de_desarrollo_se_envia_HSTS_en_las_peticiones_HTTPS()
    {
        using var f = new AppFactory().WithWebHostBuilder(b => b.UseSetting("ProxyInverso:Habilitado", "true"));
        var c = Cliente(f);
        var req = new HttpRequestMessage(HttpMethod.Get, "/Login");
        req.Headers.Host = "carwash.ejemplo.com"; // HSTS no se envía a localhost
        req.Headers.TryAddWithoutValidation("X-Forwarded-Proto", "https");

        var r = await c.SendAsync(req);
        Assert.True(r.Headers.Contains("Strict-Transport-Security"));
    }

    // ---------- A1. Llaves de DataProtection ----------

    [Fact]
    public async Task Con_DataProtection_Ruta_las_llaves_se_guardan_en_disco()
    {
        var ruta = Path.Combine(Path.GetTempPath(), $"cg-llaves-{Guid.NewGuid():N}");
        try
        {
            using var f = new AppFactory().WithWebHostBuilder(b => b.UseSetting("DataProtection:Ruta", ruta));
            await Cliente(f).GetAsync("/Login"); // el token antiforgery crea la primera llave

            Assert.NotEmpty(Directory.GetFiles(ruta, "key-*.xml"));
        }
        finally
        {
            if (Directory.Exists(ruta)) Directory.Delete(ruta, recursive: true);
        }
    }

    /// <summary>La aplicación completa sobre una cadena SQLite dada (para simular que la base deja de responder).</summary>
    private sealed class FabricaConBase(string cadena) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Cookies:SoloHttps", "false");
            builder.ConfigureServices(s =>
            {
                s.RemoveAll<DbContextOptions<AppDbContext>>();
                s.RemoveAll<Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptionsConfiguration<AppDbContext>>();
                s.AddDbContext<AppDbContext>(o => o.UseSqlite(cadena));
            });
        }
    }
}
