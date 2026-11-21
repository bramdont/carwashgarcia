using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Data;

public static class DbSeeder
{
    /// <summary>Tipos iniciales (HU-09 y HU-10) y el registro único de datos del negocio (HU-16), solo si faltan.</summary>
    public static async Task SembrarCatalogosAsync(AppDbContext db)
    {
        if (!await db.TiposLavado.AnyAsync())
            db.TiposLavado.AddRange(
                new TipoLavado { Nombre = "Sencillo", PorDefecto = true },
                new TipoLavado { Nombre = "Profundo" },
                new TipoLavado { Nombre = "Especial" });
        if (!await db.TiposVehiculo.AnyAsync())
            db.TiposVehiculo.AddRange(new TipoVehiculo { Nombre = "Motor" }, new TipoVehiculo { Nombre = "Carro" },
                new TipoVehiculo { Nombre = "Camión" }, new TipoVehiculo { Nombre = "Autobús" });
        if (!await db.DatosNegocio.AnyAsync()) db.DatosNegocio.Add(new DatosNegocio());
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Inserta los parámetros iniciales que falten y, si no hay ningún usuario, el administrador inicial
    /// definido en la sección de configuración Seed:Admin (solo si trae usuario y contraseña).
    /// </summary>
    public static async Task SembrarAsync(AppDbContext db, IPasswordHasher<Usuario> hasher, IConfiguration config)
    {
        var existentes = await db.Configuraciones.Select(c => c.Clave).ToListAsync();
        foreach (var (clave, valor) in ConfiguracionService.ValoresIniciales.Where(kv => !existentes.Contains(kv.Key)))
            db.Configuraciones.Add(new Configuracion { Clave = clave, Valor = valor });

        var seed = config.GetSection("Seed:Admin");
        var usuario = AuthService.NormalizarUsuario(seed["Usuario"]);
        var contrasena = seed["Contrasena"];
        if (usuario.Length > 0 && !string.IsNullOrEmpty(contrasena) && !await db.Usuarios.AnyAsync())
        {
            var admin = new Usuario { Nombre = seed["Nombre"] ?? "Administrador", NombreUsuario = usuario, Rol = Rol.Administrador };
            admin.PasswordHash = hasher.HashPassword(admin, contrasena);
            db.Usuarios.Add(admin);
        }
        await db.SaveChangesAsync();
        await SembrarCatalogosAsync(db);
    }
}
