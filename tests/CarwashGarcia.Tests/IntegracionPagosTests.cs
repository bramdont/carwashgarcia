using System.Net;
using System.Text.RegularExpressions;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>EP-09 sobre la aplicación completa: permisos por URL, menú y el flujo calcular → confirmar → historial → revertir.</summary>
public partial class IntegracionPagosTests : IClassFixture<AppFactory>
{
    private const int Sencillo = 1, Carro = 2;
    private readonly AppFactory _app;

    public IntegracionPagosTests(AppFactory app)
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

    private async Task<HttpClient> Sesion(Rol rol)
    {
        var usuario = "u" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);
        return c;
    }

    /// <summary>Un lavador nuevo con <paramref name="lavadas"/> lavadas facturadas hoy (valor de pago 100 cada una).</summary>
    private Usuario LavadorConLavadas(int lavadas) => _app.Servicio(sp =>
    {
        var lavador = _app.AgregarUsuario("l" + Guid.NewGuid().ToString("N")[..8], "Secreta123", Rol.Lavador);
        for (var i = 0; i < lavadas; i++)
        {
            var b = new BorradorFactura(null, false, MetodoPago.Efectivo, null, [new LavadaFila { LavadoId = Sencillo, VehiculoId = Carro, LavadorId = lavador.Id }], []);
            var (r, _) = sp.GetRequiredService<FacturaService>().GenerarAsync(b, "cajero-semilla", "Cajero", Rol.Cajero).GetAwaiter().GetResult();
            Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        }
        return lavador;
    });

    private T Leer<T>(Func<AppDbContext, T> f) => _app.Servicio(sp => f(sp.GetRequiredService<AppDbContext>()));

    [GeneratedRegex("name=\"Firma\" value=\"([^\"]*)\"")]
    private static partial Regex FirmaRegex();

    [Theory] // CP-HU54-01
    [InlineData(Rol.Cajero, "/Portal/Cajero")]
    [InlineData(Rol.Lavador, "/Portal/Lavador")]
    public async Task El_cajero_y_el_lavador_no_entran_al_modulo_de_pagos_ni_lo_ven_en_el_menu(Rol rol, string portal)
    {
        var c = await Sesion(rol);
        foreach (var url in new[] { "/Pagos", "/Pagos/Historial", "/Pagos/Revertidos", "/Pagos/Detalle/1" })
        {
            var r = await c.GetAsync(url);
            Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
            Assert.StartsWith("/AccesoDenegado", r.Ruta());
        }
        var html = await c.TextoAsync(portal);
        Assert.DoesNotContain("Pago a lavadores", html);
        Assert.DoesNotContain("Historial de pagos", html);
    }

    [Fact]
    public async Task Sin_sesion_redirige_al_login()
    {
        var r = await _app.NuevoCliente().GetAsync("/Pagos");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.StartsWith("/Login", r.Ruta());
    }

    [Fact] // HU-54 a HU-59 de punta a punta
    public async Task El_administrador_calcula_confirma_consulta_y_revierte_un_pago()
    {
        var lavador = LavadorConLavadas(2);
        var c = await Sesion(Rol.Administrador);
        var panel = await c.TextoAsync("/Portal/Administrador");
        Assert.Contains("Pago a lavadores", panel);
        Assert.Contains("Historial de pagos", panel);

        // Calcular (atajo de 7 días): el selector común y los totales.
        var calculo = await c.TextoAsync($"/Pagos?LavadorId={lavador.Id}&Atajo=7d");
        Assert.Contains("data-selector-periodo", calculo);
        Assert.Contains("RD$200.00", calculo);
        var firma = WebUtility.HtmlDecode(FirmaRegex().Match(calculo).Groups[1].Value);
        Assert.StartsWith("L:", firma);
        var hoy = Periodo.Hoy(_app.Reloj);
        var desde = hoy.AddDays(-6).ToString("yyyy-MM-dd");
        Assert.Contains($"name=\"Desde\" type=\"date\" value=\"{desde}\"", calculo);

        // Hay que elegir de dónde sale el dinero (HU-102): ninguna opción viene marcada, y sin elegir no se registra.
        Assert.Contains("Efectivo de la caja abierta (hay RD$", calculo);
        Assert.DoesNotContain("checked=\"checked\"", calculo[calculo.IndexOf("data-origen", StringComparison.Ordinal)..calculo.IndexOf("Confirmar pago", StringComparison.Ordinal)]);
        var sinOrigen = await Http.PostAsync(c, $"/Pagos?LavadorId={lavador.Id}&Atajo=7d", "/Pagos?handler=Registrar",
            ("LavadorId", lavador.Id.ToString()), ("Desde", desde), ("Hasta", hoy.ToString("yyyy-MM-dd")), ("Firma", firma));
        Assert.Contains(PagoService.FaltaOrigen, await sinOrigen.Content.TextoAsync());

        // Confirmar.
        var r = await Http.PostAsync(c, $"/Pagos?LavadorId={lavador.Id}&Atajo=7d", "/Pagos?handler=Registrar",
            ("LavadorId", lavador.Id.ToString()), ("Desde", desde), ("Hasta", hoy.ToString("yyyy-MM-dd")), ("Firma", firma), ("Origen", "Caja"));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        var detalle = r.Ruta();
        Assert.StartsWith("/Pagos/Detalle/", detalle);
        var pagoId = int.Parse(detalle["/Pagos/Detalle/".Length..]);
        var html = await c.TextoAsync(detalle);
        Assert.Contains("Pago registrado", html);
        Assert.Contains("Revertir pago", html);
        Assert.Contains($"Pago n.º {pagoId}", html);

        // Confirmar otra vez lo mismo no paga dos veces.
        var otra = await Http.PostAsync(c, $"/Pagos?LavadorId={lavador.Id}", "/Pagos?handler=Registrar",
            ("LavadorId", lavador.Id.ToString()), ("Desde", desde), ("Hasta", hoy.ToString("yyyy-MM-dd")), ("Firma", firma));
        Assert.Equal(HttpStatusCode.OK, otra.StatusCode);
        Assert.Contains(PagoService.CalculoCambio, await otra.Content.TextoAsync());
        Assert.Equal(1, Leer(db => db.PagosLavador.Count(p => p.LavadorId == lavador.Id)));

        // Historial.
        var historial = await c.TextoAsync($"/Pagos/Historial?LavadorId={lavador.Id}");
        Assert.Contains($"n.º {pagoId}", historial);
        Assert.Contains(">Caja</td>", historial);
        var cierre = await c.TextoAsync("/Cierre");
        Assert.Contains("data-movimientos-caja", cierre);
        Assert.Contains($"Pago n.º {pagoId}", cierre);

        // Revertir.
        Assert.Contains("data-pregunta-volvio", html);
        Assert.Contains(PagoService.FaltaDestino, await (await Http.PostAsync(c, detalle, $"{detalle}?handler=Revertir")).Content.TextoAsync());
        var rev = await Http.PostAsync(c, detalle, $"{detalle}?handler=Revertir", ("Volvio", "true"));
        Assert.Equal(HttpStatusCode.Redirect, rev.StatusCode);
        var tras = await c.TextoAsync(detalle);
        Assert.Contains("Pago revertido", tras);
        Assert.DoesNotContain("Revertir pago", tras);
        Assert.Contains("El dinero volvió a la caja", tras);
        Assert.Contains($"Volvió a la caja: pago n.º {pagoId} revertido", await c.TextoAsync("/Cierre"));
        Assert.DoesNotContain($"n.º {pagoId}", await c.TextoAsync($"/Pagos/Historial?LavadorId={lavador.Id}"));
        Assert.Contains($"n.º {pagoId}", await c.TextoAsync($"/Pagos/Revertidos?LavadorId={lavador.Id}"));
        Assert.Equal(EstadoPago.Revertido, Leer(db => db.PagosLavador.AsNoTracking().Single(p => p.Id == pagoId).Estado));
        Assert.Contains("RD$200.00", await c.TextoAsync($"/Pagos?LavadorId={lavador.Id}&Atajo=7d")); // las lavadas vuelven a pendientes
    }

    [Fact] // CP-HU54-04, CP-HU55-05
    public async Task La_pantalla_avisa_el_rango_invertido_y_cuando_no_hay_nada_que_pagar()
    {
        var lavador = LavadorConLavadas(0);
        var c = await Sesion(Rol.Administrador);
        Assert.Contains(Periodo.RangoInvalido, await c.TextoAsync($"/Pagos?LavadorId={lavador.Id}&Desde=2026-03-10&Hasta=2026-03-01"));
        var vacio = await c.TextoAsync($"/Pagos?LavadorId={lavador.Id}&Atajo=30d");
        Assert.Contains(PagoService.SinNadaQuePagar, vacio);
        Assert.DoesNotContain("Confirmar pago", vacio);
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync("/Pagos/Detalle/999999")).StatusCode);
    }
}
