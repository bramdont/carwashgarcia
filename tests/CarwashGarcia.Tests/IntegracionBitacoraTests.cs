using System.Net;
using System.Text.Json;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>
/// EP-11, HU-68 y HU-69 sobre la aplicación completa: un cambio hecho desde la pantalla aparece en la bitácora con el usuario
/// de la sesión, y los valores se leen sin escapes.
/// </summary>
[Collection(nameof(VisibilidadDeMontos))] // cambia la visibilidad de montos, que es global: no corre en paralelo con EP-10
public class IntegracionBitacoraTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _app;

    public IntegracionBitacoraTests(AppFactory app) => _app = app;

    private async Task<(HttpClient Cliente, string Usuario)> Sesion(Rol rol)
    {
        var usuario = "u" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);
        return (c, usuario);
    }

    [Fact] // CP-HU68-02 desde la pantalla
    public async Task El_cambio_de_visibilidad_hecho_en_pantalla_aparece_en_la_bitacora_con_quien_lo_hizo()
    {
        var (admin, usuario) = await Sesion(Rol.Administrador);
        try
        {
            var r = await Http.PostAsync(admin, "/Lavadores", "/Lavadores?handler=Visibilidad", ("VerMontos", "true"));
            Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);

            var html = await admin.TextoAsync($"/Auditoria?Usuario={usuario}&Accion=Configuracion.Cambiar");
            Assert.Contains("1 registro(s)", html);
            Assert.Contains(ConfiguracionService.LavadoresVenMontos, html);
            Assert.Contains("true", html);
        }
        finally
        {
            _app.Servicio(sp => sp.GetRequiredService<LavadorService>().CambiarVisibilidadMontosAsync(false, "prueba", Rol.Administrador).GetAwaiter().GetResult());
        }
    }

    [Fact] // los acentos se leen en la pantalla aunque el registro los guarde escapados
    public async Task La_bitacora_muestra_los_acentos_como_texto_normal()
    {
        var marca = "acento" + Guid.NewGuid().ToString("N")[..6];
        var nuevo = JsonSerializer.Serialize(new { motivo = "Auditoría del mes" });
        Assert.Contains("\\u00ED", nuevo);
        _app.Servicio(sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            db.AuditLogs.Add(AuditLog.Nuevo(_app.Reloj.Ahora.UtcDateTime, marca, "Factura.Cancelar", "Factura", "7", null, nuevo));
            return db.SaveChanges();
        });
        var (admin, _) = await Sesion(Rol.Administrador);

        var crudo = await (await admin.GetAsync($"/Auditoria?Usuario={marca}")).Content.ReadAsStringAsync();
        var html = System.Net.WebUtility.HtmlDecode(crudo);

        Assert.Contains("Auditoría del mes", html);
        Assert.DoesNotContain("u00ED", html);
    }
}
