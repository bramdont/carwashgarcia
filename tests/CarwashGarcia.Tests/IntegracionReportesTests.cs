using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>
/// HU-88 (SCRUM-712): del dashboard a los reportes REP-01, REP-05 y REP-06 con los filtros ya puestos, y las páginas de esos
/// reportes. Sigue el Background del feature: facturas de hoy y de ayer en Efectivo y con Tarjeta, lavadas de "Lavador A HU88" y un
/// cierre «Aprobado» de la apertura de ayer.
/// </summary>
public class IntegracionReportesTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _app;
    private readonly DateOnly _hoy;
    private static int _numero = 800000;

    public IntegracionReportesTests(AppFactory app)
    {
        _app = app;
        _hoy = DateOnly.FromDateTime(_app.Reloj.Ahora.UtcDateTime.ToLocalTime());
    }

    private static string F(DateOnly d) => d.ToString("yyyy-MM-dd");

    private DateTime Local(DateOnly dia, int hora) =>
        DateTime.SpecifyKind(dia.ToDateTime(new TimeOnly(hora, 0)), DateTimeKind.Local).ToUniversalTime();

    private async Task<HttpClient> Sesion(Rol rol)
    {
        var usuario = "r" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);
        return c;
    }

    private static async Task<string> Crudo(HttpClient c, string url) => await (await c.GetAsync(url)).Content.ReadAsStringAsync();

    private T Db<T>(Func<AppDbContext, T> f) => _app.Servicio(sp => f(sp.GetRequiredService<AppDbContext>()));

    private int _lavador;

    /// <summary>El Background de HU-88, una sola vez por base.</summary>
    private void Sembrar()
    {
        _lavador = Db(db => db.Usuarios.Where(u => u.Nombre == "Lavador A HU88").Select(u => u.Id).FirstOrDefault());
        if (_lavador != 0) return;
        _lavador = _app.AgregarUsuario("lavador.a.hu88", "Secreta123", Rol.Lavador).Id;
        Db(db =>
        {
            db.Usuarios.Find(_lavador)!.Nombre = "Lavador A HU88";
            var tipo = db.TiposLavado.OrderBy(t => t.Id).First().Id;
            var veh = db.TiposVehiculo.OrderBy(t => t.Id).First().Id;
            foreach (var dia in new[] { _hoy.AddDays(-1), _hoy })
            {
                var a = new AperturaCaja { FechaUtc = Local(dia, 7), Usuario = "cajero1", FondoInicial = 1000m,
                    Estado = dia == _hoy ? EstadoApertura.Abierta : EstadoApertura.Cerrada };
                db.Aperturas.Add(a);
                db.SaveChanges();
                foreach (var metodo in new[] { MetodoPago.Efectivo, MetodoPago.Tarjeta })
                {
                    var f = new Factura
                    {
                        Numero = Interlocked.Increment(ref _numero), AperturaId = a.Id, FechaUtc = Local(dia, 10), Cliente = "Cliente general",
                        CajeroUsuario = "cajero1", CajeroNombre = "Cajero", MetodoPago = metodo, Estado = EstadoFactura.Generada,
                        Subtotal = 300m, Itbis = 0m, Total = 300m,
                    };
                    f.Lavadas.Add(new FacturaLavada { TipoLavadoId = tipo, TipoVehiculoId = veh, Lavado = "L", Vehiculo = "V", LavadorId = _lavador,
                        LavadorNombre = "Lavador A HU88", PrecioBase = 300m, Itbis = 0m, ExentoItbis = true, ValorPago = 120m });
                    db.Facturas.Add(f);
                }
                if (dia != _hoy)
                    db.Cierres.Add(new CierreCaja { AperturaId = a.Id, Cajero = "cajero1", FechaEnvioUtc = Local(dia, 20), PrimerEnvioUtc = Local(dia, 20),
                        Estado = EstadoCierre.Aprobado, TotalGeneral = 600m, Diferencia = 0m });
            }
            return db.SaveChanges();
        });
    }

    private static string Seccion(string html, string dsh)
    {
        var i = html.IndexOf($"data-dsh=\"{dsh}\"", StringComparison.Ordinal);
        Assert.True(i >= 0, $"No está {dsh}");
        return html[i..html.IndexOf("</section>", i, StringComparison.Ordinal)];
    }

    private static List<JsonElement> Datos(string seccion, string grafico, string lista)
    {
        var m = Regex.Match(seccion, $"data-grafico=\"{grafico}\" data-datos=\"([^\"]*)\"");
        Assert.True(m.Success, $"No está el gráfico {grafico}");
        return JsonDocument.Parse(WebUtility.HtmlDecode(m.Groups[1].Value)).RootElement.GetProperty(lista).EnumerateArray().ToList();
    }

    private static string Href(string seccion, string atributo)
    {
        var m = Regex.Match(seccion, $"<a href=\"([^\"]*)\"[^>]*{atributo}");
        Assert.True(m.Success, $"No está el enlace {atributo}");
        return WebUtility.HtmlDecode(m.Groups[1].Value);
    }

    // ---------- Acceso ----------

    [Theory] // RF-160: los reportes son solo del administrador
    [InlineData("/Reportes")]
    [InlineData("/Reportes/VentasDiarias")]
    [InlineData("/Reportes/Cierres")]
    [InlineData("/Reportes/LavadasPorLavador")]
    public async Task Solo_el_administrador_abre_los_reportes(string url)
    {
        foreach (var rol in new[] { Rol.Cajero, Rol.Lavador })
        {
            var r = await (await Sesion(rol)).GetAsync(url);
            Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
            Assert.StartsWith("/AccesoDenegado", r.Ruta());
        }
        Assert.Equal(HttpStatusCode.OK, (await (await Sesion(Rol.Administrador)).GetAsync(url)).StatusCode);
    }

    [Fact] // RF-161: el módulo lista los reportes disponibles y el menú lo ofrece
    public async Task El_modulo_lista_los_reportes_disponibles()
    {
        var html = await (await Sesion(Rol.Administrador)).TextoAsync("/Reportes");
        Assert.Equal(["REP-01", "REP-05", "REP-06"], Regex.Matches(html, "data-reporte=\"(REP-\\d\\d)\"").Select(m => m.Groups[1].Value));
        Assert.Contains("href=\"/Reportes/VentasDiarias\"", html);
    }

    // ---------- CP-HU88-02: enlaces Ver REP-xx e Ir a Reportes ----------

    [Fact] // CP-HU88-02 · CA-1: Ver REP-01 y Ver REP-06 llevan el periodo del dashboard; Ver REP-05 abre con su periodo por defecto
    public async Task CP_HU88_02_los_enlaces_del_dashboard_abren_el_reporte()
    {
        Sembrar();
        var c = await Sesion(Rol.Administrador);
        var html = await Crudo(c, "/Portal/Administrador?periodo=7d");
        var (desde, hasta) = (F(_hoy.AddDays(-6)), F(_hoy));

        Assert.Equal($"/Reportes/VentasDiarias?desde={desde}&hasta={hasta}", Href(Seccion(html, "DSH-07"), "data-ver-reporte=\"REP-01\""));
        Assert.Equal("/Reportes/Cierres", Href(Seccion(html, "DSH-10"), "data-ver-reporte=\"REP-05\""));
        Assert.Equal($"/Reportes/LavadasPorLavador?desde={desde}&hasta={hasta}", Href(Seccion(html, "DSH-09"), "data-ver-reporte=\"REP-06\""));
        Assert.DoesNotContain("data-ver-reporte", Seccion(html, "DSH-08"));
        Assert.Contains("<a href=\"/Reportes\" data-ir-reportes", html);

        var rep05 = await c.TextoAsync("/Reportes/Cierres"); // «Últimos 7 días» (PR-12)
        Assert.Contains($"data-desde=\"{desde}\" data-hasta=\"{hasta}\"", rep05);
        Assert.Matches("name=\"Atajo\" value=\"7d\" class=\"cg-btn-primary", rep05);
    }

    // ---------- CP-HU88-03 y 04: clic en barras y segmentos ----------

    [Fact] // CP-HU88-03 · CA-2 (y decisión de PR-11): la barra de un lavador abre REP-06 con el periodo y ese lavador
    public async Task CP_HU88_03_la_barra_de_un_lavador_abre_REP06_con_el_periodo()
    {
        Sembrar();
        var c = await Sesion(Rol.Administrador);
        var barras = Datos(Seccion(await Crudo(c, "/Portal/Administrador?periodo=7d"), "DSH-09"), "lavadas-lavador", "lavadores");
        var url = barras.Single(b => b.GetProperty("nombre").GetString() == "Lavador A HU88").GetProperty("url").GetString()!;

        Assert.Equal($"/Reportes/LavadasPorLavador?desde={F(_hoy.AddDays(-6))}&hasta={F(_hoy)}&lavadorId={_lavador}", url);
        var html = await c.TextoAsync(url);
        Assert.Contains($"data-desde=\"{F(_hoy.AddDays(-6))}\" data-hasta=\"{F(_hoy)}\"", html);
        Assert.Matches($"<tr[^>]*data-lavador=\"{_lavador}\"", html);
        Assert.Contains("data-total-lavadas>4<", html);
    }

    [Fact] // CP-HU88-04 · CA-2 y CA-3: la barra de ayer abre REP-01 de ese día; el segmento Tarjeta, REP-01 con el periodo y el método
    public async Task CP_HU88_04_un_dia_o_un_metodo_abre_REP01_con_ese_filtro()
    {
        Sembrar();
        var c = await Sesion(Rol.Administrador);
        var html = await Crudo(c, "/Portal/Administrador?periodo=7d");
        var ayer = F(_hoy.AddDays(-1));

        var dias = Datos(Seccion(html, "DSH-07"), "ventas-diarias", "dias");
        Assert.Equal(7, dias.Count);
        Assert.Equal($"/Reportes/VentasDiarias?desde={ayer}&hasta={ayer}", dias[^2].GetProperty("url").GetString());

        var metodos = Datos(Seccion(html, "DSH-08"), "ventas-metodo", "metodos");
        var tarjeta = metodos.Single(m => m.GetProperty("nombre").GetString() == "Tarjeta").GetProperty("url").GetString()!;
        Assert.Equal($"/Reportes/VentasDiarias?desde={F(_hoy.AddDays(-6))}&hasta={F(_hoy)}&metodo=Tarjeta", tarjeta);

        var rep = await c.TextoAsync(tarjeta);
        Assert.Contains("data-filtro=\"metodo\">Tarjeta<", rep);
        Assert.Contains("data-total-metodo=\"Efectivo\">RD$0.00<", rep);
        Assert.Contains("data-total>RD$600.00<", rep);

        var unDia = await c.TextoAsync($"/Reportes/VentasDiarias?desde={ayer}&hasta={ayer}");
        Assert.Single(Regex.Matches(unDia, "<tr[^>]*data-dia=\""));
        Assert.Contains("data-total>RD$600.00<", unDia);
    }

    // ---------- CP-HU88-05: clic en un cierre ----------

    [Theory] // CP-HU88-05 · CA-2: la fila del cierre de ayer abre REP-05 de la fecha de su apertura, con cualquier periodo del dashboard
    [InlineData("hoy")]
    [InlineData("30d")]
    public async Task CP_HU88_05_un_cierre_abre_REP05_con_la_fecha_de_su_apertura(string periodo)
    {
        Sembrar();
        var c = await Sesion(Rol.Administrador);
        var dsh10 = Seccion(await Crudo(c, $"/Portal/Administrador?periodo={periodo}"), "DSH-10");
        var ayer = F(_hoy.AddDays(-1));
        var esperado = $"/Reportes/Cierres?desde={ayer}&hasta={ayer}";

        var fila = Regex.Match(dsh10, "<tr data-cierre=\"(\\d+)\"[^>]*data-url=\"([^\"]*)\"");
        Assert.True(fila.Success);
        Assert.Equal(esperado, WebUtility.HtmlDecode(fila.Groups[2].Value));
        Assert.Equal(esperado, Href(dsh10, "data-enlace-cierre"));

        var rep = await c.TextoAsync(esperado);
        Assert.Matches($"<tr[^>]*data-cierre=\"{fila.Groups[1].Value}\"", rep);
        Assert.Contains($"data-desde=\"{ayer}\" data-hasta=\"{ayer}\"", rep);
    }
}
