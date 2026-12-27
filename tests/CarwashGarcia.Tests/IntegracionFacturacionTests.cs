using System.Net;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>EP-05 sobre la aplicación completa: permisos por URL y flujo de cada pantalla de facturación.</summary>
public class IntegracionFacturacionTests : IClassFixture<AppFactory>
{
    private const int Sencillo = 1, Profundo = 2, Motor = 1, Carro = 2;
    private readonly AppFactory _app;

    public IntegracionFacturacionTests(AppFactory app)
    {
        _app = app;
        Servicio(db =>
        {
            // Datos que necesita casi toda prueba: una apertura abierta y la combinación Sencillo × Carro completa.
            if (!db.Aperturas.Any(a => a.Estado == EstadoApertura.Abierta))
                db.Aperturas.Add(new AperturaCaja { FechaUtc = _app.Reloj.Ahora.UtcDateTime, Usuario = "semilla", FondoInicial = 0m });
            Combinacion(db, Sencillo, Carro, 250m, 100m);
            Combinacion(db, Sencillo, Motor, 100m, null); // incompleta: sin valor de pago
            db.SaveChanges();
        });
    }

    private static void Combinacion(AppDbContext db, int lavado, int vehiculo, decimal? tarifa, decimal? valor)
    {
        var c = db.Combinaciones.FirstOrDefault(x => x.TipoLavadoId == lavado && x.TipoVehiculoId == vehiculo);
        if (c is null) db.Combinaciones.Add(new Combinacion { TipoLavadoId = lavado, TipoVehiculoId = vehiculo, Tarifa = tarifa, ValorPago = valor });
    }

    private void Servicio(Action<AppDbContext> accion) => _app.Servicio(sp => { accion(sp.GetRequiredService<AppDbContext>()); return 0; });
    private T Leer<T>(Func<AppDbContext, T> f) => _app.Servicio(sp => f(sp.GetRequiredService<AppDbContext>()));

    private async Task<HttpClient> Sesion(Rol rol)
    {
        var usuario = "u" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);
        return c;
    }

    private int NuevoLavador() => _app.AgregarUsuario("l" + Guid.NewGuid().ToString("N")[..8], "Secreta123", Rol.Lavador).Id;

    private int NuevoProducto(string nombre, decimal precio = 100m, int existencias = 20, bool activo = true, bool exento = false)
    {
        var p = new Producto { Nombre = nombre, Precio = precio, Existencias = existencias, Activo = activo, ExentoItbis = exento };
        Servicio(db => { db.Productos.Add(p); db.SaveChanges(); });
        return p.Id;
    }

    private static string Unico(string prefijo) => prefijo + Guid.NewGuid().ToString("N")[..6];

    private static Task<HttpResponseMessage> Post(HttpClient c, string handler, params (string, string)[] campos) =>
        Http.PostAsync(c, "/Facturar", $"/Facturar?handler={handler}", campos);

    /// <summary>Campos del borrador con una lavada (Sencillo × Carro) y, opcionalmente, un producto.</summary>
    private List<(string, string)> Borrador(int lavadorId, int? productoId = null, int cantidad = 1, bool itbis = false, string metodo = "Efectivo", string referencia = "", string cliente = "")
    {
        var campos = new List<(string, string)>
        {
            ("ClienteId", cliente.Length == 0 ? "" : Leer(db => Prueba.Cliente(db, cliente)).ToString()), ("Metodo", metodo), ("Referencia", referencia),
            ("Lavadas[0].LavadoId", Sencillo.ToString()), ("Lavadas[0].VehiculoId", Carro.ToString()),
            ("Lavadas[0].Placa", "A1234"), ("Lavadas[0].LavadorId", lavadorId.ToString()),
        };
        if (itbis) campos.Add(("ConItbis", "true"));
        if (productoId is { } p) { campos.Add(("Productos[0].ProductoId", p.ToString())); campos.Add(("Productos[0].Cantidad", cantidad.ToString())); }
        return campos;
    }

    private Factura UltimaFactura() => Leer(db => db.Facturas.AsNoTracking().Include(f => f.Lavadas).Include(f => f.Productos).OrderByDescending(f => f.Id).First());

    // ---------- Permisos por URL ----------
    [Fact]
    public async Task Cajero_y_administrador_entran_a_facturar_y_a_facturas_y_las_ven_en_el_menu()
    {
        foreach (var (rol, portal) in new[] { (Rol.Cajero, "/Portal/Cajero"), (Rol.Administrador, "/Portal/Administrador") })
        {
            var c = await Sesion(rol);
            Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/Facturar")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/Facturas")).StatusCode);
            var menu = await c.TextoAsync(portal);
            Assert.Contains("Facturar", menu);
            Assert.Contains(">Lista de facturas</span>", menu); // RF-191: así no se confunde con «Facturar»
        }
    }

    [Fact]
    public async Task Sin_sesion_la_facturacion_lleva_al_login() =>
        Assert.StartsWith("/Login", (await _app.NuevoCliente().GetAsync("/Facturar")).Ruta());

    // ---------- HU-89: el lavador factura lavadas ----------
    [Fact] // RN-52: facturar no le abre lo demás del cajero
    public async Task El_lavador_entra_a_facturar_pero_no_a_la_caja_el_almacen_ni_el_cierre()
    {
        var lavador = await Sesion(Rol.Lavador);
        foreach (var url in new[] { "/Facturar", "/Facturas" })
            Assert.Equal(HttpStatusCode.OK, (await lavador.GetAsync(url)).StatusCode);
        foreach (var url in new[] { "/Caja", "/Almacen", "/Cierre", "/MisSolicitudes", "/Catalogos/Tarifas", "/Portal/Cajero", "/Solicitudes", "/Pagos" })
            Assert.StartsWith("/AccesoDenegado", (await lavador.GetAsync(url)).Ruta());
        Assert.StartsWith("/AccesoDenegado", (await Http.PostAsync(lavador, "/Portal/Lavador", "/Caja", ("Fondo", "0"))).Ruta());
    }

    [Fact]
    public async Task Al_lavador_no_se_le_ofrecen_productos_y_sale_preseleccionado()
    {
        var producto = Unico("Oculto");
        var id = NuevoProducto(producto);
        var (cliente, yo) = await SesionLavador();
        var html = await cliente.TextoAsync("/Facturar");
        Assert.DoesNotContain(producto, html);
        Assert.DoesNotContain("Agregar producto", html);
        Assert.Contains(FacturaService.SoloLavadas, html);
        Assert.Matches($"<option value=\"{yo.Id}\" selected(=\"selected\")?>", html);
        Assert.Contains("obligatoria con tarjeta o transferencia", html);

        // Aunque lo envíe a mano, ni se agrega ni se factura.
        var antes = Leer(db => db.Facturas.Count());
        var agregar = await (await Post(cliente, "AgregarProducto", ("NuevoProductoId", id.ToString()), ("NuevaCantidad", "1"))).Content.TextoAsync();
        Assert.DoesNotContain(producto, agregar);
        var generar = await Post(cliente, "Generar", [.. Borrador(yo.Id, id)]);
        Assert.Equal(HttpStatusCode.OK, generar.StatusCode);
        var rechazo = await generar.Content.TextoAsync();
        Assert.Contains(FacturaService.SoloLavadas, rechazo);
        Assert.DoesNotContain(producto, rechazo);
        Assert.Equal(antes, Leer(db => db.Facturas.Count()));
    }

    [Fact]
    public async Task El_lavador_factura_ve_e_imprime_lo_suyo_y_lo_ajeno_no_existe_para_el()
    {
        var (cliente, yo) = await SesionLavador();
        var cajero = await Sesion(Rol.Cajero);
        await Post(cajero, "Generar", [.. Borrador(yo.Id, cliente: "Ajena")]);
        var ajena = UltimaFactura();

        var r = await Post(cliente, "Generar", [.. Borrador(yo.Id, cliente: "Propia"), ("PagaCon", "1000")]);
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        var propia = UltimaFactura();
        Assert.Equal((yo.NombreUsuario, 750m), (propia.CajeroUsuario, propia.Devuelta));

        var lista = await cliente.TextoAsync("/Facturas");
        Assert.Contains("Mis facturas", lista);
        Assert.Contains(propia.NumeroFormato, lista);
        Assert.DoesNotContain(ajena.NumeroFormato, lista);
        Assert.DoesNotContain(ajena.NumeroFormato + "</td>", await cliente.TextoAsync($"/Facturas?Numero={ajena.Numero}"));

        var detalle = await cliente.TextoAsync($"/Facturas/Detalle/{propia.Id}");
        Assert.DoesNotContain("handler=Solicitar", detalle);
        Assert.DoesNotContain("handler=Cancelar", detalle);
        foreach (var url in new[] { $"/Facturas/Detalle/{ajena.Id}", $"/Facturas/Imprimir/{ajena.Id}", $"/Facturas/Imprimir/{ajena.Id}?formato=carta" })
            Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(url)).StatusCode);

        // Tampoco puede pedir ni hacer cancelaciones con un envío directo, ni de la suya ni de la ajena.
        foreach (var f in new[] { propia, ajena })
            foreach (var handler in new[] { "Solicitar", "Cancelar" })
                await Http.PostAsync(cliente, "/Facturar", $"/Facturas/Detalle/{f.Id}?handler={handler}", ("Motivo", "x"));
        Assert.All(new[] { propia.Id, ajena.Id }, id => Assert.Equal(EstadoFactura.Generada, Leer(db => db.Facturas.Single(f => f.Id == id).Estado)));
        Assert.Contains(propia.NumeroFormato, await cajero.TextoAsync("/Facturas")); // el cajero sí ve todas
    }

    [Fact] // la factura dice quién atendió, sea cajero o lavador
    public async Task La_factura_impresa_dice_Atendido_por()
    {
        var (cliente, yo) = await SesionLavador();
        await Post(cliente, "Generar", [.. Borrador(yo.Id)]);
        var f = UltimaFactura();
        foreach (var formato in new[] { "termico", "carta" })
        {
            var html = await cliente.TextoAsync($"/Facturas/Imprimir/{f.Id}?formato={formato}");
            Assert.Contains($"<td>Atendido por</td><td class=\"der\">{f.CajeroNombre}</td>", html);
            Assert.DoesNotContain("<td>Cajero</td>", html);
        }
    }

    private async Task<(HttpClient Cliente, Usuario Lavador)> SesionLavador()
    {
        var usuario = "v" + Guid.NewGuid().ToString("N")[..8];
        var yo = _app.AgregarUsuario(usuario, "Secreta123", Rol.Lavador);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);
        return (c, yo);
    }

    // ---------- HU-25: caja cerrada ----------
    [Fact]
    public async Task Sin_caja_abierta_facturar_pide_abrirla_y_no_deja_generar()
    {
        Servicio(db => { foreach (var a in db.Aperturas.Where(a => a.Estado == EstadoApertura.Abierta)) a.Estado = EstadoApertura.CierreEnviado; db.SaveChanges(); });
        try
        {
            var cajero = await Sesion(Rol.Cajero);
            var html = await cajero.TextoAsync("/Facturar");
            Assert.Contains(CajaService.CajaCerrada, html);
            Assert.Contains("Abrir caja", html);
            Assert.DoesNotContain("Generar factura", html);

            // HU-89: el lavador no puede abrirla, así que se le dice a quién pedírselo.
            var delLavador = await (await Sesion(Rol.Lavador)).TextoAsync("/Facturar");
            Assert.Contains(CajaService.CajaCerradaLavador, delLavador);
            Assert.DoesNotContain("Abrir caja", delLavador);

            var antes = Leer(db => db.Facturas.Count());
            var r = await Post(cajero, "Generar", Borrador(NuevoLavador()).ToArray());
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.Contains(CajaService.CajaCerrada, await r.Content.TextoAsync());
            Assert.Equal(antes, Leer(db => db.Facturas.Count()));
        }
        finally { Servicio(db => { db.Aperturas.Add(new AperturaCaja { FechaUtc = _app.Reloj.Ahora.UtcDateTime, Usuario = "semilla", FondoInicial = 0m }); db.SaveChanges(); }); }
    }

    // ---------- HU-26 a HU-31: flujo completo ----------
    [Fact]
    public async Task El_cajero_genera_una_factura_con_lavada_producto_ITBIS_y_tarjeta_y_ve_su_detalle()
    {
        var cajero = await Sesion(Rol.Cajero);
        var lavador = NuevoLavador();
        var producto = NuevoProducto(Unico("Cera"), precio: 100m, existencias: 20);
        var apertura = Leer(db => db.Aperturas.Single(a => a.Estado == EstadoApertura.Abierta).Id);

        var r = await Post(cajero, "Generar", Borrador(lavador, producto, cantidad: 2, itbis: true, metodo: "Tarjeta", referencia: "AP-778").ToArray());
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        var f = UltimaFactura();
        Assert.StartsWith($"/Facturas/Detalle/{f.Id}", r.Ruta());

        // lavada 250 + producto 100 × 2 = 450; ITBIS 45 + 36 = 81; total 531
        Assert.Equal((apertura, "Cliente general", MetodoPago.Tarjeta, "AP-778", 450m, 81m, 531m), (f.AperturaId, f.Cliente, f.MetodoPago, f.ReferenciaPago, f.Subtotal, f.Itbis, f.Total));
        Assert.Equal(18, Leer(db => db.Productos.Single(p => p.Id == producto).Existencias));

        var detalle = await cajero.TextoAsync(r.Ruta());
        Assert.Contains($"Factura {f.NumeroFormato} generada.", detalle);
        Assert.Contains("Cliente general", detalle);
        Assert.Contains("AP-778", detalle);
        Assert.Contains("RD$531.00", detalle);
        Assert.Contains("Lavado Sencillo — Carro · placa A1234", detalle);
        Assert.Contains("Imprimir (58 mm)", detalle);
    }

    [Fact]
    public async Task Al_generar_en_efectivo_el_aviso_dice_cuanto_devolver_segun_el_total_real()
    {
        var cajero = await Sesion(Rol.Cajero);
        // Lavada 250 + ITBIS 45 = 295: la devuelta sale del total calculado por el servidor.
        var r = await Post(cajero, "Generar", [.. Borrador(NuevoLavador(), itbis: true), ("PagaCon", "1,000")]);
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains($"Factura {UltimaFactura().NumeroFormato} generada. Recibido RD$1,000.00 · Devuelva RD$705.00.", await cajero.TextoAsync(r.Ruta()));

        // Un monto que no alcanza o que no se entiende no impide facturar.
        foreach (var (pagaCon, metodo) in new[] { ("100", "Efectivo"), ("abc", "Efectivo"), ("1000", "Tarjeta") })
        {
            r = await Post(cajero, "Generar", [.. Borrador(NuevoLavador(), metodo: metodo), ("PagaCon", pagaCon)]);
            Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
            Assert.DoesNotContain("Devuelva", await cajero.TextoAsync(r.Ruta()));
        }
    }

    [Fact]
    public async Task La_factura_impresa_y_su_detalle_muestran_lo_recibido_y_la_devuelta()
    {
        var cajero = await Sesion(Rol.Cajero);
        await Post(cajero, "Generar", [.. Borrador(NuevoLavador(), itbis: true), ("PagaCon", "1,000")]); // total 295
        var f = UltimaFactura();
        Assert.Equal((1000m, 705m), (f.MontoRecibido, f.Devuelta));
        foreach (var url in new[] { $"/Facturas/Imprimir/{f.Id}?formato=termico", $"/Facturas/Imprimir/{f.Id}?formato=carta" })
        {
            var html = await cajero.TextoAsync(url);
            Assert.Contains("<td>Recibido</td><td class=\"mon\">RD$1,000.00</td>", html);
            Assert.Contains("<td>Devuelta</td><td class=\"mon\">RD$705.00</td>", html);
        }
        var detalle = await cajero.TextoAsync($"/Facturas/Detalle/{f.Id}");
        Assert.Contains("<dt>Recibido</dt><dd>RD$1,000.00</dd>", detalle);
        Assert.Contains("<dt>Devuelta</dt><dd>RD$705.00</dd>", detalle);
    }

    [Fact]
    public async Task Pago_exacto_imprime_devuelta_en_cero()
    {
        var cajero = await Sesion(Rol.Cajero);
        await Post(cajero, "Generar", [.. Borrador(NuevoLavador()), ("PagaCon", "250")]);
        Assert.Contains("<td>Devuelta</td><td class=\"mon\">RD$0.00</td>", await cajero.TextoAsync($"/Facturas/Imprimir/{UltimaFactura().Id}"));
    }

    [Theory] // sin monto, con uno que no alcanza o no se entiende, o sin efectivo, la factura sale como siempre
    [InlineData("", "Efectivo")]
    [InlineData("100", "Efectivo")]
    [InlineData("abc", "Efectivo")]
    [InlineData("1000", "Tarjeta")]
    [InlineData("1000", "Transferencia")]
    public async Task Sin_un_monto_que_cubra_el_total_en_efectivo_no_se_guarda_ni_se_imprime(string pagaCon, string metodo)
    {
        var cajero = await Sesion(Rol.Cajero);
        var r = await Post(cajero, "Generar", [.. Borrador(NuevoLavador(), metodo: metodo), ("PagaCon", pagaCon)]);
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        var f = UltimaFactura();
        Assert.Null(f.MontoRecibido);
        Assert.Null(f.Devuelta);
        foreach (var url in new[] { $"/Facturas/Imprimir/{f.Id}", $"/Facturas/Imprimir/{f.Id}?formato=carta" })
        {
            var html = await cajero.TextoAsync(url);
            Assert.DoesNotContain("Recibido", html);
            Assert.DoesNotContain("Devuelta", html);
        }
    }

    [Fact]
    public async Task Lo_que_se_escribio_en_Paga_con_se_conserva_al_actualizar_y_se_oculta_si_no_es_efectivo()
    {
        var cajero = await Sesion(Rol.Cajero);
        var html = await (await Post(cajero, "Actualizar", [.. Borrador(NuevoLavador()), ("PagaCon", "1000")])).Content.TextoAsync();
        Assert.Contains("name=\"PagaCon\" value=\"1000\"", html);
        Assert.Contains("name=\"TotalVisto\" value=\"250.00\"", html);
        Assert.DoesNotContain("id=\"devuelta\" hidden", html);

        html = await (await Post(cajero, "Actualizar", [.. Borrador(NuevoLavador(), metodo: "Tarjeta"), ("PagaCon", "1000")])).Content.TextoAsync();
        Assert.Contains("id=\"devuelta\" hidden", html);
    }

    [Fact] // HU-36 criterio 1: no hay opción de editar y el servidor tampoco la ofrece
    public async Task El_detalle_de_una_factura_no_tiene_nada_para_editar()
    {
        var cajero = await Sesion(Rol.Cajero);
        var r = await Post(cajero, "Generar", Borrador(NuevoLavador()).ToArray());
        var url = r.Ruta();

        var html = await cajero.GetStringAsync(url);
        // Solo hay dos formularios: "Salir" del menú y "Solicitar cancelación" (la única transición permitida). Ninguno edita la factura.
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(html, "<form").Count);
        Assert.Contains("/Logout", html);
        Assert.Contains("handler=Solicitar", html);
        Assert.DoesNotContain("<textarea", html);
        Assert.DoesNotContain("<select", html);
        Assert.DoesNotContain("Editar", html);
        var post = await Http.PostAsync(cajero, url, url, ("Total", "1"));
        Assert.True((int)post.StatusCode >= 400, $"un POST al detalle debe rechazarse; devolvió {(int)post.StatusCode}");
        Assert.NotEqual(1m, UltimaFactura().Total);
    }

    [Fact] // HU-28 criterio 2 y HU-21 criterio 1: advertencia y productos activos
    public async Task Agregar_un_producto_con_existencias_insuficientes_advierte_y_los_dados_de_baja_no_se_ofrecen()
    {
        var cajero = await Sesion(Rol.Cajero);
        var poco = NuevoProducto(Unico("Poco"), existencias: 2);
        var baja = Unico("Baja");
        var idBaja = NuevoProducto(baja, activo: false);

        var pagina = await cajero.TextoAsync("/Facturar");
        Assert.DoesNotContain(baja, pagina);

        var r = await Post(cajero, "AgregarProducto", ("NuevoProductoId", poco.ToString()), ("NuevaCantidad", "5"));
        var html = await r.Content.TextoAsync();
        Assert.Contains("Existencias insuficientes", html);
        Assert.Contains("se facturan 5 y hay 2 en existencias", html);
        Assert.Contains("Actualice la existencia en el almacén", html);

        var rechazo = await Post(cajero, "AgregarProducto", ("NuevoProductoId", idBaja.ToString()), ("NuevaCantidad", "1"));
        Assert.Contains("Elija un producto activo del almacén.", await rechazo.Content.TextoAsync());
        var cantidadInvalida = await Post(cajero, "AgregarProducto", ("NuevoProductoId", poco.ToString()), ("NuevaCantidad", "0"));
        Assert.Contains("La cantidad debe ser un entero entre 1 y 10,000.", await cantidadInvalida.Content.TextoAsync());
    }

    [Fact] // HU-27 criterios 2, 5 y 6; HU-15 criterio 3
    public async Task Agregar_una_lavada_usa_la_tarifa_y_rechaza_las_combinaciones_incompletas()
    {
        var cajero = await Sesion(Rol.Cajero);
        var lavador = NuevoLavador();

        var pagina = await cajero.TextoAsync("/Facturar");
        Assert.Contains("value=\"1\" selected", pagina.Replace(" selected=\"selected\"", " selected").Replace("selected=\"\"", "selected")); // Sencillo por defecto

        var ok = await Post(cajero, "AgregarLavada", ("NuevoLavadoId", Sencillo.ToString()), ("NuevoVehiculoId", Carro.ToString()), ("NuevaPlaca", "Z999"), ("NuevoLavadorId", lavador.ToString()));
        var html = await ok.Content.TextoAsync();
        Assert.Contains("Sencillo × Carro", html);
        Assert.Contains("RD$250.00", html);
        Assert.Contains("Z999", html);

        var incompleta = await Post(cajero, "AgregarLavada", ("NuevoLavadoId", Sencillo.ToString()), ("NuevoVehiculoId", Motor.ToString()), ("NuevoLavadorId", lavador.ToString()));
        var error = await incompleta.Content.TextoAsync();
        Assert.Contains("No se puede agregar la lavada: la combinación Sencillo × Motor no tiene valor de pago.", error);
        Assert.DoesNotContain("Sencillo × Motor</span>", error); // y no se agregó la línea

        var sinVehiculo = await Post(cajero, "AgregarLavada", ("NuevoLavadoId", Sencillo.ToString()), ("NuevoVehiculoId", "0"));
        Assert.Contains("Elija el tipo de vehículo de la lavada.", await sinVehiculo.Content.TextoAsync());
    }

    [Fact] // HU-27 criterio 4 (CL-04)
    public async Task Generar_con_una_lavada_sin_lavador_se_rechaza_e_indica_cual()
    {
        var cajero = await Sesion(Rol.Cajero);
        var antes = Leer(db => db.Facturas.Count());
        var campos = Borrador(NuevoLavador());
        campos.RemoveAll(c => c.Item1 == "Lavadas[0].LavadorId");
        campos.Add(("Lavadas[0].LavadorId", ""));
        var r = await Post(cajero, "Generar", campos.ToArray());
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("Lavada 1 (Sencillo × Carro): no tiene lavador asignado.", await r.Content.TextoAsync());
        Assert.Equal(antes, Leer(db => db.Facturas.Count()));
    }

    [Fact] // CL-06
    public async Task Generar_una_factura_vacia_se_rechaza()
    {
        var cajero = await Sesion(Rol.Cajero);
        var r = await Post(cajero, "Generar", ("ClienteId", ""), ("Metodo", "Efectivo"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("Agregue al menos una lavada o un producto para generar la factura.", await r.Content.TextoAsync());
    }

    [Fact]
    public async Task Quitar_una_lavada_o_un_producto_las_saca_del_borrador()
    {
        var cajero = await Sesion(Rol.Cajero);
        var lavador = NuevoLavador();
        var producto = Unico("Quitar");
        var id = NuevoProducto(producto);

        var campos = Borrador(lavador, id).ToList();
        campos.AddRange([("Lavadas[1].LavadoId", Sencillo.ToString()), ("Lavadas[1].VehiculoId", Carro.ToString()), ("Lavadas[1].Placa", "SEGUNDA"), ("Lavadas[1].LavadorId", lavador.ToString())]);
        var quitada = await Http.PostAsync(cajero, "/Facturar", "/Facturar?handler=QuitarLavada&indice=0", campos.ToArray());
        var html = await quitada.Content.TextoAsync();
        Assert.Contains("SEGUNDA", html);
        Assert.DoesNotContain("A1234", html); // la primera ya no está

        var sinProducto = await Http.PostAsync(cajero, "/Facturar", "/Facturar?handler=QuitarProducto&indice=0", Borrador(lavador, id).ToArray());
        Assert.Contains("Aún no hay productos.", await sinProducto.Content.TextoAsync());
    }

    // ---------- HU-33 consultar ----------
    [Fact]
    public async Task El_listado_busca_por_numero_y_por_fechas_y_muestra_estado_total_y_metodo()
    {
        var cajero = await Sesion(Rol.Cajero);
        var cliente = Unico("Cliente");
        await Post(cajero, "Generar", Borrador(NuevoLavador(), metodo: "Transferencia", cliente: cliente).ToArray());
        var f = UltimaFactura();

        var lista = await cajero.TextoAsync("/Facturas");
        Assert.Contains(f.NumeroFormato, lista);
        Assert.Contains(cliente, lista);
        Assert.Contains("RD$250.00", lista);
        Assert.Contains("Transferencia", lista);
        Assert.Contains("Generada", lista);

        var porNumero = await cajero.TextoAsync($"/Facturas?Numero={f.Numero}");
        Assert.Contains(cliente, porNumero);
        Assert.Contains("00000001", await cajero.TextoAsync("/Facturas?Numero=1")); // los ceros a la izquierda no estorban
        Assert.Contains("No hay facturas que coincidan.", await cajero.TextoAsync("/Facturas?Numero=99999999"));
        Assert.Contains("solo lleva dígitos", await cajero.TextoAsync("/Facturas?Numero=abc"));

        var hoy = DateOnly.FromDateTime(f.FechaUtc.ToLocalTime()).ToString("yyyy-MM-dd");
        Assert.Contains(cliente, await cajero.TextoAsync($"/Facturas?Desde={hoy}&Hasta={hoy}"));
        Assert.Contains("No hay facturas que coincidan.", await cajero.TextoAsync("/Facturas?Desde=2000-01-01&Hasta=2000-01-31"));
        Assert.Contains("no puede ser posterior", await cajero.TextoAsync("/Facturas?Desde=2030-02-01&Hasta=2030-01-01"));
    }

    [Fact]
    public async Task Una_factura_inexistente_da_404()
    {
        var cajero = await Sesion(Rol.Cajero);
        Assert.Equal(HttpStatusCode.NotFound, (await cajero.GetAsync("/Facturas/Detalle/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cajero.GetAsync("/Facturas/Imprimir/999999")).StatusCode);
    }

    // ---------- HU-34 y HU-35 imprimir y reimprimir ----------
    [Fact]
    public async Task La_factura_se_imprime_en_58_mm_y_en_carta_con_los_datos_del_negocio_y_la_leyenda_fiscal()
    {
        Servicio(db =>
        {
            var n = db.DatosNegocio.First();
            n.Direccion = "Av. Central 5, Santo Domingo";
            n.Rnc = "131123456";
            n.Telefono = "809-555-0196";
            db.SaveChanges();
        });
        var cajero = await Sesion(Rol.Cajero);
        var producto = NuevoProducto(Unico("Cera"), exento: true);
        await Post(cajero, "Generar", Borrador(NuevoLavador(), producto, itbis: true, metodo: "Tarjeta", referencia: "9988", cliente: "Ana Pérez").ToArray());
        var f = UltimaFactura();

        foreach (var (formato, medida) in new[] { ("termico", "58mm auto"), ("carta", "letter") })
        {
            var html = await cajero.TextoAsync($"/Facturas/Imprimir/{f.Id}?formato={formato}");
            Assert.Contains(medida, html);                                   // tamaño de página de impresión
            Assert.Contains("Av. Central 5, Santo Domingo", html);            // criterio 1: dirección y RNC
            Assert.Contains("RNC: 131123456", html);
            Assert.Contains("Tel.: 809-555-0196", html);                      // HU-96
            Assert.Contains(f.NumeroFormato, html);
            Assert.Contains("Ana Pérez", html);
            Assert.Contains(f.CajeroNombre, html);
            Assert.Contains("Lavado Sencillo — Carro (A1234)", html);
            Assert.Contains("(E)", html);                                     // el producto exento va marcado
            Assert.Contains("Tarjeta", html);
            Assert.Contains("9988", html);
            Assert.Contains("RD$", html);                                     // criterio 3
            Assert.Contains("Este documento no es un comprobante fiscal.", html); // criterio 4
            Assert.DoesNotContain("COPIA", html.ToUpperInvariant());          // HU-35 criterio 2: sin marca de copia
        }
        Assert.Contains("58mm auto", await cajero.TextoAsync($"/Facturas/Imprimir/{f.Id}")); // por defecto, térmico
    }

    [Fact] // La impresora térmica usa papel de 58 mm: la hoja mide 58 mm y los renglones no usan la tabla de tres columnas
    public async Task La_factura_termica_se_adapta_al_papel_de_58_mm()
    {
        var cajero = await Sesion(Rol.Cajero);
        var producto = NuevoProducto(Unico("Ambientador"));
        await Post(cajero, "Generar", Borrador(NuevoLavador(), producto, cliente: "Ana Pérez").ToArray());
        var f = UltimaFactura();

        var termico = await cajero.TextoAsync($"/Facturas/Imprimir/{f.Id}?formato=termico");
        Assert.Contains("width: 58mm", termico);                  // la hoja en pantalla y al imprimir
        Assert.Contains("size: 58mm auto", termico);              // tamaño de página: ancho del rollo, alto según el contenido
        Assert.DoesNotContain("80mm", termico);
        Assert.Contains("Térmico 58 mm", termico);
        Assert.Contains("class=\"item\"", termico);               // descripción a lo ancho y, debajo, cantidad × precio e importe
        Assert.Matches(@" × RD\$\d", termico);           // RNF-30: sin espacio entre RD$ y la cifra
        Assert.DoesNotContain("<th class=\"der\">Cant.</th>", termico); // sin la tabla de tres columnas, que no cabe en 48 mm
        // Legibilidad en la térmica (RawBT la imprime como imagen en blanco y negro): negro puro, negrita y tamaño suficiente
        Assert.Contains("color: #000;", termico);
        Assert.Contains("font-size: 13px; font-weight: 700;", termico);
        Assert.DoesNotContain("#999", termico);

        var carta = await cajero.TextoAsync($"/Facturas/Imprimir/{f.Id}?formato=carta");
        Assert.Contains("<th class=\"der\">Cant.</th>", carta);   // la carta conserva la tabla
        Assert.DoesNotContain("58mm", carta);
        // HU-94: la impresión directa por Bluetooth es solo del formato térmico, y el botón nace oculto hasta saber si el navegador puede
        Assert.Contains("<button type=\"button\" id=\"imprimir-bt\" hidden>Imprimir por Bluetooth</button>", termico);
        Assert.Contains("/js/impresora.js", termico);
        Assert.DoesNotContain("impresora.js", carta);
    }

    [Fact] // HU-35 criterio 1 y 3
    public async Task El_administrador_tambien_reimprime_y_la_reimpresion_es_igual_a_la_original()
    {
        var cajero = await Sesion(Rol.Cajero);
        await Post(cajero, "Generar", Borrador(NuevoLavador(), cliente: "Reimpresión").ToArray());
        var f = UltimaFactura();
        var admin = await Sesion(Rol.Administrador);

        var original = await cajero.TextoAsync($"/Facturas/Imprimir/{f.Id}?formato=carta");
        var reimpresion = await admin.TextoAsync($"/Facturas/Imprimir/{f.Id}?formato=carta");
        Assert.Equal(original, reimpresion);
        Assert.Equal(EstadoFactura.Generada, Leer(db => db.Facturas.Single(x => x.Id == f.Id).Estado)); // reimprimir no cambia nada
    }

    // ---------- HU-22 ----------
    [Fact]
    public async Task El_historial_del_almacen_muestra_la_factura_vinculada_a_cada_venta()
    {
        var cajero = await Sesion(Rol.Cajero);
        var producto = NuevoProducto(Unico("Historial"));
        await Post(cajero, "Generar", Borrador(NuevoLavador(), producto, cantidad: 3).ToArray());
        var f = UltimaFactura();

        var html = await cajero.TextoAsync($"/Almacen/Historial/{producto}");
        Assert.Contains($"Venta · factura {f.NumeroFormato}", html);
        Assert.Contains("−3", html);
        Assert.Contains($"/Facturas/Detalle/{f.Id}", html); // enlace a la factura
    }

    // ---------- HU-101: facturar sin recargar ----------
    [Fact] // RN-59, CL-69: se factura con los precios vigentes, pero no con un total distinto del que se vio
    public async Task Si_el_total_cambio_mientras_se_armaba_la_factura_se_avisa_y_no_se_genera()
    {
        var cajero = await Sesion(Rol.Cajero);
        var lavador = NuevoLavador();
        var antes = Leer(db => db.Facturas.Count());

        var html = System.Net.WebUtility.HtmlDecode(await (await Post(cajero, "Generar", [.. Borrador(lavador, itbis: true), ("TotalVisto", "236.00")])).Content.ReadAsStringAsync());
        Assert.Contains("el total era RD$236.00 y ahora es RD$295.00", html);
        Assert.Contains("name=\"TotalVisto\" value=\"295.00\"", html); // ya con el total nuevo, la segunda vez se genera
        Assert.Contains("Sencillo × Carro", html);
        Assert.Equal(antes, Leer(db => db.Facturas.Count()));

        var r = await Post(cajero, "Generar", [.. Borrador(lavador, itbis: true), ("TotalVisto", "295.00")]);
        Assert.StartsWith("/Facturas/Detalle/", r.Ruta());
        Assert.Equal(295m, UltimaFactura().Total);
    }

    [Fact]
    public async Task Los_datos_para_facturar_exigen_sesion_y_al_lavador_no_le_dan_los_productos()
    {
        Assert.NotEqual(HttpStatusCode.OK, (await _app.NuevoCliente().GetAsync("/Facturar?handler=Datos")).StatusCode);
        var nombre = Unico("Cera ");
        NuevoProducto(nombre, 5);

        var cajero = System.Text.Json.JsonDocument.Parse(await (await Sesion(Rol.Cajero)).GetStringAsync("/Facturar?handler=Datos")).RootElement;
        Assert.Contains(cajero.GetProperty("productos").EnumerateObject(), p => p.Value.GetProperty("nombre").GetString() == nombre);
        var completa = cajero.GetProperty("combinaciones").GetProperty($"{Sencillo}-{Carro}");
        Assert.Equal(250m, completa.GetProperty("precio").GetDecimal());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, completa.GetProperty("problema").ValueKind);
        Assert.Contains("no tiene valor de pago", cajero.GetProperty("combinaciones").GetProperty($"{Sencillo}-{Motor}").GetProperty("problema").GetString());

        var lavador = System.Text.Json.JsonDocument.Parse(await (await Sesion(Rol.Lavador)).GetStringAsync("/Facturar?handler=Datos")).RootElement;
        Assert.Empty(lavador.GetProperty("productos").EnumerateObject());
    }

    [Fact]
    public async Task La_lista_de_productos_filtra_por_nombre_y_los_datos_traen_el_mismo_detalle()
    {
        var nombre = Unico("Cera ");
        var id = NuevoProducto(nombre, 5);
        var c = await Sesion(Rol.Cajero);

        var html = System.Net.WebUtility.HtmlDecode(await c.GetStringAsync("/Facturar"));
        Assert.Contains("id=\"NuevoProductoId\" name=\"NuevoProductoId\" data-selector=\"nombre\"", html);
        var datos = System.Text.Json.JsonDocument.Parse(await c.GetStringAsync("/Facturar?handler=Datos")).RootElement;
        var detalle = datos.GetProperty("productos").GetProperty(id.ToString()).GetProperty("detalle").GetString();
        Assert.Equal("RD$5.00 · existencias 20", detalle);
        Assert.Contains($"data-nombre=\"{nombre}\" data-detalle=\"{detalle}\">{nombre} · {detalle}</option>", html); // sin JavaScript se lee completo
    }

    // ---------- HU-99 y HU-100 ----------
    [Fact]
    public async Task El_lavado_personalizado_pide_el_monto_y_lo_cobra()
    {
        var personalizado = Leer(db => db.TiposLavado.Single(t => t.MontoAlFacturar).Id);
        var c = await Sesion(Rol.Lavador); // también lo factura el lavador
        var lavador = NuevoLavador();

        Assert.Contains("data-personalizado hidden", await c.GetStringAsync("/Facturar")); // con Sencillo no se pide
        var sinMonto = System.Net.WebUtility.HtmlDecode(await (await Post(c, "AgregarLavada", ("NuevoLavadoId", personalizado.ToString()), ("NuevoVehiculoId", Carro.ToString()))).Content.ReadAsStringAsync());
        Assert.Contains("escriba el monto de la lavada", sinMonto);
        Assert.DoesNotContain("data-personalizado hidden", sinMonto);

        var con = await (await Post(c, "AgregarLavada", ("NuevoLavadoId", personalizado.ToString()), ("NuevoVehiculoId", Carro.ToString()), ("NuevoMonto", "875.50"), ("NuevoPago", "300"), ("NuevoLavadorId", lavador.ToString()))).Content.ReadAsStringAsync();
        Assert.Contains("name=\"Lavadas[0].Monto\" value=\"875.50\"", con);
        Assert.Contains("RD$875.50", con);
        Assert.Contains("Pago al lavador: RD$300.00", con);

        var r = await Post(c, "Generar", ("Metodo", "Efectivo"), ("Lavadas[0].LavadoId", personalizado.ToString()), ("Lavadas[0].VehiculoId", Carro.ToString()), ("Lavadas[0].LavadorId", lavador.ToString()), ("Lavadas[0].Monto", "875.50"), ("Lavadas[0].Pago", "300"));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal((875.50m, 300m), Leer(db => { var l = db.FacturaLavadas.Single(l => l.LavadorId == lavador); return (l.PrecioBase, l.ValorPago); }));
        Assert.False(Leer(db => db.Combinaciones.Any(x => x.TipoLavadoId == personalizado)));
    }

    [Fact]
    public async Task El_administrador_elimina_y_restaura_un_tipo_de_lavado_desde_la_pantalla()
    {
        var nombre = Unico("Quitar ");
        Servicio(db => { db.TiposLavado.Add(new TipoLavado { Nombre = nombre }); db.SaveChanges(); });
        var id = Leer(db => db.TiposLavado.Single(t => t.Nombre == nombre).Id);
        var admin = await Sesion(Rol.Administrador);
        Task<HttpResponseMessage> Cambiar(HttpClient c, string eliminar) => Http.PostAsync(c, "/Catalogos/Tipos/lavado", $"/Catalogos/Tipos/lavado?handler=Eliminar&id={id}&eliminar={eliminar}", []);

        Assert.Equal(HttpStatusCode.Redirect, (await Cambiar(admin, "true")).StatusCode);
        Assert.DoesNotContain(nombre, await admin.GetStringAsync("/Facturar"));
        Assert.DoesNotContain(nombre, await admin.GetStringAsync("/Catalogos/Tarifas"));
        Assert.Contains($"Restaurar {nombre}", await admin.GetStringAsync("/Catalogos/Tipos/lavado"));

        Assert.Equal(HttpStatusCode.Redirect, (await Cambiar(admin, "false")).StatusCode);
        Assert.Contains(nombre, await admin.GetStringAsync("/Facturar"));
    }
}
