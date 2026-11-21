using System.Security.Claims;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

public static class ClaimsExtensions
{
    public const string NombreCompleto = "nombre";
    public const string UltimaActividad = "ultima_actividad";

    public static int GetId(this ClaimsPrincipal u) => int.Parse(u.FindFirstValue(ClaimTypes.NameIdentifier)!);
    public static string GetUsuario(this ClaimsPrincipal u) => u.FindFirstValue(ClaimTypes.Name) ?? "";
    public static string GetNombre(this ClaimsPrincipal u) => u.FindFirstValue(NombreCompleto) ?? "";
    public static Rol GetRol(this ClaimsPrincipal u) => Enum.Parse<Rol>(u.FindFirstValue(ClaimTypes.Role)!);

    public static ClaimsPrincipal CrearPrincipal(Usuario u, DateTime ahoraUtc) =>
        new(new ClaimsIdentity(
        [
            new(ClaimTypes.NameIdentifier, u.Id.ToString()),
            new(ClaimTypes.Name, u.NombreUsuario),
            new(NombreCompleto, u.Nombre),
            new(ClaimTypes.Role, u.Rol.ToString()),
            new(UltimaActividad, new DateTimeOffset(ahoraUtc, TimeSpan.Zero).ToUnixTimeSeconds().ToString()),
        ], CookieAuthenticationDefaults.AuthenticationScheme));
}

public static class SesionPolicy
{
    /// <summary>La sesión expira si pasó más del límite de inactividad del rol; null = nunca expira.</summary>
    public static bool Expirada(DateTime ultimaActividadUtc, DateTime ahoraUtc, int? minutosInactividad) =>
        minutosInactividad is { } m && ahoraUtc - ultimaActividadUtc > TimeSpan.FromMinutes(m);
}

/// <summary>
/// En cada solicitud autenticada: rechaza la sesión si la cuenta ya no existe, está inactiva o cambió de rol (HU-05, HU-03),
/// aplica la expiración por inactividad según el rol (HU-08) y renueva la marca de última actividad.
/// </summary>
public static class SesionValidator
{
    public const string ItemExpirada = "sesion-expirada";

    public static async Task ValidarAsync(CookieValidatePrincipalContext ctx)
    {
        var principal = ctx.Principal!;
        var services = ctx.HttpContext.RequestServices;
        var db = services.GetRequiredService<AppDbContext>();

        var idTexto = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var usuario = int.TryParse(idTexto, out var id)
            ? await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id)
            : null;

        if (usuario is null || !usuario.Activo || usuario.Rol.ToString() != principal.FindFirstValue(ClaimTypes.Role))
        {
            await Rechazar(ctx, expirada: false);
            return;
        }

        var ahora = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var minutos = await services.GetRequiredService<ConfiguracionService>().MinutosInactividadAsync(usuario.Rol);
        var ultima = long.TryParse(principal.FindFirstValue(ClaimsExtensions.UltimaActividad), out var seg)
            ? DateTimeOffset.FromUnixTimeSeconds(seg).UtcDateTime
            : DateTime.MinValue;

        if (SesionPolicy.Expirada(ultima, ahora, minutos))
        {
            await Rechazar(ctx, expirada: true);
            return;
        }

        ctx.ReplacePrincipal(ClaimsExtensions.CrearPrincipal(usuario, ahora));
        ctx.ShouldRenew = true;
    }

    private static async Task Rechazar(CookieValidatePrincipalContext ctx, bool expirada)
    {
        if (expirada) ctx.HttpContext.Items[ItemExpirada] = true;
        ctx.RejectPrincipal();
        await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
