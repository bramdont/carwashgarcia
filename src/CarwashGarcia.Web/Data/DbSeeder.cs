using System.Text.Json;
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
                new TipoLavado { Nombre = "Especial" },
                new TipoLavado { Nombre = "Personalizado", MontoAlFacturar = true });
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

    // ---------- Datos de demostración (preproducción) ----------
    public const string UsuarioSistema = "sistema";
    public static readonly string[] UsuariosDemo = ["cajero.demo", "lavador.demo1", "lavador.demo2"];

    /// <summary>
    /// Carga datos de demostración para probar el sistema en preproducción: tarifas y valores de pago de todas las
    /// combinaciones, productos con existencias, datos del negocio y un cajero y dos lavadores de prueba.
    /// Solo corre con Seed:Demo:Habilitado=true y nunca en Production. Cada bloque se carga solo si su tabla está vacía
    /// (o el usuario no existe), así que reiniciar la aplicación no duplica nada ni pisa lo que se cambió a mano.
    /// La contraseña de los usuarios de prueba viene de Seed:Demo:Contrasena (user-secrets o Key Vault), nunca del código.
    /// </summary>
    /// <returns>true si la carga de demostración estaba habilitada y se ejecutó.</returns>
    public static async Task<bool> SembrarDemoAsync(AppDbContext db, IPasswordHasher<Usuario> hasher, IConfiguration config,
        IHostEnvironment entorno, ILogger logger, DateTime ahoraUtc)
    {
        if (!config.GetValue<bool>("Seed:Demo:Habilitado")) return false;
        if (entorno.IsProduction())
        {
            logger.LogWarning("Seed:Demo:Habilitado está activo en Production: los datos de demostración no se cargan.");
            return false;
        }

        var cargado = new List<string>();

        if (!await db.Combinaciones.AnyAsync())
        {
            var lavados = await db.TiposLavado.ToListAsync();
            var vehiculos = await db.TiposVehiculo.ToListAsync();
            foreach (var l in lavados.Where(l => !l.MontoAlFacturar)) // el personalizado no lleva tarifa ni valor de pago
                foreach (var v in vehiculos)
                {
                    var tarifa = TarifaBase(v.Nombre) * Factor(l.Nombre);
                    db.Combinaciones.Add(new Combinacion
                    {
                        TipoLavadoId = l.Id, TipoVehiculoId = v.Id, Tarifa = tarifa, ValorPago = Math.Round(tarifa * 0.3m, 0),
                    });
                }
            cargado.Add($"{lavados.Count(l => !l.MontoAlFacturar) * vehiculos.Count} combinaciones");
        }

        if (!await db.Productos.AnyAsync())
        {
            (string Nombre, decimal Precio, decimal Costo, int Existencias, bool Exento)[] productos =
            [
                ("Ambientador", 150m, 90m, 20, false),
                ("Cera líquida", 350m, 220m, 10, false),
                ("Shampoo para autos", 250m, 160m, 12, false),
                ("Toalla de microfibra", 200m, 120m, 15, false),
                ("Agua 500 ml", 35m, 18m, 48, true),
            ];
            foreach (var p in productos)
            {
                var producto = new Producto { Nombre = p.Nombre, Precio = p.Precio, Costo = p.Costo, Existencias = p.Existencias, ExentoItbis = p.Exento };
                db.Productos.Add(producto);
                await db.SaveChangesAsync(); // para tener el Id del movimiento
                db.Movimientos.Add(new MovimientoInventario
                {
                    ProductoId = producto.Id, Tipo = TipoMovimiento.Entrada, Cantidad = p.Existencias, Motivo = InventarioService.MotivoInicial,
                    Origen = OrigenMovimiento.Inicial, Usuario = UsuarioSistema, FechaUtc = ahoraUtc,
                });
            }
            cargado.Add($"{productos.Length} productos");
        }

        var negocio = await db.DatosNegocio.FindAsync(DatosNegocio.IdUnico);
        if (negocio is not null && negocio.Direccion is null && negocio.Rnc is null)
        {
            negocio.Direccion = "Av. de Prueba 123, Santo Domingo (preproducción)";
            negocio.Rnc = "000000000";
            negocio.Telefono ??= "809-555-0100";
            cargado.Add("datos del negocio");
        }

        var contrasena = config["Seed:Demo:Contrasena"];
        if (string.IsNullOrEmpty(contrasena) || contrasena.Length < UsuarioService.LongitudMinimaContrasena)
            logger.LogWarning("Falta Seed:Demo:Contrasena (mínimo {Minimo} caracteres): no se crean los usuarios de demostración.",
                UsuarioService.LongitudMinimaContrasena);
        else
        {
            (string Usuario, string Nombre, Rol Rol)[] usuarios =
            [
                (UsuariosDemo[0], "Cajero de Prueba", Rol.Cajero),
                (UsuariosDemo[1], "Lavador de Prueba Uno", Rol.Lavador),
                (UsuariosDemo[2], "Lavador de Prueba Dos", Rol.Lavador),
            ];
            foreach (var u in usuarios)
            {
                if (await db.Usuarios.AnyAsync(x => x.NombreUsuario == u.Usuario)) continue;
                var nuevo = new Usuario { Nombre = u.Nombre, NombreUsuario = u.Usuario, Rol = u.Rol };
                nuevo.PasswordHash = hasher.HashPassword(nuevo, contrasena);
                db.Usuarios.Add(nuevo);
                cargado.Add($"usuario {u.Usuario}");
            }
        }

        if (cargado.Count > 0)
        {
            db.AuditLogs.Add(AuditLog.Nuevo(ahoraUtc, UsuarioSistema, "Demo.Cargar", "Sistema", "demo", null,
                JsonSerializer.Serialize(new { entorno = entorno.EnvironmentName, cargado })));
            await db.SaveChangesAsync();
            logger.LogInformation("Datos de demostración cargados: {Cargado}.", string.Join(", ", cargado));
        }
        return true;
    }

    private static decimal TarifaBase(string vehiculo) => vehiculo switch
    {
        "Motor" => 150m,
        "Carro" => 300m,
        "Camión" => 600m,
        "Autobús" => 800m,
        _ => 300m,
    };

    private static decimal Factor(string lavado) => lavado switch
    {
        "Profundo" => 1.5m,
        "Especial" => 2m,
        _ => 1m,
    };
}
