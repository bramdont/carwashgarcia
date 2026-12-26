using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>Lo que dibuja la pantalla para DSH-07 a DSH-11 (HU-82 a HU-86 y HU-92), con datos.</summary>
public class IntegracionDashboardGraficosTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _app;
    private readonly DateOnly _hoy;
    private static int _numero = 900000;

    public IntegracionDashboardGraficosTests(AppFactory app)
    {
        _app = app;
        _hoy = DateOnly.FromDateTime(_app.Reloj.Ahora.UtcDateTime.ToLocalTime());
    }

    private DateTime Local(DateOnly dia, int hora) =>
        DateTime.SpecifyKind(dia.ToDateTime(new TimeOnly(hora, 0)), DateTimeKind.Local).ToUniversalTime();

    private async Task<HttpClient> Sesion(Rol rol)
    {
        var usuario = "g" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);
        return c;
    }

    /// <summary>El HTML tal como llega (sin decodificar), para leer el JSON de los atributos data-datos.</summary>
    private static async Task<string> Crudo(HttpClient c, string url) => await (await c.GetAsync(url)).Content.ReadAsStringAsync();

    private T Db<T>(Func<AppDbContext, T> f) => _app.Servicio(sp => f(sp.GetRequiredService<AppDbContext>()));

    /// <summary>Una apertura cerrada con una factura de lavada (y producto) del día y un cierre en el estado pedido.</summary>
    private void DiaConVentas(DateOnly dia, string lavador, MetodoPago metodo, EstadoCierre estado, decimal diferencia, DateTime envioUtc)
    {
        var lav = _app.AgregarUsuario(lavador.ToLowerInvariant().Replace(' ', '.') + Guid.NewGuid().ToString("N")[..4], "Secreta123", Rol.Lavador);
        Db(db =>
        {
            db.Usuarios.Find(lav.Id)!.Nombre = lavador;
            var a = new AperturaCaja { FechaUtc = Local(dia, 7), Usuario = "cajero1", FondoInicial = 1000m,
                Estado = estado == EstadoCierre.Pendiente ? EstadoApertura.CierreEnviado : EstadoApertura.Cerrada };
            db.Aperturas.Add(a);
            db.SaveChanges();
            var tipo = db.TiposLavado.OrderBy(t => t.Id).First().Id;
            var veh = db.TiposVehiculo.OrderBy(t => t.Id).First().Id;
            var prod = new Producto { Nombre = "Cera " + Guid.NewGuid().ToString("N")[..6], Precio = 100m, Existencias = 10, Activo = true };
            db.Productos.Add(prod);
            db.SaveChanges();
            var f = new Factura
            {
                Numero = Interlocked.Increment(ref _numero), AperturaId = a.Id, FechaUtc = Local(dia, 10), Cliente = "Cliente general",
                CajeroUsuario = "cajero1", CajeroNombre = "Cajero", MetodoPago = metodo, Estado = EstadoFactura.Generada,
                Subtotal = 400m, Itbis = 0m, Total = 400m,
            };
            f.Lavadas.Add(new FacturaLavada { TipoLavadoId = tipo, TipoVehiculoId = veh, Lavado = "L", Vehiculo = "V", LavadorId = lav.Id,
                LavadorNombre = lavador, PrecioBase = 300m, Itbis = 0m, ExentoItbis = true, ValorPago = 120m });
            f.Productos.Add(new FacturaProducto { ProductoId = prod.Id, Producto = prod.Nombre, Cantidad = 1, PrecioBase = 100m, Itbis = 0m, ExentoItbis = true });
            db.Facturas.Add(f);
            db.Cierres.Add(new CierreCaja { AperturaId = a.Id, Cajero = "cajero1", FechaEnvioUtc = envioUtc, PrimerEnvioUtc = envioUtc,
                Estado = estado, TotalGeneral = 400m, Diferencia = diferencia });
            return db.SaveChanges();
        });
    }

    /// <summary>Siembra una sola vez por base (xUnit crea una instancia por prueba, pero la base es la del fixture).</summary>
    private void Sembrar()
    {
        if (Db(db => db.Facturas.Any(f => f.Numero > 900000))) return;
        var ahora = _app.Reloj.Ahora.UtcDateTime;
        DiaConVentas(_hoy.AddDays(-3), "Carlos Méndez", MetodoPago.Efectivo, EstadoCierre.Aprobado, -150m, ahora.AddHours(-60));
        DiaConVentas(_hoy.AddDays(-2), "José Almonte", MetodoPago.Tarjeta, EstadoCierre.Rechazado, 50m, ahora.AddHours(-40));
        DiaConVentas(_hoy.AddDays(-1), "Carlos Méndez", MetodoPago.Transferencia, EstadoCierre.Pendiente, 0m, ahora.AddHours(-30));
    }

    private static string Seccion(string html, string dsh)
    {
        var i = html.IndexOf($"data-dsh=\"{dsh}\"", StringComparison.Ordinal);
        Assert.True(i >= 0, $"No está {dsh}");
        var fin = html.IndexOf("</section>", i, StringComparison.Ordinal);
        return html[i..fin];
    }

    private static JsonElement Datos(string seccion, string grafico)
    {
        var m = Regex.Match(seccion, $"data-grafico=\"{grafico}\" data-datos=\"([^\"]*)\"");
        Assert.True(m.Success, $"No está el gráfico {grafico}");
        return JsonDocument.Parse(System.Net.WebUtility.HtmlDecode(m.Groups[1].Value)).RootElement;
    }

    [Fact] // HU-78 y HU-82 a HU-84: los gráficos se dibujan con Chart.js servido localmente, sin CDN
    public async Task El_panel_carga_los_graficos_sin_cdn()
    {
        Sembrar();
        var html = await (await Sesion(Rol.Administrador)).TextoAsync("/Portal/Administrador?periodo=7d");

        Assert.Matches(new Regex(@"/lib/chartjs/chart\.umd\.min\.js\?v="), html);
        Assert.Matches(new Regex(@"/js/dashboard-graficos\.js\?v="), html);
        Assert.DoesNotContain("Disponible próximamente", html);
        Assert.Equal(HttpStatusCode.OK, (await _app.NuevoCliente().GetAsync("/js/dashboard-graficos.js")).StatusCode);
    }

    [Fact] // HU-95: cada tarjeta lleva a su página con el periodo, y cada barra o segmento a lo suyo
    public async Task HU95_Las_tarjetas_y_las_graficas_llevan_a_su_pagina_con_el_mismo_periodo()
    {
        Sembrar();
        var c = await Sesion(Rol.Administrador);
        var html = await c.TextoAsync("/Portal/Administrador?periodo=7d");
        var periodo = $"Desde={_hoy.AddDays(-6):yyyy-MM-dd}&Hasta={_hoy:yyyy-MM-dd}";
        foreach (var (dsh, pagina) in new[] { ("DSH-01", "/Facturas?"), ("DSH-02", "/Lavadores?") })
            Assert.Matches($"<a href=\"{Regex.Escape(pagina + periodo)}\" data-dsh=\"{dsh}\"", html);
        foreach (var (dsh, pagina) in new[] { ("DSH-07", "/Facturas?" + periodo), ("DSH-11", "/Facturas?" + periodo), ("DSH-08", "/Facturas?" + periodo), ("DSH-09", "/Lavadores?" + periodo), ("DSH-10", "/Cierre") })
        {
            Assert.Contains($"data-destino=\"{pagina}\"", Seccion(html, dsh));
            Assert.Contains($"<a href=\"{pagina}\"", Seccion(html, dsh)); // el título es un enlace normal: sirve con el teclado
        }

        string[] Destinos(string dsh) => JsonSerializer.Deserialize<string[]>(Regex.Match(Seccion(html, dsh), "data-destinos=\"(\\[.*?\\])\"").Groups[1].Value)!;
        Assert.Equal(Enumerable.Range(0, 7).Select(i => _hoy.AddDays(i - 6)).Select(d => $"/Facturas?Desde={d:yyyy-MM-dd}&Hasta={d:yyyy-MM-dd}"), Destinos("DSH-07"));
        Assert.Equal(["Efectivo", "Tarjeta", "Transferencia"], Destinos("DSH-08").Select(u => u.Split("Metodo=")[1]));
        Assert.All(Destinos("DSH-09"), u => Assert.Matches("LavadorId=\\d+", u));

        foreach (var u in Destinos("DSH-08").Concat(Destinos("DSH-09")).Concat(Regex.Matches(html, "href=\"(/[^\"]*)\" (?:data-dsh|title)").Select(m => m.Groups[1].Value)).Distinct())
            Assert.Equal(HttpStatusCode.OK, (await c.GetAsync(u)).StatusCode);
        var tarjeta = await c.TextoAsync(Destinos("DSH-08")[1]);
        Assert.Contains("<option value=\"Tarjeta\" selected", tarjeta);
        Assert.Contains(">Tarjeta</td>", tarjeta);
        Assert.DoesNotContain(">Efectivo</td>", tarjeta);
    }

    [Fact] // CP-HU82-02, CP-HU82-03, CP-HU82-05, CP-HU82-06
    public async Task CP_HU82_ventas_diarias_con_7_barras_hoy_resaltado_y_dias_vacios()
    {
        Sembrar();
        var c = await Sesion(Rol.Administrador);
        var s = Seccion(await c.TextoAsync("/Portal/Administrador?periodo=7d"), "DSH-07");
        var dias = Datos(Seccion(await Crudo(c, "/Portal/Administrador?periodo=7d"), "DSH-07"), "ventas-diarias").GetProperty("dias").EnumerateArray().ToList();

        Assert.Equal(7, dias.Count);
        Assert.True(dias[^1].GetProperty("hoy").GetBoolean());
        Assert.All(dias.SkipLast(1), d => Assert.False(d.GetProperty("hoy").GetBoolean()));
        Assert.Matches(new Regex(@"^\p{Lu}\p{Ll}{2} \d{1,2}$"), dias[0].GetProperty("eje").GetString()!); // «Dom 22»
        Assert.Contains("(hoy)", dias[^1].GetProperty("fecha").GetString());
        var tresAtras = dias[^4];
        Assert.Equal(300m, tresAtras.GetProperty("lavadas").GetDecimal());
        Assert.Equal(100m, tresAtras.GetProperty("productos").GetDecimal());
        Assert.Contains(dias, d => d.GetProperty("lavadas").GetDecimal() == 0 && d.GetProperty("productos").GetDecimal() == 0);
        Assert.Contains("<td>RD$300.00</td><td>RD$100.00</td><td>RD$400.00</td>", s); // tabla para lectores de pantalla
    }

    [Fact] // CP-HU82-02: con 30 días, el eje solo rotula las barras 5.ª, 10.ª, … y 30.ª (hoy)
    public async Task CP_HU82_02_con_30_dias_el_eje_rotula_cada_5_barras()
    {
        Sembrar();
        var c = await Sesion(Rol.Administrador);
        var dias = Datos(Seccion(await Crudo(c, "/Portal/Administrador?periodo=30d"), "DSH-07"), "ventas-diarias").GetProperty("dias").EnumerateArray().ToList();

        Assert.Equal(30, dias.Count);
        var rotuladas = dias.Select((d, i) => (i, eje: d.GetProperty("eje").GetString())).Where(x => x.eje != "").Select(x => x.i + 1);
        Assert.Equal([5, 10, 15, 20, 25, 30], rotuladas);
        Assert.Equal(_hoy.ToString("dd/MM"), dias[^1].GetProperty("eje").GetString());
    }

    [Fact] // CP-HU92-01, 02 y 04: cifra, margen, lo vendido sin costo y los datos de las barras
    public async Task CP_HU92_margen_de_ganancia_con_cifra_barras_y_productos_sin_costo()
    {
        Sembrar();
        var c = await Sesion(Rol.Administrador);
        var s = Seccion(await c.TextoAsync("/Portal/Administrador?periodo=7d"), "DSH-11");
        var dias = Datos(Seccion(await Crudo(c, "/Portal/Administrador?periodo=7d"), "DSH-11"), "margen-ganancia").GetProperty("dias").EnumerateArray().ToList();

        // Tres días con una lavada de RD$300.00 (pago 120) y un producto de RD$100.00 sin costo.
        Assert.Matches(new Regex(@"data-valor class="""">RD\$540\.00</b>"), s);
        Assert.Matches(new Regex(@"data-margen class="""">60\.0%</b>"), s);
        Assert.Contains("<b>RD$300.00</b> en productos sin costo, no incluidos.", Regex.Replace(s, "</?a[^>]*>", "")); // «productos sin costo» lleva al Almacén (HU-95)
        Assert.Equal(7, dias.Count);
        Assert.Equal(180m, dias[^4].GetProperty("ganancia").GetDecimal());
        Assert.Equal("60.0%", dias[^4].GetProperty("margen").GetString());
        Assert.Equal("—", dias[^1].GetProperty("margen").GetString());
        Assert.Contains("<td>RD$180.00</td><td>RD$0.00</td><td>RD$180.00</td><td>60.0%</td>", s); // tabla para lectores de pantalla
    }

    [Fact] // CP-HU83-01 y CP-HU83-04: leyenda con monto y porcentaje, en el orden fijo de los métodos
    public async Task CP_HU83_leyenda_de_metodos_con_monto_y_porcentaje()
    {
        Sembrar();
        var c = await Sesion(Rol.Administrador);
        var s = Seccion(await c.TextoAsync("/Portal/Administrador?periodo=7d"), "DSH-08");
        var crudo = Seccion(await Crudo(c, "/Portal/Administrador?periodo=7d"), "DSH-08");

        Assert.Equal(["Efectivo", "Tarjeta", "Transferencia"], Regex.Matches(s, "data-metodo=\"(\\w+)\"").Select(m => m.Groups[1].Value));
        Assert.Matches(new Regex(@"data-total>RD\$[\d,]+\.\d\d</b>"), s);
        Assert.Equal(3, Regex.Matches(s, @"data-porcentaje>\d{1,3}\.\d%</span>").Count);
        var metodos = Datos(crudo, "ventas-metodo").GetProperty("metodos").EnumerateArray().ToList();
        Assert.Equal(100.0m, metodos.Sum(m => m.GetProperty("porcentaje").GetDecimal()));
        Assert.Contains("cg-serie-1", s); // el color sigue al método: Efectivo siempre es la serie 1
    }

    [Fact] // CP-HU84-01, CP-HU84-03, CP-HU84-04
    public async Task CP_HU84_lavadores_con_su_cantidad_valor_de_pago_y_desplazamiento_interno()
    {
        Sembrar();
        Db(db => { foreach (var u in db.Usuarios.Where(u => u.Nombre == "José Almonte")) u.Activo = false; return db.SaveChanges(); });
        var c = await Sesion(Rol.Administrador);
        var s = Seccion(await Crudo(c, "/Portal/Administrador?periodo=7d"), "DSH-09");
        var filas = Datos(s, "lavadas-lavador").GetProperty("lavadores").EnumerateArray().ToList();

        var lavadas = filas.Select(f => f.GetProperty("lavadas").GetInt32()).ToList();
        Assert.Equal(lavadas.OrderByDescending(x => x), lavadas);
        Assert.Contains(filas, f => f.GetProperty("nombre").GetString() == "José Almonte (Inactivo)");
        Assert.Contains(filas, f => f.GetProperty("valorPago").GetDecimal() == 120m);
        Assert.Contains("cg-lav-scroll", s);
    }

    [Fact] // CP-HU85-02 a CP-HU85-05
    public async Task CP_HU85_tabla_con_faltante_sobrante_estado_con_texto_y_atrasado()
    {
        Sembrar();
        var html = await (await Sesion(Rol.Administrador)).TextoAsync("/Portal/Administrador");
        var s = Seccion(html, "DSH-10");

        Assert.Contains("<span class=\"cg-largo\">Faltante</span><span class=\"cg-corto\">Falt.</span> −RD$150.00", s);
        Assert.Contains("<span class=\"cg-largo\">Sobrante</span><span class=\"cg-corto\">Sobr.</span> +RD$50.00", s);
        Assert.Contains("RD$0.00", s);
        foreach (var estado in new[] { "Pendiente", "Aprobado", "Rechazado" })
            Assert.Matches(new Regex($"material-symbols-outlined\" aria-hidden=\"true\">\\w+</span>{estado}</span>"), s);
        Assert.Contains("alarm</span>Atrasado</span>", s); // el pendiente lleva más de 24 h
        Assert.Contains("class=\"cg-col-cajero\"", s);
        Assert.True(Regex.Matches(s, "data-cierre=").Count <= 5);
        Assert.Contains(Local(_hoy.AddDays(-3), 7).ToLocalTime().ToString("dd/MM/yyyy"), s); // fecha de la apertura
    }

    [Fact] // CP-HU86-01, CP-HU86-03, CP-HU86-04: tema del portal, tokens y series por modo
    public async Task CP_HU86_el_dashboard_usa_el_boton_de_tema_del_portal_y_series_por_modo()
    {
        var html = await (await Sesion(Rol.Administrador)).TextoAsync("/Portal/Administrador");
        Assert.Single(Regex.Matches(html, "data-cambiar-tema")); // el del portal; el dashboard no tiene uno propio

        var css = await (await _app.NuevoCliente().GetAsync("/css/dashboard.css")).Content.ReadAsStringAsync();
        Assert.Contains("html { --cg-s1: #1474B8; --cg-s2: #2BB5AE; --cg-s3: #E0962F; --cg-s4: #7A5CC4; }", css);
        Assert.Contains("html.dark { --cg-s1: #3987E5; --cg-s2: #1AA39A; --cg-s3: #C98500; --cg-s4: #9B7FE6; }", css);
        var js = await (await _app.NuevoCliente().GetAsync("/js/graficos.js")).Content.ReadAsStringAsync();
        Assert.Contains("claro: ['#1474B8', '#2BB5AE', '#E0962F', '#7A5CC4']", js);
        Assert.Contains("oscuro: ['#3987E5', '#1AA39A', '#C98500', '#9B7FE6']", js);
        Assert.Contains("attributeFilter: ['class']", js); // se redibuja al cambiar de tema
    }

    [Theory] // CP-HU84-06 y CL-46: solo el administrador ve los gráficos
    [InlineData(Rol.Cajero)]
    [InlineData(Rol.Lavador)]
    public async Task CP_HU84_06_cajero_y_lavador_no_ven_el_dashboard(Rol rol)
    {
        var c = await Sesion(rol);
        var m = new HttpRequestMessage(HttpMethod.Get, "/Portal/Administrador?handler=Panel&periodo=7d");
        m.Headers.Add("X-Requested-With", "XMLHttpRequest");
        var r = await c.SendAsync(m);
        Assert.NotEqual(HttpStatusCode.OK, r.StatusCode);
        Assert.DoesNotContain("data-grafico", await r.Content.ReadAsStringAsync());
    }
}

/// <summary>DSH-07 a DSH-10 sin datos: avisos de periodo vacío y de tabla vacía (HU-83 CA-3, HU-85 CA-6).</summary>
public class IntegracionDashboardGraficosVacioTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _app;
    public IntegracionDashboardGraficosVacioTests(AppFactory app) => _app = app;

    [Fact] // CP-HU83-06 y CP-HU85-07
    public async Task Sin_datos_muestra_ceros_y_los_avisos()
    {
        var usuario = "v" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", Rol.Administrador);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);

        var html = await c.TextoAsync("/Portal/Administrador");

        Assert.Contains("Sin cierres registrados", html);
        Assert.Equal(3, Regex.Matches(html, @"data-porcentaje>0\.0%</span>").Count);
        Assert.Contains("data-total>RD$0.00</b>", html);
        Assert.True(Regex.Matches(html, "Sin datos en el periodo").Count >= 3); // DSH-07, DSH-08 y DSH-09
        var margen = html[html.IndexOf("data-dsh=\"DSH-11\"", StringComparison.Ordinal)..];
        margen = margen[..margen.IndexOf("</section>", StringComparison.Ordinal)];
        Assert.Contains("RD$0.00</b>", margen);
        Assert.Contains("Sin datos en el periodo", margen);
        Assert.DoesNotContain("data-margen", margen);
    }
}

/// <summary>HU-87 CA-3: el índice de ventas por fecha y estado existe en el modelo de los dos motores.</summary>
public class IndicesDashboardTests
{
    [Fact] // CP-HU87-03
    public void CP_HU87_03_facturas_tiene_el_indice_por_fecha_y_estado()
    {
        using var bd = new BaseDatos();
        var facturas = bd.Db.Model.FindEntityType(typeof(Factura))!;
        var indice = facturas.GetIndexes().SingleOrDefault(i => i.GetDatabaseName() == "IX_Facturas_FechaUtc_Estado");

        Assert.NotNull(indice);
        Assert.Equal(["FechaUtc", "Estado"], indice!.Properties.Select(p => p.Name));
        Assert.DoesNotContain(facturas.GetIndexes(), i => i.GetDatabaseName() == "IX_Facturas_FechaUtc");
    }
}
