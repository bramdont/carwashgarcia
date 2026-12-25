using System.Net;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>HU-104 y HU-105 sobre la aplicación completa: permisos por URL, registro y vuelta a la factura.</summary>
public class IntegracionClientesTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _app;

    public IntegracionClientesTests(AppFactory app)
    {
        _app = app;
        Leer(db =>
        {
            if (db.Aperturas.Any(a => a.Estado == EstadoApertura.Abierta)) return 0;
            db.Aperturas.Add(new AperturaCaja { FechaUtc = _app.Reloj.Ahora.UtcDateTime, Usuario = "semilla" });
            return db.SaveChanges();
        });
    }

    private T Leer<T>(Func<AppDbContext, T> f) => _app.Servicio(sp => f(sp.GetRequiredService<AppDbContext>()));
    private static string Telefono() => "809" + Random.Shared.Next(1000000, 9999999);

    private async Task<HttpClient> Sesion(Rol rol)
    {
        var usuario = "u" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        await Http.LoginAsync(c, usuario, "Secreta123");
        return c;
    }

    [Fact]
    public async Task El_lavador_solo_registra_y_no_ve_la_lista_ni_edita()
    {
        var id = Leer(db => Prueba.Cliente(db, "Privado", "809-555-7788"));
        var lavador = await Sesion(Rol.Lavador);
        foreach (var url in new[] { "/Clientes", $"/Clientes/Editar/{id}" })
            Assert.StartsWith("/AccesoDenegado", (await lavador.GetAsync(url)).Ruta());
        Assert.DoesNotContain("href=\"/Clientes\"", await lavador.TextoAsync("/Portal/Lavador"));

        var facturar = await lavador.TextoAsync("/Facturar");
        Assert.Contains("termina en 7788", facturar);
        Assert.DoesNotContain("809-555-7788", facturar);

        var r = await Http.PostAsync(lavador, "/Clientes/Crear", "/Clientes/Crear", ("Nombre", "Del Lavador"), ("Telefono", Telefono()));
        Assert.Contains("factura=True", r.Ruta(), StringComparison.OrdinalIgnoreCase); // él siempre vuelve a la factura
    }

    [Fact]
    public async Task Cajero_y_administrador_administran_clientes_y_solo_el_segundo_da_de_baja()
    {
        var id = Leer(db => Prueba.Cliente(db, "Para Editar", "809-555-6601"));
        var cajero = await Sesion(Rol.Cajero);
        var admin = await Sesion(Rol.Administrador);
        foreach (var c in new[] { cajero, admin })
        {
            Assert.Contains("href=\"/Clientes\"", await c.TextoAsync("/Facturas"));
            Assert.Contains("Para Editar", await c.TextoAsync("/Clientes"));
        }
        Assert.DoesNotContain("Dar de baja a", await cajero.TextoAsync("/Clientes"));
        await Http.PostAsync(cajero, "/Clientes", $"/Clientes?handler=Estado&id={id}&activo=False");
        Assert.True(Leer(db => db.Clientes.AsNoTracking().Single(c => c.Id == id).Activo));

        await Http.PostAsync(cajero, $"/Clientes/Editar/{id}", $"/Clientes/Editar/{id}", ("Nombre", "Editado"), ("Telefono", "809-555-6602"));
        Assert.Contains("Cambios guardados en «Editado».", await cajero.TextoAsync("/Clientes"));
        await Http.PostAsync(admin, "/Clientes", $"/Clientes?handler=Estado&id={id}&activo=False");
        Assert.DoesNotContain("Editado", await cajero.TextoAsync("/Facturar"));
        Assert.Contains("Editado", await cajero.TextoAsync("/Clientes?Bajas=true"));
        Assert.Equal(HttpStatusCode.NotFound, (await cajero.GetAsync("/Clientes/Editar/999999")).StatusCode);
    }

    [Fact] // HU-105
    public async Task Desde_la_factura_el_registro_ofrece_volver_con_el_cliente_elegido()
    {
        var cajero = await Sesion(Rol.Cajero);
        Assert.Contains("href=\"/Clientes/Crear?factura=true\"", await cajero.TextoAsync("/Facturar"));
        var r = await Http.PostAsync(cajero, "/Clientes/Crear?factura=true", "/Clientes/Crear", ("Factura", "true"), ("Nombre", "Vuelve"), ("Telefono", Telefono()));
        var id = Leer(db => db.Clientes.Single(c => c.Nombre == "Vuelve").Id);
        var registrado = await cajero.TextoAsync(r.Ruta());
        Assert.Contains("Volver a la factura", registrado);
        Assert.Contains($"href=\"/Facturar?cliente={id}\"", registrado);
        Assert.Matches($"<option value=\"{id}\" selected", await cajero.TextoAsync($"/Facturar?cliente={id}"));
        Assert.DoesNotMatch("<option value=\"\\d+\" selected[^>]*data-nombre", await cajero.TextoAsync("/Facturar")); // sin elegir: Cliente general
    }

    [Fact] // CL-75
    public async Task Si_el_telefono_ya_es_de_alguien_se_ofrece_usar_a_ese_cliente()
    {
        var tel = Telefono();
        var id = Leer(db => Prueba.Cliente(db, "Ya Estaba", $"{tel[..3]}-{tel[3..6]}-{tel[6..]}"));
        var cajero = await Sesion(Rol.Cajero);
        (string, string)[] datos = [("Factura", "true"), ("Nombre", "Otra Persona"), ("Telefono", tel)];
        var html = await (await Http.PostAsync(cajero, "/Clientes/Crear", "/Clientes/Crear", datos)).Content.TextoAsync();
        Assert.Contains("Ese teléfono ya es de «Ya Estaba»", html);
        Assert.Contains($"href=\"/Facturar?cliente={id}\"", html);
        Assert.Contains("Es otra persona que comparte ese teléfono", html);
        Assert.Equal(HttpStatusCode.Redirect, (await Http.PostAsync(cajero, "/Clientes/Crear", "/Clientes/Crear", [.. datos, ("OtraPersona", "true")])).StatusCode);
    }
}
