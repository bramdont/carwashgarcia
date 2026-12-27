using System.Net;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>HU-106 sobre la aplicación completa: botón, pantalla de agregar, recibo único, lista y cancelación conjunta.</summary>
public class IntegracionProductosAgregadosTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _app;
    private readonly int _refresco, _lavadorId;
    private readonly string _luis = "l" + Guid.NewGuid().ToString("N")[..8];

    public IntegracionProductosAgregadosTests(AppFactory app)
    {
        _app = app;
        _lavadorId = _app.AgregarUsuario(_luis, "Secreta123", Rol.Lavador).Id;
        _refresco = Leer(db =>
        {
            if (!db.Aperturas.Any(a => a.Estado == EstadoApertura.Abierta))
                db.Aperturas.Add(new AperturaCaja { FechaUtc = _app.Reloj.Ahora.UtcDateTime, Usuario = "semilla" });
            var c = db.Combinaciones.FirstOrDefault(x => x.TipoLavadoId == 1 && x.TipoVehiculoId == 2);
            if (c is null) db.Combinaciones.Add(c = new Combinacion { TipoLavadoId = 1, TipoVehiculoId = 2 });
            (c.Tarifa, c.ValorPago) = (500m, 200m);
            var p = new Producto { Nombre = "Refresco " + _luis, Precio = 75m, Existencias = 20, Activo = true };
            db.Productos.Add(p);
            db.SaveChanges();
            return p.Id;
        });
    }

    private T Leer<T>(Func<AppDbContext, T> f) => _app.Servicio(sp => f(sp.GetRequiredService<AppDbContext>()));

    private async Task<HttpClient> Sesion(Rol rol)
    {
        var usuario = "u" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        return await Entrar(usuario);
    }

    private async Task<HttpClient> Entrar(string usuario)
    {
        var c = _app.NuevoCliente();
        await Http.LoginAsync(c, usuario, "Secreta123");
        return c;
    }

    private Factura DelLavador() => _app.Servicio(sp =>
    {
        var fac = sp.GetRequiredService<FacturaService>();
        var b = new BorradorFactura(null, false, MetodoPago.Efectivo, null, [new LavadaFila { LavadoId = 1, VehiculoId = 2, LavadorId = _lavadorId }], []);
        var (r, id) = fac.GenerarAsync(b, _luis, "Luis Lavador", Rol.Lavador).GetAwaiter().GetResult();
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return fac.ObtenerAsync(id!.Value).GetAwaiter().GetResult()!;
    });

    private async Task<Factura> AgregarPorPantalla(HttpClient c, Factura lavada, int cantidad = 2)
    {
        var r = await Http.PostAsync(c, $"/Facturar?AgregarA={lavada.Id}", "/Facturar?handler=Generar", ("AgregarA", lavada.Id.ToString()),
            ("Metodo", "Tarjeta"), ("Productos[0].ProductoId", _refresco.ToString()), ("Productos[0].Cantidad", cantidad.ToString()));
        Assert.StartsWith("/Facturas/Detalle/", r.Ruta());
        var id = int.Parse(r.Ruta().Split('/')[^1]);
        return Leer(db => db.Facturas.AsNoTracking().Single(f => f.Id == id));
    }

    [Fact]
    public async Task El_cajero_agrega_productos_y_ve_e_imprime_el_recibo_unico()
    {
        var lavada = DelLavador();
        var cajero = await Sesion(Rol.Cajero);
        Assert.Contains($"/Facturar?AgregarA={lavada.Id}", await cajero.TextoAsync($"/Facturas/Detalle/{lavada.Id}"));

        var pantalla = await cajero.TextoAsync($"/Facturar?AgregarA={lavada.Id}");
        Assert.Contains(lavada.NumeroFormato, pantalla);
        Assert.DoesNotContain("id=\"nueva-lavada\"", pantalla);
        Assert.DoesNotContain("id=\"ClienteId\"", pantalla);
        Assert.Contains("Refresco " + _luis, pantalla);

        var productos = await AgregarPorPantalla(cajero, lavada);
        Assert.Equal(lavada.Id, productos.FacturaOrigenId);

        var detalle = await cajero.TextoAsync($"/Facturas/Detalle/{productos.Id}");
        Assert.Contains($"generada y unida a la {lavada.NumeroFormato}.", detalle);
        Assert.Contains("Imprimir recibo único", detalle);
        Assert.Contains("RD$650.00", detalle); // el total de las dos

        foreach (var formato in new[] { "termico", "carta" })
        {
            var recibo = await cajero.TextoAsync($"/Facturas/Imprimir/{lavada.Id}?formato={formato}&junto=true");
            Assert.Contains($"{lavada.NumeroFormato} y {productos.NumeroFormato}", recibo);
            foreach (var texto in new[] { "Lavado Sencillo", "Refresco " + _luis, "Luis Lavador", "Efectivo", "Tarjeta", "RD$650.00" }) Assert.Contains(texto, recibo);
            var sola = await cajero.TextoAsync($"/Facturas/Imprimir/{lavada.Id}?formato={formato}");
            Assert.DoesNotContain("Refresco " + _luis, sola);
            Assert.DoesNotContain("RD$650.00", sola);
        }

        var lista = await cajero.TextoAsync("/Facturas");
        Assert.Contains($"Productos en la {productos.NumeroFormato}", lista);
        Assert.Contains($"Unida a la {lavada.NumeroFormato}", lista);
        Assert.Contains($"/Facturas/Imprimir/{lavada.Id}?junto=true", lista);
    }

    [Fact]
    public async Task El_lavador_no_puede_agregar_ni_ve_lo_que_se_agrego()
    {
        var lavada = DelLavador();
        var productos = await AgregarPorPantalla(await Sesion(Rol.Cajero), lavada);
        var luis = await Entrar(_luis);

        Assert.StartsWith("/AccesoDenegado", (await luis.GetAsync($"/Facturar?AgregarA={lavada.Id}")).Ruta());
        var r = await Http.PostAsync(luis, "/Facturar", "/Facturar?handler=Generar", ("AgregarA", lavada.Id.ToString()), ("Metodo", "Efectivo"),
            ("Productos[0].ProductoId", _refresco.ToString()), ("Productos[0].Cantidad", "1"));
        Assert.Contains(FacturaService.SoloCajaAgrega, await r.Content.TextoAsync());

        Assert.Equal(HttpStatusCode.NotFound, (await luis.GetAsync($"/Facturas/Detalle/{productos.Id}")).StatusCode);
        foreach (var url in new[] { $"/Facturas/Detalle/{lavada.Id}", $"/Facturas/Imprimir/{lavada.Id}?junto=true", "/Facturas" })
        {
            var html = await luis.TextoAsync(url);
            Assert.DoesNotContain(productos.NumeroFormato, html);
            Assert.DoesNotContain("Refresco", html);
            Assert.DoesNotContain("Agregar productos", html);
        }
    }

    [Fact]
    public async Task La_lista_ofrece_agregar_y_el_detalle_dice_por_que_no_se_puede()
    {
        const string no = "No se pueden agregar productos: ";
        var cajero = await Sesion(Rol.Cajero);
        var admin = await Sesion(Rol.Administrador);
        var lavada = DelLavador();
        var productos = await AgregarPorPantalla(cajero, lavada);
        foreach (var f in new[] { lavada, productos })
        {
            Assert.Contains($"href=\"/Facturar?AgregarA={f.Id}\"", await cajero.TextoAsync($"/Facturas?Numero={f.Numero}"));
            Assert.DoesNotContain(no, await cajero.TextoAsync($"/Facturas/Detalle/{f.Id}"));
        }
        Assert.DoesNotContain("AgregarA", await (await Entrar(_luis)).TextoAsync("/Facturas"));

        // Cancelada la primera: en ella no se repite el motivo; en la de los productos se nombra a la primera.
        await Http.PostAsync(admin, $"/Facturas/Detalle/{lavada.Id}", $"/Facturas/Detalle/{lavada.Id}?handler=Cancelar", ("Motivo", "error"));
        Assert.DoesNotContain(no, await cajero.TextoAsync($"/Facturas/Detalle/{lavada.Id}"));
        Assert.Contains($"{no}la primera factura ({lavada.NumeroFormato}) está cancelada. Cóbrelos en una factura nueva.", await cajero.TextoAsync($"/Facturas/Detalle/{productos.Id}"));
        Assert.DoesNotContain("AgregarA", await cajero.TextoAsync($"/Facturas?Numero={productos.Numero}"));

        // Solicitada la cancelación; quien llega por la dirección de agregar ve un solo aviso, no dos.
        var pedida = DelLavador();
        await Http.PostAsync(cajero, $"/Facturas/Detalle/{pedida.Id}", $"/Facturas/Detalle/{pedida.Id}?handler=Solicitar");
        Assert.Contains($"{no}esta factura tiene una cancelación solicitada.", await cajero.TextoAsync($"/Facturas/Detalle/{pedida.Id}"));
        var redirigida = await cajero.TextoAsync((await cajero.GetAsync($"/Facturar?AgregarA={pedida.Id}")).Ruta());
        Assert.Contains(FacturaService.SolicitadaAlAgregar, redirigida);
        Assert.DoesNotContain(no, redirigida);
        Assert.DoesNotContain(no, await (await Entrar(_luis)).TextoAsync($"/Facturas/Detalle/{pedida.Id}"));
    }

    [Fact]
    public async Task Cancelar_una_o_las_dos_desde_el_detalle()
    {
        var admin = await Sesion(Rol.Administrador);
        var lavada = DelLavador();
        var productos = await AgregarPorPantalla(admin, lavada);
        Assert.Contains("Cancelar también la factura unida", await admin.TextoAsync($"/Facturas/Detalle/{lavada.Id}"));

        // Solo los productos: el recibo único deja de ofrecerse y la lavada sale sola.
        await Http.PostAsync(admin, $"/Facturas/Detalle/{productos.Id}", $"/Facturas/Detalle/{productos.Id}?handler=Cancelar", ("Motivo", "no los quiso"));
        var detalle = await admin.TextoAsync($"/Facturas/Detalle/{lavada.Id}");
        Assert.DoesNotContain("Imprimir recibo único", detalle);
        Assert.DoesNotContain("Cancelar también", detalle);
        Assert.Contains("/Facturar?AgregarA=", detalle);
        Assert.DoesNotContain("Refresco", await admin.TextoAsync($"/Facturas/Imprimir/{lavada.Id}?junto=true"));

        // Se vuelven a agregar y ahora se cancela todo.
        var otra = await AgregarPorPantalla(admin, lavada);
        await Http.PostAsync(admin, $"/Facturas/Detalle/{lavada.Id}", $"/Facturas/Detalle/{lavada.Id}?handler=Cancelar", ("Motivo", "se fue"), ("IncluirUnidas", "true"));
        Assert.All(Leer(db => db.Facturas.AsNoTracking().Where(f => f.Id == lavada.Id || f.Id == otra.Id).ToList()), f => Assert.Equal(EstadoFactura.Cancelada, f.Estado));
        Assert.Contains("Facturas canceladas.", await admin.TextoAsync($"/Facturas/Detalle/{lavada.Id}"));

        // Con la lavada cancelada ya no se agrega: se vuelve al detalle con el motivo.
        Assert.Equal($"/Facturas/Detalle/{lavada.Id}", (await admin.GetAsync($"/Facturar?AgregarA={lavada.Id}")).Ruta());
        Assert.Contains(FacturaService.CanceladaAlAgregar, await admin.TextoAsync($"/Facturas/Detalle/{lavada.Id}"));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/Facturar?AgregarA=999999")).StatusCode);
    }
}
