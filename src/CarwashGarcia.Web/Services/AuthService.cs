using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

public enum ResultadoLogin { Ok, CredencialesInvalidas, CuentaBloqueada }

public record LoginResult(ResultadoLogin Resultado, Usuario? Usuario = null);

public class AuthService(AppDbContext db, ConfiguracionService cfg, IPasswordHasher<Usuario> hasher, TimeProvider clock)
{
    // Hash de relleno para que un usuario inexistente tarde lo mismo que uno existente.
    private static readonly string HashRelleno = new PasswordHasher<Usuario>().HashPassword(new Usuario(), "relleno-sin-uso");

    public static string NormalizarUsuario(string? usuario) => (usuario ?? "").Trim().ToLowerInvariant();

    public async Task<LoginResult> AutenticarAsync(string? nombreUsuario, string? contrasena)
    {
        var nombre = NormalizarUsuario(nombreUsuario);
        var usuario = nombre.Length == 0 ? null : await db.Usuarios.FirstOrDefaultAsync(u => u.NombreUsuario == nombre);

        var verificacion = hasher.VerifyHashedPassword(usuario ?? new Usuario(), usuario?.PasswordHash ?? HashRelleno, contrasena ?? "");
        var passwordOk = usuario is not null && !string.IsNullOrEmpty(contrasena) && verificacion != PasswordVerificationResult.Failed;
        if (usuario is null) return new(ResultadoLogin.CredencialesInvalidas);

        var ahora = clock.GetUtcNow().UtcDateTime;

        // El bloqueo vencido se levanta solo.
        if (usuario.BloqueadoHasta is { } hasta && hasta <= ahora)
        {
            usuario.BloqueadoHasta = null;
            usuario.IntentosFallidos = 0;
        }

        // Cuenta bloqueada: no se cuentan más intentos; solo quien conoce la contraseña ve el aviso de bloqueo.
        if (usuario.BloqueadoHasta is not null)
            return new(passwordOk ? ResultadoLogin.CuentaBloqueada : ResultadoLogin.CredencialesInvalidas);

        // Cuenta inactiva (CL-31): mismo mensaje genérico, sin sumar intentos.
        if (!usuario.Activo) return new(ResultadoLogin.CredencialesInvalidas);

        if (!passwordOk)
        {
            usuario.IntentosFallidos++;
            var max = await cfg.ObtenerEnteroAsync(ConfiguracionService.MaxIntentos);
            var bloqueada = usuario.IntentosFallidos >= max;
            if (bloqueada)
            {
                var minutos = await cfg.ObtenerEnteroAsync(ConfiguracionService.BloqueoMinutos);
                usuario.BloqueadoHasta = ahora.AddMinutes(minutos);
                usuario.IntentosFallidos = 0;
            }
            await db.SaveChangesAsync();
            return new(bloqueada ? ResultadoLogin.CuentaBloqueada : ResultadoLogin.CredencialesInvalidas);
        }

        usuario.IntentosFallidos = 0;
        if (verificacion == PasswordVerificationResult.SuccessRehashNeeded)
            usuario.PasswordHash = hasher.HashPassword(usuario, contrasena!);
        await db.SaveChangesAsync();
        return new(ResultadoLogin.Ok, usuario);
    }
}
