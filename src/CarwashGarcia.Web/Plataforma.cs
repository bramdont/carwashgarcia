using Azure.Monitor.OpenTelemetry.AspNetCore;
using CarwashGarcia.Web.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;

namespace CarwashGarcia.Web;

/// <summary>
/// Ajustes de plataforma para ejecutar la aplicación en un contenedor detrás de un proxy (App Service), todos
/// controlados por configuración para que el mismo código sirva en desarrollo, en un servidor local o en la nube (RNF-20).
/// </summary>
public static class Plataforma
{
    public const string NombreAplicacion = "CarwashGarcia";
    public const string RutaSalud = "/health";
    public const string RutaSaludBaseDatos = "/health/db";
    private const string EtiquetaBaseDatos = "db";

    /// <summary>true si las cookies se emiten solo por HTTPS (Cookies:SoloHttps, por defecto true).</summary>
    public static bool CookiesSoloHttps(IConfiguration config) => config.GetValue("Cookies:SoloHttps", true);

    public static WebApplicationBuilder AddPlataforma(this WebApplicationBuilder builder)
    {
        var config = builder.Configuration;
        var services = builder.Services;

        // A1. Llaves de DataProtection: cifran las cookies de sesión y de antiforgery. Sin un lugar persistente, cada
        // reinicio o despliegue del contenedor las regenera y cierra todas las sesiones (la del cajero no expira, RNF-13).
        // En App Service, /home es almacenamiento persistente compartido (WEBSITES_ENABLE_APP_SERVICE_STORAGE=true).
        var dataProtection = services.AddDataProtection().SetApplicationName(NombreAplicacion);
        if (config["DataProtection:Ruta"] is { Length: > 0 } ruta)
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(ruta));

        // A2. Detrás del proxy de App Service el TLS termina antes del contenedor: se confía en X-Forwarded-Proto/For
        // para que la aplicación sepa que la petición original fue HTTPS. Solo se activa donde hay un proxy de confianza.
        if (config.GetValue<bool>("ProxyInverso:Habilitado"))
            services.Configure<ForwardedHeadersOptions>(o =>
            {
                o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                // El proxy de App Service no tiene IP fija; solo se llega al contenedor a través de él.
                o.KnownIPNetworks.Clear();
                o.KnownProxies.Clear();
            });

        // A2. Cookies solo por HTTPS (RNF-12). Se desactiva en desarrollo y en las pruebas, que van por HTTP.
        var politica = CookiesSoloHttps(config) ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
        services.AddAntiforgery(o => o.Cookie.SecurePolicy = politica);

        // A3. Salud: /health solo confirma que la aplicación responde (lo consulta App Service cada minuto, y no debe
        // tocar la base para no impedir que la base serverless se pause); /health/db también comprueba la base.
        services.AddHealthChecks().AddDbContextCheck<AppDbContext>(tags: [EtiquetaBaseDatos]);

        // A4. Telemetría en Application Insights, solo si hay cadena de conexión (en local y en pruebas no se envía nada).
        if (!string.IsNullOrWhiteSpace(config["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
            services.AddOpenTelemetry().UseAzureMonitor();

        return builder;
    }

    /// <summary>Middleware de plataforma: va antes que el resto para que todo vea el esquema y la IP originales.</summary>
    public static WebApplication UsePlataforma(this WebApplication app)
    {
        if (app.Configuration.GetValue<bool>("ProxyInverso:Habilitado")) app.UseForwardedHeaders();
        if (!app.Environment.IsDevelopment()) app.UseHsts();
        return app;
    }

    /// <summary>Versión desplegada: el SHA del commit con el que se construyó la imagen (variable APP_VERSION). Lo usa el pipeline para saber cuándo la nueva versión ya está en marcha.</summary>
    public const string RutaVersion = "/version";

    public static WebApplication MapSalud(this WebApplication app)
    {
        app.MapGet(RutaVersion, (IConfiguration config) => Results.Text(config["APP_VERSION"] ?? "desconocida")).AllowAnonymous();
        app.MapHealthChecks(RutaSalud, new() { Predicate = c => !c.Tags.Contains(EtiquetaBaseDatos) }).AllowAnonymous();
        app.MapHealthChecks(RutaSaludBaseDatos, new() { Predicate = c => c.Tags.Contains(EtiquetaBaseDatos) }).AllowAnonymous();
        return app;
    }

    /// <summary>
    /// A5. Las fechas se guardan en UTC y se muestran con la hora local del servidor (ToLocalTime) y los filtros por día
    /// también la usan. En un contenedor la zona por defecto es UTC: se avisa para que se defina TZ=America/Santo_Domingo.
    /// </summary>
    public static void RegistrarZonaHoraria(this WebApplication app)
    {
        var zona = TimeZoneInfo.Local;
        if (!app.Environment.IsDevelopment() && zona.BaseUtcOffset == TimeSpan.Zero)
            app.Logger.LogWarning("La zona horaria del servidor es {Zona} (UTC): las horas se mostrarán en UTC. " +
                "Defina la variable TZ (por ejemplo, TZ=America/Santo_Domingo).", zona.Id);
        else
            app.Logger.LogInformation("Zona horaria del servidor: {Zona} (UTC{Signo}{Desfase}).", zona.Id,
                zona.BaseUtcOffset < TimeSpan.Zero ? "-" : "+", zona.BaseUtcOffset.ToString(@"hh\:mm"));
    }
}
