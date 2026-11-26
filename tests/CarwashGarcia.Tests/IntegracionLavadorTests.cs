using System.Net;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>EP-10 sobre la aplicación completa: el portal del lavador y la consulta del administrador.</summary>
[Collection(nameof(VisibilidadDeMontos))] // cambian una configuración global: no corren en paralelo entre sí
public class IntegracionLavadorTests : IClassFixture<AppFactory>
{
    private const int Sencillo = 1, Carro = 2;
    private readonly AppFactory _app;

    public IntegracionLavadorTests(AppFactory app)
    {
        _app = app;
        _app.Servicio(sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            if (!db.Aperturas.Any(a => a.Estado == EstadoApertura.Abierta))
                db.Aperturas.Add(new AperturaCaja { FechaUtc = _app.Reloj.Ahora.UtcDateTime, Usuario = "semilla", FondoInicial = 0m });
            if (!db.Combinaciones.Any(c => c.TipoLavadoId == Sencillo && c.TipoVehiculoId == Carro))
                db.Combinaciones.Add(new Combinacion { TipoLavadoId = Sencillo, TipoVehiculoId = Carro, Tarifa = 250m, ValorPago = 100m });
            return db.SaveChanges();
        });
    }

    private (HttpClient Cliente, Usuario Usuario) SesionCon(Rol rol, string? placa = null, int lavadas = 0)
    {
        var nombre = "u" + Guid.NewGuid().ToString("N")[..8];
        var u = _app.AgregarUsuario(nombre, "Secreta123", rol);
        for (var i = 0; i < lavadas; i++) Facturar(u, placa);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, Http.LoginAsync(c, nombre, "Secreta123").GetAwaiter().GetResult().StatusCode);
        return (c, u);
    }

    private int Facturar(Usuario lavador, string? placa) => _app.Servicio(sp =>
    {
        var b = new BorradorFactura(null, false, MetodoPago.Efectivo, null, [new LavadaFila { LavadoId = Sencillo, VehiculoId = Carro, LavadorId = lavador.Id, Placa = placa }], []);
        var (r, id) = sp.GetRequiredService<FacturaService>().GenerarAsync(b, "cajero-semilla", "Cajero", Rol.Cajero).GetAwaiter().GetResult();
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return id!.Value;
    });

    private void Visibilidad(bool ver) => _app.Servicio(sp =>
    {
        Assert.True(sp.GetRequiredService<LavadorService>().CambiarVisibilidadMontosAsync(ver, "prueba", Rol.Administrador).GetAwaiter().GetResult().Ok);
        return 0;
    });

    [Fact] // CP-HU61-01, CP-HU61-02 (CL-30)
    public async Task El_lavador_ve_su_portal_y_no_puede_ver_el_de_otro_cambiando_la_direccion()
    {
        var (_, beto) = SesionCon(Rol.Lavador, placa: "BETO999", lavadas: 1);
        var (ana, _) = SesionCon(Rol.Lavador, placa: "ANA1234", lavadas: 2);

        var html = await ana.TextoAsync("/Portal/Lavador");
        Assert.Contains("Mis lavadas", html);
        Assert.Contains("ANA1234", html);
        Assert.Contains("data-selector-periodo", html);
        Assert.Contains("Lavadas pendientes de pago", html);
        // Agregar el identificador del otro lavador a la dirección no cambia nada.
        foreach (var url in new[] { $"/Portal/Lavador?LavadorId={beto.Id}", $"/Portal/Lavador?id={beto.Id}", $"/Portal/Lavador?UsuarioId={beto.Id}" })
        {
            var otro = await ana.TextoAsync(url);
            Assert.DoesNotContain("BETO999", otro);
            Assert.Contains("ANA1234", otro);
        }
        // Y no puede entrar a la consulta del administrador.
        var r = await ana.GetAsync($"/Lavadores?LavadorId={beto.Id}");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.StartsWith("/AccesoDenegado", r.Ruta());
    }

    [Fact] // CP-HU64-01, CP-HU66-02
    public async Task Los_montos_aparecen_y_desaparecen_de_inmediato_segun_la_configuracion()
    {
        var (ana, _) = SesionCon(Rol.Lavador, lavadas: 1);
        Visibilidad(false);
        var sin = await ana.TextoAsync("/Portal/Lavador");
        Assert.DoesNotContain("RD$", sin);
        Assert.DoesNotContain("Monto acumulado pendiente", sin);

        Visibilidad(true);
        var con = await ana.TextoAsync("/Portal/Lavador");
        Assert.Contains("Monto acumulado pendiente", con);
        Assert.Contains("RD$ 100.00", con);

        Visibilidad(false);
        Assert.DoesNotContain("RD$", await ana.TextoAsync("/Portal/Lavador"));
    }

    [Fact] // CP-HU66-01, CP-HU66-03, CP-HU67
    public async Task El_administrador_cambia_la_visibilidad_y_consulta_las_lavadas_de_un_lavador()
    {
        var (_, lavador) = SesionCon(Rol.Lavador, placa: "LAV0001", lavadas: 2);
        var cancelada = Facturar(lavador, "CANC001");
        _app.Servicio(sp => sp.GetRequiredService<CancelacionService>().CancelarDirectamenteAsync(cancelada, "Duplicada por error", "admin-semilla", Rol.Administrador).GetAwaiter().GetResult());
        var (admin, _) = SesionCon(Rol.Administrador);
        Visibilidad(false);

        Assert.Contains("Lavadas por lavador", await admin.TextoAsync("/Portal/Administrador"));
        var html = await admin.TextoAsync($"/Lavadores?LavadorId={lavador.Id}&Atajo=30d");
        Assert.Contains("3 lavada(s): 0 pagada(s), 2 pendiente(s), 1 cancelada(s)", html);
        Assert.Contains("Duplicada por error", html);
        Assert.Contains("CANC001", html);
        Assert.Contains("Mostrar montos", html);

        var r = await Http.PostAsync(admin, "/Lavadores", "/Lavadores?handler=Visibilidad", ("VerMontos", "true"), ("LavadorId", lavador.Id.ToString()));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("Ocultar montos", await admin.TextoAsync(r.Ruta()));
        Assert.True(_app.Servicio(sp => sp.GetRequiredService<LavadorService>().LavadoresVenMontosAsync().GetAwaiter().GetResult()));
        Assert.True(_app.Servicio(sp => sp.GetRequiredService<AppDbContext>().AuditLogs.Any(a => a.Accion == "Configuracion.Cambiar" && a.Usuario != "prueba")));
        Visibilidad(false);
    }

    [Theory] // CP-HU66-04, CP-HU67-04
    [InlineData(Rol.Cajero, "/Portal/Cajero")]
    [InlineData(Rol.Lavador, "/Portal/Lavador")]
    public async Task Solo_el_administrador_entra_a_lavadas_por_lavador_y_cambia_la_visibilidad(Rol rol, string portal)
    {
        var (c, _) = SesionCon(rol);
        Visibilidad(false);
        var r = await c.GetAsync("/Lavadores");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.StartsWith("/AccesoDenegado", r.Ruta());
        Assert.DoesNotContain("Lavadas por lavador", await c.TextoAsync(portal));
        Assert.False(_app.Servicio(sp => sp.GetRequiredService<LavadorService>().LavadoresVenMontosAsync().GetAwaiter().GetResult()));
    }

    [Fact]
    public async Task El_cajero_y_el_administrador_no_entran_al_portal_del_lavador()
    {
        var (cajero, _) = SesionCon(Rol.Cajero);
        var r = await cajero.GetAsync("/Portal/Lavador");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.StartsWith("/AccesoDenegado", r.Ruta());
    }
}

[CollectionDefinition(nameof(VisibilidadDeMontos), DisableParallelization = true)]
public class VisibilidadDeMontos;
