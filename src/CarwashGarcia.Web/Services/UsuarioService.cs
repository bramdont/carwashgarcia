using System.Text.Json;
using System.Text.RegularExpressions;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

/// <summary>Errores de validación por campo ("Nombre", "NombreUsuario", "Contrasena", "Rol") o "General".</summary>
public class Resultado
{
    public Dictionary<string, string> Errores { get; } = [];
    /// <summary>Avisos que no impiden la operación (p. ej. combinaciones que quedan incompletas).</summary>
    public List<string> Avisos { get; } = [];
    public bool Ok => Errores.Count == 0;
    public Resultado Error(string campo, string mensaje) { Errores[campo] = mensaje; return this; }
}

public enum FiltroEstado { Todos, Activos, Inactivos }

public partial class UsuarioService(AppDbContext db, IPasswordHasher<Usuario> hasher, TimeProvider clock)
{
    public const int LongitudMinimaContrasena = 8;

    [GeneratedRegex("^[a-z0-9._-]{3,50}$")]
    private static partial Regex PatronUsuario();

    public async Task<List<Usuario>> ListarAsync(string? busqueda = null, FiltroEstado estado = FiltroEstado.Todos)
    {
        var q = db.Usuarios.AsNoTracking().AsQueryable();
        if (estado == FiltroEstado.Activos) q = q.Where(u => u.Activo);
        if (estado == FiltroEstado.Inactivos) q = q.Where(u => !u.Activo);
        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var t = busqueda.Trim().ToLowerInvariant();
            q = q.Where(u => u.NombreUsuario.Contains(t) || u.Nombre.ToLower().Contains(t));
        }
        return await q.OrderByDescending(u => u.Activo).ThenBy(u => u.Nombre).ToListAsync();
    }

    public Task<Usuario?> ObtenerAsync(int id) => db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);

    /// <summary>Lavadores activos: lo que verán la asignación de lavadas y el módulo de pagos (CL-27).</summary>
    public IQueryable<Usuario> LavadoresActivos() => db.Usuarios.Where(u => u.Rol == Rol.Lavador && u.Activo);

    public async Task<Resultado> CrearAsync(string? nombre, string? nombreUsuario, string? contrasena, Rol? rol, string actor)
    {
        var r = new Resultado();
        var usuarioNorm = ValidarDatos(r, nombre, nombreUsuario, rol);
        ValidarContrasena(r, contrasena);
        if (usuarioNorm is not null && await db.Usuarios.AnyAsync(u => u.NombreUsuario == usuarioNorm))
            r.Error("NombreUsuario", "Ese nombre de usuario ya existe.");
        if (!r.Ok) return r;

        var hash = hasher.HashPassword(new Usuario { NombreUsuario = usuarioNorm! }, contrasena!);
        try
        {
            await db.EnTransaccionAsync(async tx =>
            {
                var u = new Usuario { Nombre = nombre!.Trim(), NombreUsuario = usuarioNorm!, Rol = rol!.Value, Activo = true, PasswordHash = hash };
                db.Usuarios.Add(u);
                // Se guarda primero para tener el Id y registrar la bitácora en la misma transacción.
                await db.SaveChangesAsync();
                Auditar(actor, "Usuario.Crear", u.Id, null, Snapshot(u));
                await db.SaveChangesAsync();
                await tx.CommitAsync();
                return true;
            });
        }
        catch (DbUpdateException)
        {
            return r.Error("NombreUsuario", "Ese nombre de usuario ya existe.");
        }
        return r;
    }

    public async Task<Resultado> EditarAsync(int id, string? nombre, string? nombreUsuario, Rol? rol, string actor)
    {
        var r = new Resultado();
        var u = await db.Usuarios.FirstOrDefaultAsync(x => x.Id == id);
        if (u is null) return r.Error("General", "La cuenta no existe.");

        var usuarioNorm = ValidarDatos(r, nombre, nombreUsuario, rol);
        if (usuarioNorm is not null && await db.Usuarios.AnyAsync(x => x.NombreUsuario == usuarioNorm && x.Id != id))
            r.Error("NombreUsuario", "Ese nombre de usuario ya existe.");
        if (r.Ok && rol != u.Rol && await EsUltimoAdministradorActivoAsync(u))
            r.Error("Rol", "No se puede cambiar el rol del único administrador activo.");
        if (!r.Ok) return r;

        var anterior = Snapshot(u);
        u.Nombre = nombre!.Trim();
        u.NombreUsuario = usuarioNorm!;
        u.Rol = rol!.Value;
        var nuevo = Snapshot(u);
        if (anterior == nuevo) return r;

        Auditar(actor, "Usuario.Editar", u.Id, anterior, nuevo);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return r.Error("NombreUsuario", "Ese nombre de usuario ya existe."); }
        return r;
    }

    public async Task<Resultado> RestablecerContrasenaAsync(int id, string? nuevaContrasena, string actor)
    {
        var r = new Resultado();
        var u = await db.Usuarios.FirstOrDefaultAsync(x => x.Id == id);
        if (u is null) return r.Error("General", "La cuenta no existe.");
        ValidarContrasena(r, nuevaContrasena);
        if (!r.Ok) return r;

        u.PasswordHash = hasher.HashPassword(u, nuevaContrasena!);
        // Devolver el acceso: también se levanta un bloqueo por intentos fallidos.
        u.IntentosFallidos = 0;
        u.BloqueadoHasta = null;
        Auditar(actor, "Usuario.RestablecerContrasena", u.Id, null, null); // nunca se guarda la contraseña
        await db.SaveChangesAsync();
        return r;
    }

    public async Task<Resultado> DesactivarAsync(int id, int actorId, string actor)
    {
        var r = new Resultado();
        var u = await db.Usuarios.FirstOrDefaultAsync(x => x.Id == id);
        if (u is null) return r.Error("General", "La cuenta no existe.");
        if (!u.Activo) return r.Error("General", "La cuenta ya está inactiva.");
        if (u.Id == actorId) return r.Error("General", "No puede desactivar su propia cuenta.");
        if (await EsUltimoAdministradorActivoAsync(u)) return r.Error("General", "No se puede desactivar al único administrador activo.");

        u.Activo = false;
        Auditar(actor, "Usuario.Desactivar", u.Id, """{"activo":true}""", """{"activo":false}""");
        await db.SaveChangesAsync();
        return r;
    }

    public async Task<Resultado> ReactivarAsync(int id, string actor)
    {
        var r = new Resultado();
        var u = await db.Usuarios.FirstOrDefaultAsync(x => x.Id == id);
        if (u is null) return r.Error("General", "La cuenta no existe.");
        if (u.Activo) return r.Error("General", "La cuenta ya está activa.");

        u.Activo = true;
        Auditar(actor, "Usuario.Reactivar", u.Id, """{"activo":false}""", """{"activo":true}""");
        await db.SaveChangesAsync();
        return r;
    }

    private static string? ValidarDatos(Resultado r, string? nombre, string? nombreUsuario, Rol? rol)
    {
        if (string.IsNullOrWhiteSpace(nombre)) r.Error("Nombre", "El nombre es obligatorio.");
        else if (nombre.Trim().Length > 100) r.Error("Nombre", "El nombre no puede pasar de 100 caracteres.");

        var usuario = AuthService.NormalizarUsuario(nombreUsuario);
        string? resultado = usuario;
        if (usuario.Length == 0) { r.Error("NombreUsuario", "El nombre de usuario es obligatorio."); resultado = null; }
        else if (!PatronUsuario().IsMatch(usuario))
        { r.Error("NombreUsuario", "Use de 3 a 50 caracteres: letras, números, punto, guion o guion bajo."); resultado = null; }

        if (rol is null || !Enum.IsDefined(rol.Value)) r.Error("Rol", "Seleccione un rol.");
        return resultado;
    }

    private static void ValidarContrasena(Resultado r, string? contrasena)
    {
        if (string.IsNullOrWhiteSpace(contrasena)) r.Error("Contrasena", "La contraseña es obligatoria.");
        else if (contrasena.Length < LongitudMinimaContrasena)
            r.Error("Contrasena", $"La contraseña debe tener al menos {LongitudMinimaContrasena} caracteres.");
    }

    private async Task<bool> EsUltimoAdministradorActivoAsync(Usuario u) =>
        u is { Rol: Rol.Administrador, Activo: true }
        && !await db.Usuarios.AnyAsync(x => x.Id != u.Id && x.Rol == Rol.Administrador && x.Activo);

    private static string Snapshot(Usuario u) =>
        JsonSerializer.Serialize(new { nombre = u.Nombre, usuario = u.NombreUsuario, rol = u.Rol.ToString() });

    private void Auditar(string actor, string accion, int usuarioId, string? anterior, string? nuevo) =>
        db.AuditLogs.Add(AuditLog.Nuevo(clock.GetUtcNow().UtcDateTime, actor, accion, nameof(Usuario), usuarioId.ToString(), anterior, nuevo));
}
