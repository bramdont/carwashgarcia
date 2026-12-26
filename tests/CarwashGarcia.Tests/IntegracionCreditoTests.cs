using System.Net;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>EP-14, etapa 2, sobre la aplicación completa: pantallas, permisos, recibos y avisos.</summary>
public class IntegracionCreditoTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _app;
    private readonly string _luis = "l" + Guid.NewGuid().ToString("N")[..8], _nombre = "Cliente " + Guid.NewGuid().ToString("N")[..8];
    private readonly int _lavadorId, _cliente;

    public IntegracionCreditoTests(AppFactory app)
    {
        _app = app;
        _lavadorId = _app.AgregarUsuario(_luis, "Secreta123", Rol.Lavador).Id;
        _cliente = Leer(db =>
        {
            if (!db.Aperturas.Any(a => a.Estado == EstadoApertura.Abierta))
                db.Aperturas.Add(new AperturaCaja { FechaUtc = _app.Reloj.Ahora.UtcDateTime, Usuario = "semilla" });
            var c = db.Combinaciones.FirstOrDefault(x => x.TipoLavadoId == 1 && x.TipoVehiculoId == 2);
            if (c is null) db.Combinaciones.Add(c = new Combinacion { TipoLavadoId = 1, TipoVehiculoId = 2 });
            (c.Tarifa, c.ValorPago) = (1000m, 200m);
            return Prueba.Cliente(db, _nombre);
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

    private Task<HttpResponseMessage> Generar(HttpClient c, params (string, string)[] mas) =>
        Http.PostAsync(c, "/Facturar", "/Facturar?handler=Generar", [("Metodo", "Efectivo"), ("Lavadas[0].LavadoId", "1"), ("Lavadas[0].VehiculoId", "2"), ("Lavadas[0].LavadorId", _lavadorId.ToString()), .. mas]);

    private async Task<int> Credito(HttpClient c, string abono = "")
    {
        var r = await Generar(c, ("ClienteId", _cliente.ToString()), ("ACredito", "true"), ("Abono", abono));
        Assert.StartsWith("/Facturas/Detalle/", r.Ruta());
        return int.Parse(r.Ruta().Split('/')[^1]);
    }

    [Fact]
    public async Task Facturar_a_credito_cobrar_e_imprimir_de_principio_a_fin()
    {
        var cajero = await Sesion(Rol.Cajero);
        var pantalla = await cajero.TextoAsync("/Facturar");
        Assert.Contains("A crédito (se paga después)", pantalla);
        Assert.Contains("id=\"credito\" hidden", pantalla);
        Assert.Contains("no debe nada", await cajero.TextoAsync($"/Facturar?handler=Debe&cliente={_cliente}"));

        var id = await Credito(cajero, "300");
        var detalle = await cajero.TextoAsync($"/Facturas/Detalle/{id}");
        Assert.Contains($"Es a crédito: {_nombre} queda debiendo RD$700.00", detalle);
        Assert.Contains("Por cobrar", detalle);
        Assert.DoesNotContain("Pasar a crédito", detalle);
        Assert.Contains("ya debe RD$700.00 en 1 factura", await cajero.TextoAsync($"/Facturar?handler=Debe&cliente={_cliente}"));
        foreach (var formato in new[] { "termico", "carta" })
        {
            var hoja = await cajero.TextoAsync($"/Facturas/Imprimir/{id}?formato={formato}");
            foreach (var t in new[] { "A crédito", "Abonado", "RD$300.00", "Pendiente", "RD$700.00", "Vence" }) Assert.Contains(t, hoja);
        }
        Assert.Contains("Debe RD$700.00", await cajero.TextoAsync("/Facturas?Metodo=Credito"));

        Assert.Contains(_nombre, await cajero.TextoAsync("/Cuentas"));
        var url = $"/Cuentas/Cliente/{_cliente}";
        Assert.Contains("RD$700.00", await cajero.TextoAsync(url));
        var malo = await Http.PostAsync(cajero, url, url, ("Monto", "701"), ("Metodo", "Efectivo"), ("DebeVisto", "700.00"));
        Assert.Contains("no se puede cobrar más que eso", await malo.Content.TextoAsync());
        var viejo = await Http.PostAsync(cajero, url, url, ("Monto", "100"), ("Metodo", "Efectivo"), ("DebeVisto", "900.00"));
        Assert.Contains(CobroService.DeudaCambio, await viejo.Content.TextoAsync());
        var r = await Http.PostAsync(cajero, url, url, ("Monto", "700"), ("Metodo", "Transferencia"), ("Referencia", "TR-9"), ("DebeVisto", "700.00"), ("Facturas", id.ToString()));
        Assert.StartsWith("/Cuentas/Cobro/", r.Ruta());
        var cobro = r.Ruta().Split('/')[^1];

        var vista = await cajero.TextoAsync(r.Ruta());
        Assert.Contains("TR-9", vista);
        Assert.DoesNotContain("Revertir este cobro", vista);
        var recibo = await cajero.TextoAsync($"/Cuentas/Recibo/{cobro}");
        foreach (var t in new[] { "Recibo de pago", _nombre, "RD$700.00", "Debe a la fecha", "RD$0.00", "impresora.js" }) Assert.Contains(t, recibo);
        Assert.Contains("Pagada", await cajero.TextoAsync($"/Facturas/Detalle/{id}"));
        Assert.Contains("A crédito · pagada", await cajero.TextoAsync("/Facturas?Metodo=Credito"));
        Assert.DoesNotContain(_nombre, await cajero.TextoAsync("/Cuentas"));

        // Revertir: el cajero no puede; el administrador, sí.
        Assert.Contains(CobroService.SoloAdministrador, await (await Http.PostAsync(cajero, url, $"/Cuentas/Cobro/{cobro}?handler=Revertir", ("Motivo", "x"))).Content.TextoAsync());
        var admin = await Sesion(Rol.Administrador);
        Assert.Equal(HttpStatusCode.Redirect, (await Http.PostAsync(admin, $"/Cuentas/Cobro/{cobro}", $"/Cuentas/Cobro/{cobro}?handler=Revertir", ("Motivo", "Transferencia devuelta"))).StatusCode);
        Assert.Contains("COBRO REVERTIDO", await admin.TextoAsync($"/Cuentas/Recibo/{cobro}"));
        Assert.Contains(_nombre, await admin.TextoAsync("/Cuentas"));
        var panel = await admin.TextoAsync("/Portal/Administrador");
        Assert.Contains("data-dsh=\"DSH-12\"", panel);
        Assert.Contains("data-metodo=\"Credito\"", panel);
        Assert.Contains("Metodo=Credito", panel);
    }

    [Fact]
    public async Task Sin_cliente_no_hay_credito_y_lo_escrito_se_conserva()
    {
        var html = await (await Generar(await Sesion(Rol.Cajero), ("ACredito", "true"), ("Abono", "50"), ("Vence", "2026-01-15"))).Content.TextoAsync();
        Assert.Contains(CobroService.ClienteObligatorio, html);
        Assert.Contains("value=\"50\"", html);
        Assert.Contains("value=\"2026-01-15\"", html);
        Assert.Contains("id=\"credito\" class", html); // sigue abierto
    }

    [Fact]
    public async Task El_lavador_da_credito_pero_no_cobra_y_el_administrador_recibe_el_aviso()
    {
        var luis = await Entrar(_luis);
        var id = await Credito(luis);
        var detalle = await luis.TextoAsync($"/Facturas/Detalle/{id}");
        Assert.DoesNotContain("Cuentas por cobrar", detalle); // ni en su menú
        Assert.Contains("queda debiendo RD$1,000.00", detalle);
        Assert.DoesNotContain("/Cuentas/", detalle);
        foreach (var url in new[] { "/Cuentas", $"/Cuentas/Cliente/{_cliente}", "/Cuentas/Cobro/1", "/Cuentas/Recibo/1", "/Cuentas/Incobrables", $"/Cuentas/Incobrable/{id}", $"/Cuentas/Estado/{_cliente}", $"/Facturas/Credito/{id}" })
            Assert.StartsWith("/AccesoDenegado", (await luis.GetAsync(url)).Ruta());

        var admin = await Sesion(Rol.Administrador);
        var bandeja = await admin.TextoAsync("/Solicitudes");
        Assert.Matches("Avisos: .*crédito.* sin ver", bandeja);
        Assert.Contains("#creditos", bandeja);
        Assert.Contains(_nombre, bandeja);
        var ultimo = Leer(db => db.AvisosCredito.Max(a => a.Id));
        Assert.Equal(HttpStatusCode.Redirect, (await Http.PostAsync(admin, "/Solicitudes", $"/Solicitudes?handler=CreditosVistos&hastaId={ultimo}")).StatusCode);
        Assert.Contains("Avisos: ninguno sin ver", await admin.TextoAsync("/Solicitudes"));
    }

    [Fact]
    public async Task Pasar_a_credito_desde_el_detalle()
    {
        var cajero = await Sesion(Rol.Cajero);
        var id = (await Generar(cajero)).Ruta().Split('/')[^1];
        var (url, pasar) = ($"/Facturas/Detalle/{id}", $"/Facturas/Credito/{id}");
        Assert.Contains(pasar, await cajero.TextoAsync(url));
        Assert.Contains("RD$1,000.00", await cajero.TextoAsync(pasar));
        Assert.Contains(CobroService.ClienteObligatorio, await (await Http.PostAsync(cajero, pasar, pasar)).Content.TextoAsync());
        Assert.Equal(url, (await Http.PostAsync(cajero, pasar, pasar, ("ClienteId", _cliente.ToString()))).Ruta());
        Assert.Equal(url, (await cajero.GetAsync(pasar)).Ruta()); // ya es a crédito
        Assert.Contains(CobroService.YaEsACredito, await cajero.TextoAsync(url));
        var detalle = await cajero.TextoAsync(url);
        Assert.Contains("Se generó al contado y después se pasó a crédito", detalle);
        Assert.Contains($"<td class=\"der\">{_nombre}</td>", await cajero.TextoAsync($"/Facturas/Imprimir/{id}")); // el recibo nombra a quien debe
        Assert.Contains("data-total=\"credito\"", await cajero.TextoAsync("/Cierre"));
    }

    [Fact] // HU-112 a HU-114
    public async Task Antiguedad_estado_de_cuenta_e_incobrable_de_principio_a_fin()
    {
        var (cajero, admin) = (await Sesion(Rol.Cajero), await Sesion(Rol.Administrador));
        var id = await Credito(cajero, "300");
        var cuenta = $"/Cuentas/Cliente/{_cliente}";
        var lista = await cajero.TextoAsync("/Cuentas?atraso=al-dia");
        Assert.Contains("data-antiguedad", lista);
        Assert.Contains("En este tramo", lista);
        Assert.Contains(_nombre, lista);
        Assert.DoesNotContain(_nombre, await cajero.TextoAsync("/Cuentas?atraso=mas-90"));
        Assert.Contains(_nombre, await cajero.TextoAsync("/Cuentas?atraso=nada"));

        foreach (var formato in new[] { "termico", "carta" })
        {
            var hoja = await cajero.TextoAsync($"/Cuentas/Estado/{_cliente}?formato={formato}");
            foreach (var t in new[] { "Estado de cuenta", _nombre, "Abono n.º", "−RD$300.00", "RD$700.00", "DEBE" }) Assert.Contains(t, hoja);
            Assert.Equal(formato == "termico", hoja.Contains("impresora.js"));
        }
        var conFechas = (await cajero.TextoAsync($"/Cuentas/Estado/{_cliente}?desde=2025-01-01&formato=carta")).Replace("&amp;", "&");
        Assert.Contains("Saldo anterior", conFechas);
        // Cambiar de papel no pierde las fechas ni el formato.
        foreach (var formato in new[] { "termico", "carta" }) Assert.Contains($"?formato={formato}&desde=2025-01-01\"", conFechas);
        Assert.Equal(cuenta, (await cajero.GetAsync($"/Cuentas/Estado/{_cliente}?desde=2026-02-01&hasta=2026-01-01")).Ruta());
        Assert.Contains(Periodo.RangoInvalido, await cajero.TextoAsync(cuenta));
        Assert.Equal(HttpStatusCode.NotFound, (await cajero.GetAsync("/Cuentas/Estado/99999")).StatusCode);

        var url = $"/Cuentas/Incobrable/{id}";
        Assert.DoesNotContain(url, await cajero.TextoAsync(cuenta));
        Assert.Contains(CobroService.SoloAdministradorIncobrable, await cajero.TextoAsync(url));
        Assert.Contains(CobroService.SoloAdministradorIncobrable, await (await Http.PostAsync(cajero, cuenta, url, ("Motivo", "x"))).Content.TextoAsync());
        Assert.Contains(url, await admin.TextoAsync(cuenta));
        Assert.Contains(CobroService.MotivoIncobrable, await (await Http.PostAsync(admin, url, url, ("DebeVisto", "700.00"))).Content.TextoAsync());
        Assert.Equal(cuenta, (await Http.PostAsync(admin, url, url, ("Motivo", "Se mudó"), ("DebeVisto", "700.00"))).Ruta());

        Assert.Contains("Dadas por incobrables", await cajero.TextoAsync(cuenta));
        var perdidas = await cajero.TextoAsync("/Cuentas/Incobrables");
        Assert.Contains("Se mudó", perdidas);
        Assert.Contains(_nombre, perdidas);
        Assert.Contains("Incobrable", await cajero.TextoAsync($"/Facturas/Detalle/{id}"));
        Assert.Contains("Perdido RD$700.00", await cajero.TextoAsync("/Facturas?Metodo=Credito"));
        Assert.Contains("Sin pagar", await cajero.TextoAsync($"/Facturas/Imprimir/{id}"));
        Assert.Contains("RD$700.00 sin pagar", await cajero.TextoAsync($"/Facturar?handler=Debe&cliente={_cliente}"));
        Assert.Contains("Sin pagar, incobrable", await cajero.TextoAsync($"/Cuentas/Estado/{_cliente}"));
        var panel = await admin.TextoAsync("/Portal/Administrador");
        Assert.Contains("data-perdido", panel);
        Assert.Contains("data-sin-perdido", panel);

        Assert.Equal(cuenta, (await Http.PostAsync(admin, url, url + "?handler=Volver")).Ruta());
        Assert.DoesNotContain("Dadas por incobrables", await admin.TextoAsync(cuenta));
        Assert.StartsWith("/Cuentas/Cobro/", (await Http.PostAsync(cajero, cuenta, cuenta, ("Monto", "700"), ("Metodo", "Efectivo"))).Ruta());
    }

    [Fact] // CL-85
    public async Task Dar_de_baja_a_quien_debe_avisa_y_su_deuda_se_sigue_cobrando()
    {
        await Credito(await Sesion(Rol.Cajero));
        var admin = await Sesion(Rol.Administrador);
        await Http.PostAsync(admin, "/Clientes", $"/Clientes?handler=Estado&id={_cliente}&activo=false");
        Assert.Contains("Todavía debe RD$1,000.00", await admin.TextoAsync("/Clientes"));
        Assert.Contains("dado de baja", await admin.TextoAsync($"/Cuentas/Cliente/{_cliente}"));
        var r = await Http.PostAsync(admin, $"/Cuentas/Cliente/{_cliente}", $"/Cuentas/Cliente/{_cliente}", ("Monto", "1000"), ("Metodo", "Efectivo"));
        Assert.StartsWith("/Cuentas/Cobro/", r.Ruta());
    }
}
