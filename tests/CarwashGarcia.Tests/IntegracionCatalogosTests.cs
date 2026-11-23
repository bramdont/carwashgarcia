using System.Net;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>EP-02 sobre la aplicación completa: permisos por URL y flujos de cada pantalla.</summary>
public class IntegracionCatalogosTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _app;
    public IntegracionCatalogosTests(AppFactory app) => _app = app;

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private async Task<HttpClient> Sesion(Rol rol)
    {
        var usuario = "u" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);
        return c;
    }

    /// <summary>Un tipo de lavado nuevo por prueba para que las combinaciones no choquen entre pruebas.</summary>
    private int NuevoLavado() => _app.Servicio(sp =>
    {
        var nombre = "L" + Guid.NewGuid().ToString("N")[..8];
        sp.GetRequiredService<CatalogoService>().CrearTipoLavadoAsync(nombre, false, "test", Rol.Administrador).GetAwaiter().GetResult();
        return sp.GetRequiredService<AppDbContext>().TiposLavado.Single(t => t.Nombre == nombre).Id;
    });

    private Combinacion? Combo(int lavadoId, int vehiculoId = 1) => _app.Servicio(sp =>
        sp.GetRequiredService<AppDbContext>().Combinaciones.AsNoTracking().FirstOrDefault(c => c.TipoLavadoId == lavadoId && c.TipoVehiculoId == vehiculoId));

    private static Task<HttpResponseMessage> GuardarTarifa(HttpClient c, int lavadoId, string campo, string valor, bool modificar) =>
        Http.PostAsync(c, "/Catalogos/Tarifas", "/Catalogos/Tarifas?handler=Guardar",
            ("campo", campo), ("lavadoId", lavadoId.ToString()), ("vehiculoId", "1"), ("valor", valor), ("modificar", modificar ? "true" : "false"));

    // ---------- Permisos por URL (RN-05, HU-07) ----------
    [Fact]
    public async Task El_cajero_ve_tarifas_pero_no_tipos_ni_datos_del_negocio()
    {
        var cajero = await Sesion(Rol.Cajero);
        Assert.Equal(HttpStatusCode.OK, (await cajero.GetAsync("/Catalogos/Tarifas")).StatusCode);
        foreach (var url in new[] { "/Catalogos/Tipos/lavado", "/Catalogos/Tipos/vehiculo", "/Catalogos/Negocio" })
            Assert.StartsWith("/AccesoDenegado", (await cajero.GetAsync(url)).Ruta());

        var menu = await cajero.TextoAsync("/Portal/Cajero");
        Assert.Contains("Tarifas y pagos", menu);
        Assert.DoesNotContain("Tipos de lavado", menu);
        Assert.DoesNotContain("Datos del negocio", menu);
    }

    [Fact]
    public async Task El_lavador_no_entra_a_ningun_catalogo_y_sin_sesion_va_al_login()
    {
        var lavador = await Sesion(Rol.Lavador);
        foreach (var url in new[] { "/Catalogos/Tarifas", "/Catalogos/Tipos/lavado", "/Catalogos/Negocio" })
            Assert.StartsWith("/AccesoDenegado", (await lavador.GetAsync(url)).Ruta());
        Assert.StartsWith("/Login", (await _app.NuevoCliente().GetAsync("/Catalogos/Tarifas")).Ruta());
        Assert.StartsWith("/Login", (await _app.NuevoCliente().GetAsync("/negocio/logo")).Ruta()); // el logo también exige sesión
    }

    [Fact]
    public async Task El_administrador_ve_todo_el_menu_de_catalogos()
    {
        var admin = await Sesion(Rol.Administrador);
        var html = await admin.TextoAsync("/Portal/Administrador");
        foreach (var texto in new[] { "Tarifas y pagos", "Tipos de lavado", "Tipos de vehículo", "Datos del negocio" }) Assert.Contains(texto, html);
        Assert.Contains("Sencillo", await admin.TextoAsync("/Catalogos/Tipos/lavado"));
        Assert.Contains("Autobús", await admin.TextoAsync("/Catalogos/Tipos/vehiculo"));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/Catalogos/Tipos/otro")).StatusCode);
    }

    // ---------- HU-09 y HU-10 por la interfaz ----------
    [Fact]
    public async Task Crear_un_tipo_de_lavado_muestra_el_aviso_de_combinaciones_incompletas()
    {
        var admin = await Sesion(Rol.Administrador);
        var nombre = "Premium" + Guid.NewGuid().ToString("N")[..6];
        var r = await Http.PostAsync(admin, "/Catalogos/Tipos/lavado", "/Catalogos/Tipos/lavado?handler=Crear", ("Nombre", nombre), ("Exento", "true"));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        var html = await admin.TextoAsync("/Catalogos/Tipos/lavado");
        Assert.Contains($"«{nombre}» creado", html);
        Assert.Contains($"{nombre} × Carro: falta tarifa y valor de pago", html);
        Assert.Contains("checked", html);
        Assert.DoesNotContain("falta tarifa", await admin.TextoAsync("/Catalogos/Tipos/lavado")); // el aviso se muestra una sola vez
    }

    [Fact]
    public async Task Crear_un_tipo_de_vehiculo_valida_el_nombre_y_avisa_de_las_combinaciones()
    {
        var admin = await Sesion(Rol.Administrador);
        var vacio = await Http.PostAsync(admin, "/Catalogos/Tipos/vehiculo", "/Catalogos/Tipos/vehiculo?handler=Crear", ("Nombre", ""));
        Assert.Contains("El nombre del tipo de vehículo es obligatorio.", await vacio.Content.TextoAsync());
        var dup = await Http.PostAsync(admin, "/Catalogos/Tipos/vehiculo", "/Catalogos/Tipos/vehiculo?handler=Crear", ("Nombre", "CARRO"));
        Assert.Contains("Ya existe un tipo de vehículo con ese nombre.", await dup.Content.TextoAsync());

        var nombre = "Tractor" + Guid.NewGuid().ToString("N")[..6];
        await Http.PostAsync(admin, "/Catalogos/Tipos/vehiculo", "/Catalogos/Tipos/vehiculo?handler=Crear", ("Nombre", nombre));
        Assert.Contains($"Sencillo × {nombre}: falta tarifa y valor de pago", await admin.TextoAsync("/Catalogos/Tipos/vehiculo"));
    }

    [Fact]
    public async Task Editar_un_tipo_de_lavado_por_la_interfaz_cambia_la_marca_de_ITBIS()
    {
        var admin = await Sesion(Rol.Administrador);
        var id = NuevoLavado();
        var r = await Http.PostAsync(admin, "/Catalogos/Tipos/lavado", $"/Catalogos/Tipos/lavado?handler=Editar&id={id}", ("nombreEdit", "Renombrado" + id), ("exentoEdit", "true"));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        var t = _app.Servicio(sp => sp.GetRequiredService<AppDbContext>().TiposLavado.AsNoTracking().Single(x => x.Id == id));
        Assert.Equal(("Renombrado" + id, true), (t.Nombre, t.ExentoItbis));
    }

    // ---------- HU-11 a HU-15 por la interfaz ----------
    [Fact]
    public async Task El_cajero_registra_tarifa_y_valor_de_pago_y_la_combinacion_queda_completa()
    {
        var cajero = await Sesion(Rol.Cajero);
        var id = NuevoLavado();
        Assert.Equal(HttpStatusCode.Redirect, (await GuardarTarifa(cajero, id, "Tarifa", "275.50", modificar: false)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await GuardarTarifa(cajero, id, "ValorPago", "80", modificar: false)).StatusCode);
        var c = Combo(id)!;
        Assert.Equal((275.50m, 80m), (c.Tarifa, c.ValorPago));
        Assert.Contains("RD$ 275.50", await cajero.TextoAsync("/Catalogos/Tarifas"));
    }

    [Fact] // CL-28: si el cajero intenta modificar, se rechaza
    public async Task Si_el_cajero_intenta_modificar_una_tarifa_se_rechaza_y_no_cambia()
    {
        var cajero = await Sesion(Rol.Cajero);
        var id = NuevoLavado();
        await GuardarTarifa(cajero, id, "Tarifa", "100", modificar: false);
        var r = await GuardarTarifa(cajero, id, "Tarifa", "999", modificar: true);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode); // se queda en la página con el error
        Assert.Contains("Solo el administrador puede realizar esta operación.", await r.Content.TextoAsync());
        Assert.Equal(100m, Combo(id)!.Tarifa);
    }

    [Fact]
    public async Task El_administrador_modifica_y_el_filtro_de_incompletas_funciona()
    {
        var admin = await Sesion(Rol.Administrador);
        var id = NuevoLavado();
        await GuardarTarifa(admin, id, "Tarifa", "100", modificar: false);
        Assert.Equal(HttpStatusCode.Redirect, (await GuardarTarifa(admin, id, "Tarifa", "150,25", modificar: true)).StatusCode);
        Assert.Equal(150.25m, Combo(id)!.Tarifa);

        var incompletas = await admin.TextoAsync("/Catalogos/Tarifas?Incompletas=true");
        Assert.Contains("Falta: valor de pago", incompletas); // HU-15: indica qué falta
        var mal = await GuardarTarifa(admin, id, "ValorPago", "abc", modificar: false);
        Assert.Contains("Escriba un monto mayor que cero", await mal.Content.TextoAsync());
    }

    // ---------- HU-16 ----------
    [Fact]
    public async Task El_administrador_sube_el_logo_y_cualquier_usuario_con_sesion_lo_ve()
    {
        var admin = await Sesion(Rol.Administrador);
        var token = await Http.TokenAsync(admin, "/Catalogos/Negocio");
        HttpContent Formulario(byte[] bytes, string nombreArchivo, string direccion, string rnc) => new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent(direccion), "Direccion" },
            { new StringContent(rnc), "Rnc" },
            { new ByteArrayContent(bytes), "Logo", nombreArchivo },
        };

        // un archivo que no es imagen se rechaza
        var malo = await admin.PostAsync("/Catalogos/Negocio", Formulario("<svg/>"u8.ToArray(), "logo.svg", "Calle 1", "123456789"));
        Assert.Equal(HttpStatusCode.OK, malo.StatusCode);
        Assert.Contains("PNG o JPG", await malo.Content.TextoAsync());

        var ok = await admin.PostAsync("/Catalogos/Negocio", Formulario(Png, "logo.png", "Av. Central 5", "131-12345-6"));
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        var pagina = await admin.TextoAsync("/Catalogos/Negocio");
        Assert.Contains("Av. Central 5", pagina);
        Assert.Contains("131123456", pagina);

        var cajero = await Sesion(Rol.Cajero);
        var logo = await cajero.GetAsync("/negocio/logo");
        Assert.Equal(HttpStatusCode.OK, logo.StatusCode);
        Assert.Equal("image/png", logo.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Png, await logo.Content.ReadAsByteArrayAsync());
    }
}
