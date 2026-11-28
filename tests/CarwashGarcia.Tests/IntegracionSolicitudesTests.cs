using System.Net;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>EP-08 sobre la aplicación completa: indicador del administrador (HU-52), contador del menú y "Mis solicitudes y cierres" (HU-53).</summary>
public class IntegracionSolicitudesTests : IClassFixture<AppFactory>
{
    private const int Sencillo = 1, Carro = 2;
    private readonly AppFactory _app;

    public IntegracionSolicitudesTests(AppFactory app)
    {
        _app = app;
        Servicio(db =>
        {
            if (!db.Aperturas.Any(a => a.Estado == EstadoApertura.Abierta))
                db.Aperturas.Add(new AperturaCaja { FechaUtc = _app.Reloj.Ahora.UtcDateTime, Usuario = "semilla", FondoInicial = 0m });
            if (!db.Combinaciones.Any(c => c.TipoLavadoId == Sencillo && c.TipoVehiculoId == Carro))
                db.Combinaciones.Add(new Combinacion { TipoLavadoId = Sencillo, TipoVehiculoId = Carro, Tarifa = 250m, ValorPago = 100m });
            db.SaveChanges();
        });
    }

    private void Servicio(Action<AppDbContext> accion) => _app.Servicio(sp => { accion(sp.GetRequiredService<AppDbContext>()); return 0; });
    private T Leer<T>(Func<AppDbContext, T> f) => _app.Servicio(sp => f(sp.GetRequiredService<AppDbContext>()));

    private async Task<(HttpClient Cliente, string Usuario)> Sesion(Rol rol)
    {
        var usuario = "u" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);
        return (c, usuario);
    }

    private Factura NuevaFactura() => _app.Servicio(sp =>
    {
        var lavador = _app.AgregarUsuario("l" + Guid.NewGuid().ToString("N")[..8], "Secreta123", Rol.Lavador);
        var lavadas = new[] { new LavadaFila { LavadoId = Sencillo, VehiculoId = Carro, LavadorId = lavador.Id } };
        var (r, id) = sp.GetRequiredService<FacturaService>()
            .GenerarAsync(new BorradorFactura(null, false, MetodoPago.Efectivo, null, lavadas, []), "cajero-semilla", "Cajero Semilla", Rol.Cajero)
            .GetAwaiter().GetResult();
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return sp.GetRequiredService<AppDbContext>().Facturas.AsNoTracking().Single(f => f.Id == id);
    });

    private static Task<HttpResponseMessage> Post(HttpClient c, int facturaId, string handler, params (string, string)[] campos) =>
        Http.PostAsync(c, $"/Facturas/Detalle/{facturaId}", $"/Facturas/Detalle/{facturaId}?handler={handler}", campos);

    private async Task<Factura> SolicitarDesdePantalla(HttpClient cajero)
    {
        var f = NuevaFactura();
        Assert.Equal(HttpStatusCode.Redirect, (await Post(cajero, f.Id, "Solicitar")).StatusCode);
        return f;
    }

    private int SolicitudDe(Factura f) => Leer(db => db.SolicitudesCancelacion.Single(s => s.FacturaId == f.Id && s.Estado == EstadoSolicitud.Pendiente).Id);

    /// <summary>Deja sin pendientes la base compartida de esta clase, para que el conteo del indicador sea exacto.</summary>
    private void SinPendientes() => Servicio(db =>
    {
        foreach (var s in db.SolicitudesCancelacion.Where(s => s.Estado == EstadoSolicitud.Pendiente))
        {
            s.Estado = EstadoSolicitud.Rechazada;
            s.ResueltaPor = "limpieza";
            s.FechaResolucionUtc = _app.Reloj.Ahora.UtcDateTime;
        }
        db.SaveChanges();
        Assert.False(db.Cierres.Any(c => c.Estado == EstadoCierre.Pendiente));
    });

    [Fact] // CP-HU52-01 y CP-HU52-02
    public async Task CP_HU52_01_02_el_indicador_y_el_contador_del_menu_siguen_las_solicitudes_pendientes()
    {
        SinPendientes();
        var (admin, _) = await Sesion(Rol.Administrador);
        var (cajero, _) = await Sesion(Rol.Cajero);

        var panel = await admin.TextoAsync("/Portal/Administrador");
        Assert.DoesNotContain("indicador-solicitudes", panel); // 0 pendientes: sin indicador
        Assert.DoesNotContain("contador-bandeja", panel);
        Assert.Contains("Cancelaciones <b>0</b>", panel); // DSH-05 del dashboard

        await SolicitarDesdePantalla(cajero);
        panel = await admin.TextoAsync("/Portal/Administrador");
        // En el Panel de administración el indicador de HU-52 es la tarjeta DSH-05 del dashboard (HU-76 CA-9, v15).
        Assert.DoesNotContain("espera su decisión", panel);
        Assert.Contains("Cancelaciones <b>1</b>", panel);
        Assert.Contains("title=\"Solicitudes y cierres pendientes\">1</span>", panel);

        var segunda = await SolicitarDesdePantalla(cajero);
        panel = await admin.TextoAsync("/Portal/Administrador");
        Assert.Contains("Cancelaciones <b>2</b>", panel);
        Assert.Contains("title=\"Solicitudes y cierres pendientes\">2</span>", panel);
        // El contador del menú se ve también en otras pantallas del administrador.
        Assert.Contains("title=\"Solicitudes y cierres pendientes\">2</span>", await admin.TextoAsync("/Facturas"));

        var r = await Post(admin, segunda.Id, "Rechazar", ("solicitudId", SolicitudDe(segunda).ToString()), ("Motivo", ""));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        panel = await admin.TextoAsync("/Portal/Administrador");
        Assert.Contains("Cancelaciones <b>1</b>", panel);
        Assert.Contains("title=\"Solicitudes y cierres pendientes\">1</span>", panel);
    }

    [Fact] // CP-HU52-03
    public async Task CP_HU52_03_el_cajero_no_ve_el_indicador_ni_el_contador()
    {
        var (cajero, _) = await Sesion(Rol.Cajero);
        await SolicitarDesdePantalla(cajero);

        var panel = await cajero.TextoAsync("/Portal/Cajero");

        Assert.DoesNotContain("indicador-solicitudes", panel);
        Assert.DoesNotContain("contador-bandeja", panel);
        Assert.DoesNotContain("espera su decisión", panel);
    }

    [Fact] // CP-HU53-01, CP-HU53-02 y CP-HU53-03 desde la pantalla
    public async Task CP_HU53_el_cajero_ve_sus_solicitudes_con_estado_fecha_de_resolucion_y_motivo_y_no_las_de_otros()
    {
        var (cajero, _) = await Sesion(Rol.Cajero);
        var (otro, _) = await Sesion(Rol.Cajero);
        var (admin, usuarioAdmin) = await Sesion(Rol.Administrador);
        var rechazada = await SolicitarDesdePantalla(cajero);
        var pendiente = await SolicitarDesdePantalla(cajero);
        var ajena = await SolicitarDesdePantalla(otro);
        var r = await Post(admin, rechazada.Id, "Rechazar", ("solicitudId", SolicitudDe(rechazada).ToString()), ("Motivo", "La factura es válida"));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);

        Assert.Contains("Mis solicitudes y cierres", await cajero.TextoAsync("/Portal/Cajero")); // en el menú del cajero
        var html = await cajero.TextoAsync("/MisSolicitudes");

        Assert.Contains($"Factura {rechazada.NumeroFormato}", html);
        Assert.Contains($"Factura {pendiente.NumeroFormato}", html);
        Assert.DoesNotContain($"Factura {ajena.NumeroFormato}", html);
        Assert.Contains("Rechazada", html);
        Assert.Contains("Pendiente", html);
        Assert.Contains("La factura es válida", html);
        Assert.Contains($"por {usuarioAdmin}", html);
        Assert.Contains(_app.Reloj.Ahora.UtcDateTime.ToLocalTime().ToString("dd/MM/yyyy HH:mm"), html);
        Assert.Contains($"/Facturas/Detalle/{rechazada.Id}", html);
    }

    [Fact] // HU-53: sin solicitudes se muestra el aviso vacío; el lavador no entra
    public async Task Mis_solicitudes_vacia_y_permisos()
    {
        var (cajero, _) = await Sesion(Rol.Cajero);
        Assert.Contains("Aún no ha solicitado cancelaciones ni enviado cierres de caja.", await cajero.TextoAsync("/MisSolicitudes"));

        var (admin, _) = await Sesion(Rol.Administrador);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/MisSolicitudes")).StatusCode);

        var (lavador, _) = await Sesion(Rol.Lavador);
        var r = await lavador.GetAsync("/MisSolicitudes");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.StartsWith("/AccesoDenegado", r.Ruta());
        Assert.DoesNotContain("Mis solicitudes y cierres", await lavador.TextoAsync("/Portal/Lavador"));
    }
}
