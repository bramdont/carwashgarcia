using System.Net;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>EP-03 sobre la aplicación completa: permisos por URL y flujos de cada pantalla del almacén.</summary>
public class IntegracionAlmacenTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _app;
    public IntegracionAlmacenTests(AppFactory app) => _app = app;

    private async Task<HttpClient> Sesion(Rol rol)
    {
        var usuario = "u" + Guid.NewGuid().ToString("N")[..8];
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(c, usuario, "Secreta123")).StatusCode);
        return c;
    }

    private static string Unico(string prefijo) => prefijo + Guid.NewGuid().ToString("N")[..6];

    private int NuevoProducto(string nombre, string precio = "100", string? existencias = "10", bool exento = false) => _app.Servicio(sp =>
    {
        sp.GetRequiredService<InventarioService>().CrearAsync(nombre, precio, existencias, exento, "test", Rol.Administrador).GetAwaiter().GetResult();
        return sp.GetRequiredService<AppDbContext>().Productos.Single(p => p.Nombre == nombre).Id;
    });

    private Producto Leer(int id) => _app.Servicio(sp => sp.GetRequiredService<AppDbContext>().Productos.AsNoTracking().Single(p => p.Id == id));

    private void ForzarExistencias(int id, int existencias) => _app.Servicio(sp =>
    {
        var db = sp.GetRequiredService<AppDbContext>();
        db.Productos.Single(p => p.Id == id).Existencias = existencias;
        db.SaveChanges();
        return 0;
    });

    // ---------- Permisos por URL (RN-05, RN-41) ----------
    [Fact]
    public async Task El_cajero_consulta_registra_y_mueve_pero_no_edita()
    {
        var cajero = await Sesion(Rol.Cajero);
        var id = NuevoProducto(Unico("P"));
        foreach (var url in new[] { "/Almacen", "/Almacen/Crear", $"/Almacen/Movimiento/{id}", $"/Almacen/Historial/{id}" })
            Assert.Equal(HttpStatusCode.OK, (await cajero.GetAsync(url)).StatusCode);
        Assert.StartsWith("/AccesoDenegado", (await cajero.GetAsync($"/Almacen/Editar/{id}")).Ruta());

        var html = await cajero.TextoAsync("/Almacen");
        Assert.DoesNotContain("Dar de baja", html);   // los botones de administrador no se muestran
        Assert.DoesNotContain("/Almacen/Editar", html);
        Assert.Contains("Almacén", await cajero.TextoAsync("/Portal/Cajero")); // opción del menú
    }

    [Fact]
    public async Task El_administrador_ve_las_acciones_de_administrador()
    {
        var admin = await Sesion(Rol.Administrador);
        var nombre = Unico("P");
        var id = NuevoProducto(nombre);
        var html = await admin.TextoAsync("/Almacen");
        Assert.Contains(nombre, html);
        Assert.Contains("Dar de baja", html);
        Assert.Contains($"/Almacen/Editar/{id}", html);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/Almacen/Editar/{id}")).StatusCode);
    }

    [Fact]
    public async Task El_lavador_no_entra_al_almacen_y_sin_sesion_va_al_login()
    {
        var lavador = await Sesion(Rol.Lavador);
        var id = NuevoProducto(Unico("P"));
        foreach (var url in new[] { "/Almacen", "/Almacen/Crear", $"/Almacen/Movimiento/{id}", $"/Almacen/Historial/{id}", $"/Almacen/Editar/{id}" })
            Assert.StartsWith("/AccesoDenegado", (await lavador.GetAsync(url)).Ruta());
        Assert.DoesNotContain("Almacén", await lavador.TextoAsync("/Portal/Lavador"));
        Assert.StartsWith("/Login", (await _app.NuevoCliente().GetAsync("/Almacen")).Ruta());
    }

    [Fact]
    public async Task Un_producto_inexistente_da_404()
    {
        var admin = await Sesion(Rol.Administrador);
        foreach (var url in new[] { "/Almacen/Editar/999999", "/Almacen/Movimiento/999999", "/Almacen/Historial/999999" })
            Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(url)).StatusCode);
    }

    // ---------- HU-18 ----------
    [Fact]
    public async Task El_cajero_registra_un_producto_y_aparece_en_la_lista_con_su_entrada_inicial()
    {
        var cajero = await Sesion(Rol.Cajero);
        var nombre = Unico("Ambientador");
        var r = await Http.PostAsync(cajero, "/Almacen/Crear", "/Almacen/Crear", ("Nombre", nombre), ("Precio", "150,50"), ("Existencias", "8"), ("Exento", "true"));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);

        var lista = await cajero.TextoAsync("/Almacen");
        Assert.Contains($"«{nombre}» registrado", lista);
        Assert.Contains("RD$150.50", lista);
        Assert.Contains("Exento", lista);
        var p = _app.Servicio(sp => sp.GetRequiredService<AppDbContext>().Productos.AsNoTracking().Single(x => x.Nombre == nombre));
        Assert.Equal((150.50m, 8, true), (p.Precio, p.Existencias, p.ExentoItbis));
        Assert.Contains("Existencias iniciales", await cajero.TextoAsync($"/Almacen/Historial/{p.Id}"));
    }

    [Fact]
    public async Task Registrar_con_datos_invalidos_muestra_los_errores_y_conserva_lo_escrito()
    {
        var cajero = await Sesion(Rol.Cajero);
        var r = await Http.PostAsync(cajero, "/Almacen/Crear", "/Almacen/Crear", ("Nombre", ""), ("Precio", "abc"), ("Existencias", "-2"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var html = await r.Content.TextoAsync();
        Assert.Contains("El nombre del producto es obligatorio.", html);
        Assert.Contains("Escriba un precio mayor que cero", html);
        Assert.Contains("Escriba un número entero mayor o igual a cero", html);
        Assert.Contains("value=\"abc\"", html);

        var existente = Unico("Dup");
        NuevoProducto(existente);
        var dup = await Http.PostAsync(cajero, "/Almacen/Crear", "/Almacen/Crear", ("Nombre", existente.ToUpperInvariant()), ("Precio", "10"));
        Assert.Contains("Ya existe un producto con ese nombre.", await dup.Content.TextoAsync());
    }

    // ---------- HU-19 ----------
    [Fact]
    public async Task El_cajero_registra_una_entrada_y_una_salida_con_motivo()
    {
        var cajero = await Sesion(Rol.Cajero);
        var id = NuevoProducto(Unico("P"), existencias: "10");
        var url = $"/Almacen/Movimiento/{id}";
        Assert.Equal(HttpStatusCode.Redirect, (await Http.PostAsync(cajero, url, url, ("Tipo", "Entrada"), ("Cantidad", "5"), ("Motivo", "Compra"))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Http.PostAsync(cajero, url, url, ("Tipo", "Salida"), ("Cantidad", "3"), ("Motivo", "Merma"))).StatusCode);
        Assert.Equal(12, Leer(id).Existencias);

        var historial = await cajero.TextoAsync($"/Almacen/Historial/{id}");
        Assert.Contains("Compra", historial);
        Assert.Contains("Merma", historial);
        Assert.Contains("+5", historial);
        Assert.Contains("−3", historial);
    }

    [Fact] // CL-29
    public async Task Una_salida_sin_motivo_se_rechaza_en_la_pantalla()
    {
        var cajero = await Sesion(Rol.Cajero);
        var id = NuevoProducto(Unico("P"), existencias: "10");
        var url = $"/Almacen/Movimiento/{id}";
        var r = await Http.PostAsync(cajero, url, url, ("Tipo", "Salida"), ("Cantidad", "2"), ("Motivo", ""));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("El motivo es obligatorio en las salidas.", await r.Content.TextoAsync());
        Assert.Equal(10, Leer(id).Existencias);
    }

    // ---------- HU-20 ----------
    [Fact]
    public async Task El_administrador_edita_precio_y_exencion()
    {
        var admin = await Sesion(Rol.Administrador);
        var nombre = Unico("P");
        var id = NuevoProducto(nombre, precio: "100", exento: false);
        var url = $"/Almacen/Editar/{id}";
        var r = await Http.PostAsync(admin, url, url, ("Nombre", nombre), ("Precio", "175.25"), ("Exento", "true"));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        var p = Leer(id);
        Assert.Equal((175.25m, true), (p.Precio, p.ExentoItbis));
        Assert.Contains("Solo afectan a las facturas nuevas", await admin.TextoAsync("/Almacen"));

        var mal = await Http.PostAsync(admin, url, url, ("Nombre", nombre), ("Precio", "0"));
        Assert.Contains("Escriba un precio mayor que cero", await mal.Content.TextoAsync());
        Assert.Equal(175.25m, Leer(id).Precio);
    }

    [Fact] // HU-97
    public async Task El_administrador_cambia_el_nombre_desde_la_edicion()
    {
        var admin = await Sesion(Rol.Administrador);
        var (viejo, nuevo, otro) = (Unico("Viejo"), Unico("Nuevo"), Unico("Otro"));
        var id = NuevoProducto(viejo);
        NuevoProducto(otro);
        var url = $"/Almacen/Editar/{id}";
        Assert.Contains($"name=\"Nombre\" value=\"{viejo}\"", await admin.TextoAsync(url));

        Assert.Equal(HttpStatusCode.Redirect, (await Http.PostAsync(admin, url, url, ("Nombre", nuevo), ("Precio", "100"))).StatusCode);
        var lista = await admin.TextoAsync("/Almacen");
        Assert.Contains($"Cambios guardados en «{nuevo}»", lista);
        Assert.DoesNotContain(viejo, lista);

        var repetido = await (await Http.PostAsync(admin, url, url, ("Nombre", otro.ToUpperInvariant()), ("Precio", "100"))).Content.TextoAsync();
        Assert.Contains("Ya existe un producto con ese nombre.", repetido);
        Assert.Contains($"value=\"{otro.ToUpperInvariant()}\"", repetido); // conserva lo escrito
        Assert.Contains("El nombre del producto es obligatorio.", await (await Http.PostAsync(admin, url, url, ("Nombre", " "), ("Precio", "100"))).Content.TextoAsync());
        Assert.Equal(nuevo, Leer(id).Nombre);
    }

    [Fact] // HU-98: la página trae todas las filas y el buscador las filtra en el navegador
    public async Task El_buscador_del_almacen_conserva_lo_escrito_y_no_filtra_en_el_servidor()
    {
        var cajero = await Sesion(Rol.Cajero);
        var nombre = Unico("P");
        NuevoProducto(nombre);
        var html = await cajero.TextoAsync("/Almacen?Buscar=%22%3E%3Cb%3Ezzz");
        Assert.Contains(nombre, html);
        Assert.Contains("data-buscador=\"#productos\"", html);
        Assert.Matches(new System.Text.RegularExpressions.Regex(@"/js/buscador\.js\?v="), html);
        Assert.DoesNotContain("<b>zzz", await cajero.GetStringAsync("/Almacen?Buscar=%22%3E%3Cb%3Ezzz")); // lo escrito va escapado
        Assert.Equal(HttpStatusCode.OK, (await cajero.GetAsync("/js/buscador.js")).StatusCode);
    }

    [Fact] // CL-28: aunque el cajero intente el POST directo, se rechaza
    public async Task El_cajero_no_puede_modificar_un_precio_ni_con_un_post_directo()
    {
        var cajero = await Sesion(Rol.Cajero);
        var id = NuevoProducto(Unico("P"), precio: "100");
        var token = await Http.TokenAsync(cajero, "/Almacen/Crear");
        var r = await cajero.PostAsync($"/Almacen/Editar/{id}", new FormUrlEncodedContent([new("Precio", "1"), new("__RequestVerificationToken", token)]));
        Assert.StartsWith("/AccesoDenegado", r.Ruta());
        Assert.Equal(100m, Leer(id).Precio);
    }

    // ---------- HU-21 ----------
    [Fact]
    public async Task El_administrador_da_de_baja_y_reactiva_desde_la_lista()
    {
        var admin = await Sesion(Rol.Administrador);
        var nombre = Unico("P");
        var id = NuevoProducto(nombre);
        Assert.Equal(HttpStatusCode.Redirect, (await Http.PostAsync(admin, "/Almacen", $"/Almacen?handler=Estado&id={id}&activo=false")).StatusCode);
        Assert.False(Leer(id).Activo);
        var lista = await admin.TextoAsync("/Almacen");
        Assert.Contains("Producto dado de baja", lista);
        Assert.Contains(nombre, lista);       // sigue visible
        Assert.Contains("Dado de baja", lista);
        Assert.Contains("Reactivar", lista);

        Assert.Equal(HttpStatusCode.Redirect, (await Http.PostAsync(admin, "/Almacen", $"/Almacen?handler=Estado&id={id}&activo=true")).StatusCode);
        Assert.True(Leer(id).Activo);
    }

    [Fact]
    public async Task El_cajero_no_puede_dar_de_baja_con_un_post_directo()
    {
        var cajero = await Sesion(Rol.Cajero);
        var id = NuevoProducto(Unico("P"));
        var r = await Http.PostAsync(cajero, "/Almacen", $"/Almacen?handler=Estado&id={id}&activo=false");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains(InventarioService.SoloAdministrador, await r.Content.TextoAsync());
        Assert.True(Leer(id).Activo);
    }

    // ---------- HU-23 ----------
    [Fact]
    public async Task Las_existencias_negativas_se_resaltan_y_el_indicador_aparece_en_los_paneles_hasta_corregirlas()
    {
        var nombre = Unico("Neg");
        var id = NuevoProducto(nombre, existencias: "1");
        ForzarExistencias(id, -4); // lo que producirá una venta (EP-05)

        foreach (var rol in new[] { Rol.Cajero, Rol.Administrador })
        {
            var c = await Sesion(rol);
            // singular o plural según cuántos haya en la base compartida de la clase. En el Panel de administración el indicador es
            // la tarjeta DSH-06 del dashboard (HU-76 CA-9, v15); el Panel del cajero conserva el de HU-23.
            if (rol == Rol.Cajero) Assert.Contains("existencias negativas: registre las entradas que faltan.", await c.TextoAsync("/Portal/Cajero"));
            else
            {
                var panel = await c.TextoAsync("/Portal/Administrador");
                Assert.DoesNotContain("existencias negativas: registre las entradas que faltan.", panel);
                Assert.Matches(@"data-dsh=""DSH-06""[\s\S]*?data-valor class=""cg-kpi-valor"">[1-9]\d* <small>producto", panel);
            }
            var lista = await c.TextoAsync("/Almacen?Negativos=true");
            Assert.Contains(nombre, lista);
            Assert.Contains("text-error", lista);
            Assert.Contains("-4", lista);
        }

        var cajero = await Sesion(Rol.Cajero);
        var url = $"/Almacen/Movimiento/{id}";
        Assert.Equal(HttpStatusCode.Redirect, (await Http.PostAsync(cajero, url, url, ("Tipo", "Entrada"), ("Cantidad", "4"), ("Motivo", "Reposición"))).StatusCode);
        Assert.Equal(0, Leer(id).Existencias);
        Assert.Contains("Entrada de 4 registrada", await cajero.TextoAsync("/Almacen?Negativos=true")); // esta carga consume el aviso (que nombra el producto)
        Assert.DoesNotContain(nombre, await cajero.TextoAsync("/Almacen?Negativos=true")); // y la lista ya no incluye el producto
    }

    [Fact]
    public async Task Sin_productos_negativos_no_se_muestra_el_indicador()
    {
        var admin = await Sesion(Rol.Administrador);
        // Ninguna prueba deja negativos a propósito sin corregirlos salvo la anterior, que los corrige; se limpia por si acaso.
        _app.Servicio(sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            foreach (var p in db.Productos.Where(p => p.Existencias < 0)) p.Existencias = 0;
            db.SaveChanges();
            return 0;
        });
        var panel = await admin.TextoAsync("/Portal/Administrador");
        Assert.DoesNotContain("existencias negativas:", panel);
        Assert.Contains("Ningún producto en negativo.", panel); // DSH-06 en cero
        Assert.Contains("Ningún producto tiene existencias negativas.", await admin.TextoAsync("/Almacen?Negativos=true"));
    }

    // ---------- HU-91 costo de compra ----------
    [Fact]
    public async Task El_cajero_cambia_el_costo_y_el_administrador_lo_ve_en_la_campana_y_en_la_bandeja()
    {
        var cajero = await Sesion(Rol.Cajero);
        var admin = await Sesion(Rol.Administrador);
        var nombre = Unico("Cera");
        Assert.Equal(HttpStatusCode.Redirect, (await Http.PostAsync(cajero, "/Almacen/Crear", "/Almacen/Crear",
            ("Nombre", nombre), ("Costo", "90"), ("Precio", "150"), ("Existencias", "5"))).StatusCode);
        var id = _app.Servicio(sp => sp.GetRequiredService<AppDbContext>().Productos.Single(p => p.Nombre == nombre).Id);
        Assert.DoesNotContain("contador-avisos", await admin.TextoAsync("/Almacen")); // registrar no avisa

        var lista = await cajero.TextoAsync("/Almacen");
        Assert.Contains("RD$90.00", lista);
        Assert.Contains($"/Almacen/Costo/{id}", lista);
        Assert.DoesNotContain("Ganancia por unidad", lista); // solo el administrador
        Assert.Contains("RD$60.00 (40.0%)", await admin.TextoAsync("/Almacen"));

        var url = $"/Almacen/Costo/{id}";
        Assert.Contains("el administrador recibe un aviso", await cajero.TextoAsync(url));
        Assert.Contains("Escriba un costo mayor que cero", await (await Http.PostAsync(cajero, url, url, ("Costo", ""))).Content.TextoAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await Http.PostAsync(cajero, url, url, ("Costo", "160"))).StatusCode);
        Assert.Contains("se vende con pérdida", await cajero.TextoAsync("/Almacen"));

        Assert.Contains("Avisos: 1 cambio de costo sin ver", await admin.TextoAsync("/Portal/Administrador"));
        Assert.DoesNotContain("campana-avisos", await cajero.TextoAsync("/Almacen"));
        var bandeja = await admin.TextoAsync("/Solicitudes");
        foreach (var texto in new[] { nombre, "RD$90.00", "RD$160.00", "Sin ver" }) Assert.Contains(texto, bandeja);

        var aviso = _app.Servicio(sp => sp.GetRequiredService<AppDbContext>().AvisosCosto.Max(a => a.Id));
        Assert.Equal(HttpStatusCode.Redirect, (await Http.PostAsync(admin, "/Solicitudes", $"/Solicitudes?handler=Vistos&hastaId={aviso}")).StatusCode);
        bandeja = await admin.TextoAsync("/Solicitudes");
        Assert.DoesNotContain("contador-avisos", bandeja);
        Assert.Contains(nombre, bandeja); // el aviso visto se conserva
    }

    [Fact]
    public async Task El_costo_no_se_abre_para_el_lavador_ni_para_un_producto_inexistente()
    {
        var id = NuevoProducto(Unico("P"));
        Assert.StartsWith("/AccesoDenegado", (await (await Sesion(Rol.Lavador)).GetAsync($"/Almacen/Costo/{id}")).Ruta());
        Assert.Equal(HttpStatusCode.NotFound, (await (await Sesion(Rol.Cajero)).GetAsync("/Almacen/Costo/999999")).StatusCode);
    }

    [Fact]
    public async Task Editar_del_administrador_cambia_el_costo_sin_generar_aviso_y_admite_un_producto_sin_costo()
    {
        var admin = await Sesion(Rol.Administrador);
        var nombre = Unico("P");
        var id = NuevoProducto(nombre, precio: "100");
        var url = $"/Almacen/Editar/{id}";
        Assert.Equal(HttpStatusCode.Redirect, (await Http.PostAsync(admin, url, url, ("Nombre", nombre), ("Precio", "110"), ("Costo", ""))).StatusCode);
        Assert.Null(Leer(id).Costo);
        Assert.Contains("Sin costo", await admin.TextoAsync("/Almacen"));
        Assert.Equal(HttpStatusCode.Redirect, (await Http.PostAsync(admin, url, url, ("Nombre", nombre), ("Precio", "110"), ("Costo", "70"))).StatusCode);
        Assert.Equal(70m, Leer(id).Costo);
        Assert.Contains("no se puede dejar vacío", await (await Http.PostAsync(admin, url, url, ("Nombre", nombre), ("Precio", "110"), ("Costo", ""))).Content.TextoAsync());
        Assert.False(_app.Servicio(sp => sp.GetRequiredService<AppDbContext>().AvisosCosto.Any(a => a.ProductoId == id)));
    }
}
