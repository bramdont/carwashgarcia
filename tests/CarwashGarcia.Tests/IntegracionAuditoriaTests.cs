using System.Net;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>EP-11, HU-70 (SCRUM-259) sobre la aplicación completa: permisos por URL, menú, filtros y paginación.</summary>
public class IntegracionAuditoriaTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _app;

    public IntegracionAuditoriaTests(AppFactory app) => _app = app;

    private async Task<HttpClient> Sesion(Rol rol)
    {
        var usuario = "u" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);
        return c;
    }

    private void Registrar(params AuditLog[] logs) => _app.Servicio(sp =>
    {
        var db = sp.GetRequiredService<AppDbContext>();
        db.AuditLogs.AddRange(logs);
        return db.SaveChanges();
    });

    [Fact] // criterio 1
    public async Task El_cajero_y_el_lavador_no_entran_a_la_bitacora_ni_la_ven_en_el_menu()
    {
        foreach (var (rol, portal) in new[] { (Rol.Cajero, "/Portal/Cajero"), (Rol.Lavador, "/Portal/Lavador") })
        {
            var c = await Sesion(rol);
            var r = await c.GetAsync("/Auditoria");
            Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
            Assert.StartsWith("/AccesoDenegado", r.Ruta());
            Assert.DoesNotContain("Bitácora de auditoría", await c.TextoAsync(portal));
        }
    }

    [Fact]
    public async Task Sin_sesion_redirige_al_login()
    {
        var r = await _app.NuevoCliente().GetAsync("/Auditoria");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.StartsWith("/Login", r.Ruta());
    }

    [Fact] // criterios 1 y 2
    public async Task El_administrador_ve_la_bitacora_en_su_panel_y_la_filtra()
    {
        var marca = "int" + Guid.NewGuid().ToString("N")[..6];
        var ahora = _app.Reloj.Ahora.UtcDateTime;
        Registrar(
            AuditLog.Nuevo(ahora, marca, "Producto.CambiarPrecio", "Producto", "41", """{"precio":100}""", """{"precio":125}"""),
            AuditLog.Nuevo(ahora.AddMinutes(1), marca, "Caja.Abrir", "AperturaCaja", "9", null, """{"fondo":500}"""));

        var c = await Sesion(Rol.Administrador);
        Assert.Contains("Bitácora de auditoría", await c.TextoAsync("/Portal/Administrador"));

        var html = await c.TextoAsync($"/Auditoria?Usuario={marca}");
        Assert.Contains("2 registro(s)", html);
        Assert.Contains("Producto.CambiarPrecio", html);
        Assert.Contains("""{"precio":125}""", html);

        var filtrado = await c.TextoAsync($"/Auditoria?Usuario={marca}&Entidad=AperturaCaja");
        Assert.Contains("1 registro(s)", filtrado);
        Assert.Contains("#9", filtrado);
        Assert.DoesNotContain("#41", filtrado);
    }

    [Fact]
    public async Task Un_rango_de_fechas_invertido_muestra_el_error()
    {
        var c = await Sesion(Rol.Administrador);
        var html = await c.TextoAsync("/Auditoria?Desde=2026-03-10&Hasta=2026-03-01");
        Assert.Contains("La fecha inicial no puede ser posterior a la final.", html);
    }

    [Fact]
    public async Task Pagina_los_resultados_conservando_los_filtros()
    {
        var marca = "pag" + Guid.NewGuid().ToString("N")[..6];
        var ahora = _app.Reloj.Ahora.UtcDateTime;
        Registrar(Enumerable.Range(0, 55).Select(i => AuditLog.Nuevo(ahora.AddSeconds(-i), marca, "Prueba.Lote", "Prueba", i.ToString(), null, null)).ToArray());

        var c = await Sesion(Rol.Administrador);
        var p1 = await c.TextoAsync($"/Auditoria?Usuario={marca}");
        Assert.Contains("55 registro(s) · página 1 de 2", p1);
        Assert.Contains($"Usuario={marca}", p1); // el enlace a la página siguiente conserva el filtro
        Assert.Contains("p=2", p1);

        var p2 = await c.TextoAsync($"/Auditoria?Usuario={marca}&p=2");
        Assert.Contains("página 2 de 2", p2);
    }
}
