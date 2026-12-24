using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace CarwashGarcia.Tests;

/// <summary>Carga de datos de demostración para preproducción (Seed:Demo).</summary>
public class DemoSeederTests
{
    private sealed class Entorno(string nombre) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = nombre;
        public string ApplicationName { get; set; } = "CarwashGarcia.Web";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static IConfiguration Config(bool habilitado, string? contrasena = "Demo12345") =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Seed:Demo:Habilitado"] = habilitado.ToString(),
            ["Seed:Demo:Contrasena"] = contrasena,
        }).Build();

    private static Task<bool> SembrarAsync(BaseDatos b, IConfiguration config, string entorno = "Staging") =>
        DbSeeder.SembrarDemoAsync(b.Db, b.Hasher, config, new Entorno(entorno), NullLogger.Instance, b.Reloj.GetUtcNow().UtcDateTime);

    [Fact]
    public async Task En_preproduccion_carga_tarifas_productos_negocio_y_usuarios_de_prueba()
    {
        using var b = new BaseDatos();
        Assert.True(await SembrarAsync(b, Config(true)));

        var combinaciones = await b.Db.Combinaciones.ToListAsync();
        Assert.Equal(4 * 4, combinaciones.Count); // todas las combinaciones de los tipos iniciales
        var libre = (await b.Db.TiposLavado.SingleAsync(t => t.MontoAlFacturar)).Id;
        Assert.All(combinaciones, c => { Assert.Equal(c.TipoLavadoId == libre, c.Tarifa is null); Assert.True(c.ValorPago > 0); }); // todas completas; el personalizado no lleva tarifa

        var productos = await b.Db.Productos.ToListAsync();
        Assert.Equal(5, productos.Count);
        var movimientos = await b.Db.Movimientos.ToListAsync();
        Assert.All(productos, p => Assert.Equal(p.Existencias, movimientos.Where(m => m.ProductoId == p.Id && m.Origen == OrigenMovimiento.Inicial).Sum(m => m.Cantidad)));

        var negocio = await b.Db.DatosNegocio.SingleAsync();
        Assert.NotNull(negocio.Direccion);
        Assert.NotNull(negocio.Rnc);

        var usuarios = await b.Db.Usuarios.Where(u => DbSeeder.UsuariosDemo.Contains(u.NombreUsuario)).ToListAsync();
        Assert.Equal(DbSeeder.UsuariosDemo.Length, usuarios.Count);
        Assert.Single(usuarios, u => u.Rol == Rol.Cajero);
        Assert.Equal(2, usuarios.Count(u => u.Rol == Rol.Lavador));

        // La contraseña configurada sirve para iniciar sesión.
        Assert.Equal(ResultadoLogin.Ok, (await b.Auth.AutenticarAsync("cajero.demo", "Demo12345")).Resultado);
        Assert.Single(await b.Db.AuditLogs.Where(a => a.Accion == "Demo.Cargar").ToListAsync());
    }

    [Fact]
    public async Task Cargar_dos_veces_no_duplica_nada()
    {
        using var b = new BaseDatos();
        await SembrarAsync(b, Config(true));
        await SembrarAsync(b, Config(true));

        Assert.Equal(16, await b.Db.Combinaciones.CountAsync());
        Assert.Equal(5, await b.Db.Productos.CountAsync());
        Assert.Equal(5, await b.Db.Movimientos.CountAsync());
        Assert.Equal(3, await b.Db.Usuarios.CountAsync(u => DbSeeder.UsuariosDemo.Contains(u.NombreUsuario)));
        Assert.Single(await b.Db.AuditLogs.Where(a => a.Accion == "Demo.Cargar").ToListAsync()); // la segunda vez no había nada que cargar
    }

    [Fact]
    public async Task No_pisa_tarifas_ni_productos_que_ya_existen()
    {
        using var b = new BaseDatos();
        b.Db.Combinaciones.Add(new Combinacion { TipoLavadoId = 1, TipoVehiculoId = 1, Tarifa = 999m });
        b.Db.Productos.Add(new Producto { Nombre = "Propio", Precio = 1m });
        await b.Db.SaveChangesAsync();

        await SembrarAsync(b, Config(true));

        Assert.Equal(999m, (await b.Db.Combinaciones.SingleAsync()).Tarifa);
        Assert.Equal("Propio", (await b.Db.Productos.SingleAsync()).Nombre);
    }

    [Theory]
    [InlineData(false, "Staging")]   // deshabilitado
    [InlineData(true, "Production")] // nunca en producción, aunque se habilite por error
    public async Task No_carga_nada_si_esta_deshabilitado_o_en_produccion(bool habilitado, string entorno)
    {
        using var b = new BaseDatos();
        Assert.False(await SembrarAsync(b, Config(habilitado), entorno));

        Assert.Equal(0, await b.Db.Combinaciones.CountAsync());
        Assert.Equal(0, await b.Db.Productos.CountAsync());
        Assert.Equal(0, await b.Db.Usuarios.CountAsync());
        Assert.Null((await b.Db.DatosNegocio.SingleAsync()).Direccion);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("corta")] // menos de 8 caracteres
    public async Task Sin_contrasena_valida_carga_los_catalogos_pero_no_los_usuarios(string? contrasena)
    {
        using var b = new BaseDatos();
        await SembrarAsync(b, Config(true, contrasena));

        Assert.Equal(16, await b.Db.Combinaciones.CountAsync());
        Assert.Equal(0, await b.Db.Usuarios.CountAsync());
    }
}
