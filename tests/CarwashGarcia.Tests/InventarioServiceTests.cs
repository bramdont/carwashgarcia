using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>EP-03: reglas del almacén sobre la base real (SQLite en memoria).</summary>
public class InventarioServiceTests : IDisposable
{
    private readonly BaseDatos _bd = new();
    private readonly InventarioService _inv;
    public InventarioServiceTests() => _inv = new InventarioService(_bd.Db, _bd.Reloj);
    public void Dispose() => _bd.Dispose();

    private async Task<int> NuevoProducto(string nombre = "Ambientador", string precio = "150", string? existencias = "10", bool exento = false)
    {
        var r = await _inv.CrearAsync(nombre, precio, existencias, exento, "cajero1", Rol.Cajero);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return await _bd.Db.Productos.Where(p => p.Nombre == nombre).Select(p => p.Id).SingleAsync();
    }

    // ---------- HU-18 registrar producto ----------
    [Theory]
    [InlineData(Rol.Cajero)]
    [InlineData(Rol.Administrador)]
    public async Task Cajero_y_administrador_registran_productos(Rol rol)
    {
        var r = await _inv.CrearAsync("Cera", "275.50", "5", true, "u", rol);
        Assert.True(r.Ok);
        var p = await _bd.Db.Productos.AsNoTracking().SingleAsync();
        Assert.Equal(("Cera", 275.50m, 5, true, true), (p.Nombre, p.Precio, p.Existencias, p.ExentoItbis, p.Activo));
    }

    [Fact]
    public async Task El_lavador_no_puede_registrar_productos()
    {
        var r = await _inv.CrearAsync("Cera", "10", "1", false, "u", Rol.Lavador);
        Assert.False(r.Ok);
        Assert.Equal(0, await _bd.Db.Productos.CountAsync());
    }

    [Fact] // HU-18 criterio 4
    public async Task Las_existencias_iniciales_generan_un_movimiento_de_entrada()
    {
        var id = await NuevoProducto(existencias: "12");
        var m = await _bd.Db.Movimientos.AsNoTracking().SingleAsync(x => x.ProductoId == id);
        Assert.Equal((TipoMovimiento.Entrada, 12, OrigenMovimiento.Inicial, "cajero1"), (m.Tipo, m.Cantidad, m.Origen, m.Usuario));
        Assert.Equal(_bd.Reloj.Ahora.UtcDateTime, m.FechaUtc);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    public async Task Sin_existencias_iniciales_no_hay_movimiento_y_el_producto_queda_en_cero(string? iniciales)
    {
        var id = await NuevoProducto(existencias: iniciales);
        Assert.Equal(0, (await _inv.ObtenerAsync(id))!.Existencias);
        Assert.Equal(0, await _bd.Db.Movimientos.CountAsync());
    }

    [Theory]
    [InlineData("", "10", "1", "Nombre")]
    [InlineData("   ", "10", "1", "Nombre")]
    [InlineData("X", "0", "1", "Precio")]
    [InlineData("X", "-5", "1", "Precio")]
    [InlineData("X", "abc", "1", "Precio")]
    [InlineData("X", "10.505", "1", "Precio")]
    [InlineData("X", "10", "-1", "Existencias")]
    [InlineData("X", "10", "1.5", "Existencias")]
    [InlineData("X", "10", "abc", "Existencias")]
    [InlineData("X", "10", "1000001", "Existencias")]
    public async Task Datos_invalidos_no_registran_nada(string nombre, string precio, string existencias, string campoConError)
    {
        var r = await _inv.CrearAsync(nombre, precio, existencias, false, "u", Rol.Cajero);
        Assert.False(r.Ok);
        Assert.True(r.Errores.ContainsKey(campoConError));
        Assert.Equal(0, await _bd.Db.Productos.CountAsync());
    }

    [Fact]
    public async Task El_nombre_es_unico_sin_distinguir_mayusculas_y_se_recorta()
    {
        await NuevoProducto("Shampoo");
        var dup = await _inv.CrearAsync("  SHAMPOO ", "10", "1", false, "u", Rol.Cajero);
        Assert.Contains("Ya existe un producto con ese nombre.", dup.Errores["Nombre"]);
        Assert.Equal(1, await _bd.Db.Productos.CountAsync());
        Assert.False((await _inv.CrearAsync(new string('a', 101), "10", "1", false, "u", Rol.Cajero)).Ok);
    }

    [Fact]
    public async Task Crear_un_producto_queda_en_la_bitacora()
    {
        var id = await NuevoProducto("Cera", "99.99", "3", true);
        var a = await _bd.Db.AuditLogs.AsNoTracking().SingleAsync(x => x.Accion == "Producto.Crear");
        Assert.Equal(("Producto", id.ToString(), "cajero1", null), (a.Entidad, a.EntidadId, a.Usuario, a.ValorAnterior));
        Assert.Contains("Cera", a.ValorNuevo);
        Assert.Contains("99.99", a.ValorNuevo);
    }

    // ---------- HU-17 consultar ----------
    [Fact]
    public async Task Un_producto_activo_puede_tener_cero_existencias_y_la_lista_trae_todos_los_datos()
    {
        await NuevoProducto("Zeta", "10", "0", exento: true);
        await NuevoProducto("Alfa", "20", "4");
        var lista = await _inv.ListarAsync();
        Assert.Equal(["Alfa", "Zeta"], lista.Select(p => p.Nombre)); // ordenada por nombre
        var zeta = lista.Single(p => p.Nombre == "Zeta");
        Assert.Equal((10m, 0, true, true), (zeta.Precio, zeta.Existencias, zeta.ExentoItbis, zeta.Activo));
    }

    // ---------- HU-19 movimientos ----------
    [Fact]
    public async Task Una_entrada_suma_y_una_salida_resta_y_se_guarda_todo_el_detalle()
    {
        var id = await NuevoProducto(existencias: "10");
        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(5));
        Assert.True((await _inv.RegistrarMovimientoAsync(id, TipoMovimiento.Entrada, "5", "Compra", "cajero1", Rol.Cajero)).Ok);
        Assert.True((await _inv.RegistrarMovimientoAsync(id, TipoMovimiento.Salida, "3", "  Merma  ", "admin1", Rol.Administrador)).Ok);

        Assert.Equal(12, (await _inv.ObtenerAsync(id))!.Existencias);
        var salida = await _bd.Db.Movimientos.AsNoTracking().SingleAsync(m => m.Tipo == TipoMovimiento.Salida);
        Assert.Equal((id, 3, "Merma", OrigenMovimiento.Manual, "admin1"), (salida.ProductoId, salida.Cantidad, salida.Motivo, salida.Origen, salida.Usuario));
        Assert.Equal(_bd.Reloj.Ahora.UtcDateTime, salida.FechaUtc);
    }

    [Fact] // CL-29
    public async Task Una_salida_sin_motivo_no_se_registra()
    {
        var id = await NuevoProducto(existencias: "10");
        foreach (var motivo in new[] { null, "", "   " })
        {
            var r = await _inv.RegistrarMovimientoAsync(id, TipoMovimiento.Salida, "2", motivo, "u", Rol.Cajero);
            Assert.False(r.Ok);
            Assert.Equal("El motivo es obligatorio en las salidas.", r.Errores["Motivo"]);
        }
        Assert.Equal(10, (await _inv.ObtenerAsync(id))!.Existencias);
        Assert.Equal(1, await _bd.Db.Movimientos.CountAsync()); // solo el de las existencias iniciales
    }

    [Fact]
    public async Task Una_entrada_no_exige_motivo()
    {
        var id = await NuevoProducto(existencias: "0");
        Assert.True((await _inv.RegistrarMovimientoAsync(id, TipoMovimiento.Entrada, "4", null, "u", Rol.Cajero)).Ok);
        Assert.Equal(4, (await _inv.ObtenerAsync(id))!.Existencias);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("2.5")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("1000001")]
    public async Task La_cantidad_debe_ser_un_entero_positivo(string? cantidad)
    {
        var id = await NuevoProducto(existencias: "10");
        var r = await _inv.RegistrarMovimientoAsync(id, TipoMovimiento.Entrada, cantidad, "x", "u", Rol.Cajero);
        Assert.False(r.Ok);
        Assert.True(r.Errores.ContainsKey("Cantidad"));
        Assert.Equal(10, (await _inv.ObtenerAsync(id))!.Existencias);
    }

    [Fact]
    public async Task Una_salida_manual_no_puede_dejar_las_existencias_en_negativo()
    {
        var id = await NuevoProducto(existencias: "3");
        var r = await _inv.RegistrarMovimientoAsync(id, TipoMovimiento.Salida, "4", "Prueba", "u", Rol.Cajero);
        Assert.False(r.Ok);
        Assert.Contains("supera las existencias disponibles (3)", r.Errores["Cantidad"]);
        Assert.Equal(3, (await _inv.ObtenerAsync(id))!.Existencias);
        Assert.True((await _inv.RegistrarMovimientoAsync(id, TipoMovimiento.Salida, "3", "Prueba", "u", Rol.Cajero)).Ok); // justo lo que hay
        Assert.Equal(0, (await _inv.ObtenerAsync(id))!.Existencias);
    }

    [Fact]
    public async Task El_lavador_no_puede_registrar_movimientos_y_un_producto_inexistente_se_rechaza()
    {
        var id = await NuevoProducto();
        Assert.False((await _inv.RegistrarMovimientoAsync(id, TipoMovimiento.Entrada, "1", null, "u", Rol.Lavador)).Ok);
        Assert.False((await _inv.RegistrarMovimientoAsync(9999, TipoMovimiento.Entrada, "1", null, "u", Rol.Cajero)).Ok);
    }

    [Fact] // HU-19 criterio 4
    public async Task Cada_movimiento_queda_en_la_bitacora_con_existencias_antes_y_despues()
    {
        var id = await NuevoProducto("Cera", existencias: "10");
        await _inv.RegistrarMovimientoAsync(id, TipoMovimiento.Salida, "4", "Uso interno", "cajero1", Rol.Cajero);
        var a = await _bd.Db.AuditLogs.AsNoTracking().SingleAsync(x => x.Accion == "Movimiento.Registrar");
        Assert.Equal(("Movimiento", id.ToString(), "cajero1"), (a.Entidad, a.EntidadId, a.Usuario));
        Assert.Contains("\"existencias\":10", a.ValorAnterior);
        Assert.Contains("\"existencias\":6", a.ValorNuevo);
        Assert.Contains("Uso interno", a.ValorNuevo);
    }

    // ---------- HU-20 modificar precio y exención ----------
    [Fact] // CL-28
    public async Task Solo_el_administrador_modifica_precio_y_exencion()
    {
        var id = await NuevoProducto(precio: "100", exento: false);
        var cajero = await _inv.ModificarAsync(id, "999", true, "cajero1", Rol.Cajero);
        Assert.Equal(InventarioService.SoloAdministrador, cajero.Errores["General"]);
        var p = (await _inv.ObtenerAsync(id))!;
        Assert.Equal((100m, false), (p.Precio, p.ExentoItbis));

        Assert.True((await _inv.ModificarAsync(id, "125,50", true, "admin1", Rol.Administrador)).Ok);
        p = (await _inv.ObtenerAsync(id))!;
        Assert.Equal((125.50m, true), (p.Precio, p.ExentoItbis));
    }

    [Fact]
    public async Task Modificar_deja_valor_anterior_y_nuevo_en_la_bitacora_y_sin_cambios_no_registra_nada()
    {
        var id = await NuevoProducto("Cera", "100", "2", false);
        await _inv.ModificarAsync(id, "120", true, "admin1", Rol.Administrador);
        var a = await _bd.Db.AuditLogs.AsNoTracking().SingleAsync(x => x.Accion == "Producto.Modificar");
        Assert.Contains("\"precio\":100", a.ValorAnterior);
        Assert.Contains("\"exentoItbis\":false", a.ValorAnterior);
        Assert.Contains("\"precio\":120", a.ValorNuevo);
        Assert.Contains("\"exentoItbis\":true", a.ValorNuevo);

        await _inv.ModificarAsync(id, "120", true, "admin1", Rol.Administrador);
        Assert.Equal(1, await _bd.Db.AuditLogs.CountAsync(x => x.Accion == "Producto.Modificar"));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("x")]
    public async Task Un_precio_invalido_no_modifica_nada(string precio)
    {
        var id = await NuevoProducto(precio: "100");
        var r = await _inv.ModificarAsync(id, precio, false, "admin1", Rol.Administrador);
        Assert.True(r.Errores.ContainsKey("Precio"));
        Assert.Equal(100m, (await _inv.ObtenerAsync(id))!.Precio);
        Assert.False((await _inv.ModificarAsync(9999, "10", false, "admin1", Rol.Administrador)).Ok);
    }

    [Fact] // HU-97
    public async Task El_administrador_cambia_el_nombre_y_queda_en_la_bitacora()
    {
        var id = await NuevoProducto("Cera", "100", "7");
        Assert.True((await _inv.ModificarAsync(id, "100", false, "admin1", Rol.Administrador, nombre: "  Cera Premium ")).Ok);
        var p = (await _inv.ObtenerAsync(id))!;
        Assert.Equal(("Cera Premium", 100m, 7), (p.Nombre, p.Precio, p.Existencias));
        var a = await _bd.Db.AuditLogs.AsNoTracking().SingleAsync(x => x.Accion == "Producto.Modificar");
        Assert.Contains("\"nombre\":\"Cera\"", a.ValorAnterior);
        Assert.Contains("\"nombre\":\"Cera Premium\"", a.ValorNuevo);

        Assert.True((await _inv.ModificarAsync(id, "100", false, "admin1", Rol.Administrador, nombre: "CERA premium")).Ok); // solo mayúsculas
        Assert.Equal("CERA premium", (await _inv.ObtenerAsync(id))!.Nombre);
        Assert.True((await _inv.ModificarAsync(id, "100", false, "admin1", Rol.Administrador, nombre: "CERA premium")).Ok); // sin cambios
        Assert.Equal(2, await _bd.Db.AuditLogs.CountAsync(x => x.Accion == "Producto.Modificar"));
    }

    [Fact] // HU-97
    public async Task Un_nombre_invalido_repetido_o_cambiado_por_un_cajero_no_se_guarda()
    {
        var id = await NuevoProducto("Cera");
        await NuevoProducto("Jabón");
        foreach (var (nombre, error) in new[] { ("", "El nombre del producto es obligatorio."), ("   ", "El nombre del producto es obligatorio."),
                     (new string('a', 101), "El nombre no puede pasar de 100 caracteres."), (" jabón ", "Ya existe un producto con ese nombre.") })
            Assert.Equal(error, (await _inv.ModificarAsync(id, "999", true, "admin1", Rol.Administrador, nombre: nombre)).Errores["Nombre"]);
        Assert.Equal(InventarioService.SoloAdministrador, (await _inv.ModificarAsync(id, "150", false, "cajero1", Rol.Cajero, nombre: "Otro")).Errores["General"]);
        _bd.Db.ChangeTracker.Clear();
        var p = (await _inv.ObtenerAsync(id))!;
        Assert.Equal(("Cera", 150m, false), (p.Nombre, p.Precio, p.ExentoItbis));
        Assert.True((await _inv.ModificarAsync(id, "150", false, "admin1", Rol.Administrador, nombre: new string('a', 100))).Ok);
    }

    [Fact]
    public async Task Modificar_no_cambia_las_existencias_ni_el_nombre()
    {
        var id = await NuevoProducto("Cera", "100", "7");
        await _inv.ModificarAsync(id, "200", true, "admin1", Rol.Administrador);
        var p = (await _inv.ObtenerAsync(id))!;
        Assert.Equal(("Cera", 7), (p.Nombre, p.Existencias));
    }

    // ---------- HU-21 baja y reactivación ----------
    [Fact]
    public async Task El_administrador_da_de_baja_y_reactiva_conservando_el_historial()
    {
        var id = await NuevoProducto(existencias: "5");
        Assert.True((await _inv.DarDeBajaAsync(id, "admin1", Rol.Administrador)).Ok);
        Assert.False((await _inv.ObtenerAsync(id))!.Activo);
        Assert.False(await _inv.DisponibleParaFacturarAsync(id)); // CL-03
        Assert.Single(await _inv.ListarAsync());                  // sigue visible en el almacén
        Assert.Single(await _inv.HistorialAsync(id));             // y conserva su historial

        Assert.True((await _inv.ReactivarAsync(id, "admin1", Rol.Administrador)).Ok);
        Assert.True((await _inv.ObtenerAsync(id))!.Activo);
        Assert.True(await _inv.DisponibleParaFacturarAsync(id));
    }

    [Fact]
    public async Task El_cajero_no_puede_dar_de_baja_ni_reactivar()
    {
        var id = await NuevoProducto();
        Assert.Equal(InventarioService.SoloAdministrador, (await _inv.DarDeBajaAsync(id, "c", Rol.Cajero)).Errores["General"]);
        Assert.True((await _inv.ObtenerAsync(id))!.Activo);
        await _inv.DarDeBajaAsync(id, "admin1", Rol.Administrador);
        Assert.False((await _inv.ReactivarAsync(id, "c", Rol.Cajero)).Ok);
        Assert.False((await _inv.ObtenerAsync(id))!.Activo);
    }

    [Fact]
    public async Task Baja_y_reactivacion_quedan_en_la_bitacora_y_repetirlas_se_rechaza()
    {
        var id = await NuevoProducto();
        await _inv.DarDeBajaAsync(id, "admin1", Rol.Administrador);
        Assert.False((await _inv.DarDeBajaAsync(id, "admin1", Rol.Administrador)).Ok);
        await _inv.ReactivarAsync(id, "admin1", Rol.Administrador);
        Assert.False((await _inv.ReactivarAsync(id, "admin1", Rol.Administrador)).Ok);
        Assert.Equal(1, await _bd.Db.AuditLogs.CountAsync(x => x.Accion == "Producto.Baja" && x.Usuario == "admin1"));
        Assert.Equal(1, await _bd.Db.AuditLogs.CountAsync(x => x.Accion == "Producto.Reactivar" && x.Usuario == "admin1"));
        Assert.False((await _inv.DarDeBajaAsync(9999, "admin1", Rol.Administrador)).Ok);
    }

    [Fact] // un producto dado de baja sigue admitiendo movimientos para poder corregir sus existencias
    public async Task Un_producto_dado_de_baja_admite_movimientos_de_correccion()
    {
        var id = await NuevoProducto(existencias: "2");
        await _inv.DarDeBajaAsync(id, "admin1", Rol.Administrador);
        Assert.True((await _inv.RegistrarMovimientoAsync(id, TipoMovimiento.Entrada, "3", "Ajuste", "c", Rol.Cajero)).Ok);
        Assert.Equal(5, (await _inv.ObtenerAsync(id))!.Existencias);
    }

    // ---------- HU-22 historial ----------
    [Fact]
    public async Task El_historial_lista_los_movimientos_del_mas_reciente_al_mas_antiguo_solo_de_ese_producto()
    {
        var a = await NuevoProducto("A", existencias: "10");
        var b = await NuevoProducto("B", existencias: "1");
        _bd.Reloj.Avanzar(TimeSpan.FromHours(1));
        await _inv.RegistrarMovimientoAsync(a, TipoMovimiento.Salida, "2", "Merma", "cajero1", Rol.Cajero);
        _bd.Reloj.Avanzar(TimeSpan.FromHours(1));
        await _inv.RegistrarMovimientoAsync(a, TipoMovimiento.Entrada, "6", "Compra", "admin1", Rol.Administrador);

        var h = await _inv.HistorialAsync(a);
        Assert.Equal(3, h.Count);
        Assert.Equal([(TipoMovimiento.Entrada, 6, "Compra", "admin1"), (TipoMovimiento.Salida, 2, "Merma", "cajero1"), (TipoMovimiento.Entrada, 10, "Existencias iniciales", "cajero1")],
            h.Select(m => (m.Tipo, m.Cantidad, m.Motivo, m.Usuario)));
        Assert.Equal(OrigenMovimiento.Inicial, h[^1].Origen);
        Assert.Single(await _inv.HistorialAsync(b));
        Assert.Empty(await _inv.HistorialAsync(9999));
    }

    [Fact] // HU-22 criterio 2: el movimiento automático de una venta muestra la factura vinculada
    public async Task Un_movimiento_de_venta_conserva_la_factura_vinculada()
    {
        var id = await NuevoProducto(existencias: "5");
        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(1));
        await Vender(id, 2);
        var factura = await _bd.Db.Facturas.AsNoTracking().SingleAsync();

        var h = await _inv.HistorialAsync(id);
        Assert.Equal(2, h.Count);
        Assert.Equal((OrigenMovimiento.Venta, TipoMovimiento.Salida, 2, factura.Id, factura.Numero), (h[0].Origen, h[0].Tipo, h[0].Cantidad, h[0].FacturaId, h[0].FacturaNumero));
        Assert.Equal($"Venta factura {factura.NumeroFormato}", h[0].Motivo);
        Assert.Null(h[1].FacturaId); // las existencias iniciales no tienen factura
    }

    // ---------- HU-23 existencias negativas ----------
    [Fact]
    public async Task El_indicador_cuenta_y_lista_los_productos_negativos_y_sale_al_registrar_la_entrada_que_corrige()
    {
        var a = await NuevoProducto("A", existencias: "5");
        var b = await NuevoProducto("B", existencias: "2");
        await NuevoProducto("Normal", existencias: "9");
        // Las existencias negativas las producen las ventas (EP-05); aquí se simulan con un movimiento de venta.
        await Vender(a, 8);
        await Vender(b, 3);
        Assert.Equal(2, await _inv.ContarNegativosAsync());

        var lista = await _inv.NegativosAsync();
        Assert.Equal([("A", -3), ("B", -1)], lista.Select(p => (p.Nombre, p.Existencias)));
        Assert.Equal(["A", "B"], (await _inv.ListarAsync(soloNegativos: true)).Select(p => p.Nombre));

        // una entrada de 3 deja A en 0: sale de la lista
        Assert.True((await _inv.RegistrarMovimientoAsync(a, TipoMovimiento.Entrada, "3", "Reposición", "c", Rol.Cajero)).Ok);
        Assert.Equal(1, await _inv.ContarNegativosAsync());
        Assert.Equal("B", (await _inv.NegativosAsync()).Single().Nombre);
    }

    [Fact]
    public async Task Sin_negativos_el_indicador_esta_en_cero()
    {
        await NuevoProducto(existencias: "0");
        Assert.Equal(0, await _inv.ContarNegativosAsync());
        Assert.Empty(await _inv.NegativosAsync());
    }

    [Fact]
    public async Task Una_salida_manual_sobre_un_producto_negativo_se_rechaza()
    {
        var id = await NuevoProducto(existencias: "1");
        await Vender(id, 4); // -3
        var r = await _inv.RegistrarMovimientoAsync(id, TipoMovimiento.Salida, "1", "Merma", "c", Rol.Cajero);
        Assert.False(r.Ok);
        Assert.Equal(-3, (await _inv.ObtenerAsync(id))!.Existencias);
    }

    /// <summary>Vende de verdad por la facturación: una salida por venta que puede dejar el producto en negativo (CL-01).</summary>
    private async Task Vender(int productoId, int cantidad)
    {
        var caja = new CajaService(_bd.Db, _bd.Reloj);
        if (await caja.VigenteAsync() is null) Assert.True((await caja.AbrirAsync("0", "cajero1", Rol.Cajero)).Ok);
        var borrador = new BorradorFactura(null, false, MetodoPago.Efectivo, null, [], [new ProductoFila { ProductoId = productoId, Cantidad = cantidad }]);
        var (r, _) = await new FacturaService(_bd.Db, _bd.Reloj).GenerarAsync(borrador, "cajero1", "Cajero Uno", Rol.Cajero);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
    }

    // ---------- HU-91 costo de compra ----------
    private async Task<int> ConCosto(string? costo, string precio = "150", string nombre = "Cera")
    {
        Assert.True((await _inv.CrearAsync(nombre, precio, "10", false, "cajero1", Rol.Cajero, costo)).Ok);
        return (await _bd.Db.Productos.SingleAsync(p => p.Nombre == nombre)).Id;
    }

    [Fact]
    public async Task El_costo_se_registra_aparte_del_precio_y_es_opcional()
    {
        var con = (await _inv.ObtenerAsync(await ConCosto("90,50")))!;
        var sin = (await _inv.ObtenerAsync(await ConCosto(" ", nombre: "Agua")))!;
        Assert.Equal((150m, (decimal?)90.50m), (con.Precio, con.Costo));
        Assert.Null(sin.Costo); // «Sin costo», no cero
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("abc")]
    [InlineData("1.234")]
    public async Task Un_costo_invalido_no_registra_ni_modifica(string costo)
    {
        Assert.True((await _inv.CrearAsync("Mala", "10", "1", false, "u", Rol.Cajero, costo)).Errores.ContainsKey("Costo"));
        var id = await ConCosto("90");
        Assert.True((await _inv.CambiarCostoAsync(id, costo, "cajero1", Rol.Cajero)).Errores.ContainsKey("Costo"));
        Assert.True((await _inv.ModificarAsync(id, "150", false, "admin1", Rol.Administrador, costo)).Errores.ContainsKey("Costo"));
        Assert.Equal(90m, (await _inv.ObtenerAsync(id))!.Costo);
        Assert.Equal(0, await _inv.ContarAvisosCostoAsync());
    }

    [Fact]
    public async Task Si_el_cajero_cambia_un_costo_registrado_el_administrador_recibe_el_aviso_completo()
    {
        _bd.AgregarUsuario("cajera9", "Clave-QA-2026", Rol.Cajero, nombre: "Ana Pérez");
        var id = await ConCosto("90");
        Assert.True((await _inv.CambiarCostoAsync(id, "110.50", "cajera9", Rol.Cajero)).Ok);

        var a = Assert.Single(await _inv.AvisosCostoAsync(Rol.Administrador));
        Assert.Equal(("Cera", 90m, 110.50m, "cajera9", "Ana Pérez"), (a.Producto, a.CostoAnterior, a.CostoNuevo, a.Usuario, a.UsuarioNombre));
        Assert.Equal(_bd.Reloj.GetUtcNow().UtcDateTime, a.FechaUtc);
        Assert.Null(a.VistoUtc);
        var log = await _bd.Db.AuditLogs.SingleAsync(x => x.Accion == "Producto.Costo");
        Assert.Contains("\"costo\":90.00", log.ValorAnterior);
        Assert.Contains("\"costo\":110.50", log.ValorNuevo);
    }

    [Fact]
    public async Task No_avisa_el_registro_inicial_ni_guardar_lo_mismo_ni_el_cambio_del_administrador()
    {
        var id = await ConCosto(null);
        Assert.True((await _inv.CambiarCostoAsync(id, "90", "cajero1", Rol.Cajero)).Ok);          // completa el que faltaba
        _bd.Db.ChangeTracker.Clear();
        Assert.True((await _inv.CambiarCostoAsync(id, "90.00", "cajero1", Rol.Cajero)).Ok);       // sin cambio
        Assert.True((await _inv.CambiarCostoAsync(id, "95", "admin1", Rol.Administrador)).Ok);
        Assert.True((await _inv.ModificarAsync(id, "150", false, "admin1", Rol.Administrador, "97")).Ok);
        Assert.Equal(97m, (await _inv.ObtenerAsync(id))!.Costo);
        Assert.Equal(0, await _inv.ContarAvisosCostoAsync());
        Assert.Equal(2, await _bd.Db.AuditLogs.CountAsync(x => x.Accion == "Producto.Costo"));    // la bitácora sí los tiene
    }

    [Fact]
    public async Task El_lavador_no_cambia_el_costo_y_solo_el_administrador_ve_y_marca_los_avisos()
    {
        var id = await ConCosto("90");
        Assert.False((await _inv.CambiarCostoAsync(id, "1", "lav", Rol.Lavador)).Ok);
        await _inv.CambiarCostoAsync(id, "100", "cajero1", Rol.Cajero);
        Assert.Empty(await _inv.AvisosCostoAsync(Rol.Cajero));
        Assert.False((await _inv.MarcarAvisosVistosAsync(int.MaxValue, "cajero1", Rol.Cajero)).Ok);
        Assert.Equal(1, await _inv.ContarAvisosCostoAsync());
    }

    [Fact]
    public async Task Marcar_vistos_no_toca_un_aviso_que_llego_despues_de_abrir_la_pantalla()
    {
        var id = await ConCosto("90");
        await _inv.CambiarCostoAsync(id, "100", "cajero1", Rol.Cajero);
        var enPantalla = (await _inv.AvisosCostoAsync(Rol.Administrador)).Max(a => a.Id);
        await _inv.CambiarCostoAsync(id, "110", "cajero1", Rol.Cajero);

        Assert.True((await _inv.MarcarAvisosVistosAsync(enPantalla, "admin1", Rol.Administrador)).Ok);
        var avisos = await _inv.AvisosCostoAsync(Rol.Administrador);
        Assert.Equal([110m, 100m], avisos.Select(a => a.CostoNuevo)); // primero los que faltan por ver
        Assert.Null(avisos[0].VistoUtc);
        Assert.Equal("admin1", avisos[1].VistoPor);
    }

    [Fact]
    public async Task Un_aviso_no_se_borra_ni_se_altera()
    {
        var id = await ConCosto("90");
        await _inv.CambiarCostoAsync(id, "100", "cajero1", Rol.Cajero);
        var a = await _bd.Db.AvisosCosto.SingleAsync();
        a.CostoNuevo = 1;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _bd.Db.SaveChangesAsync());
        _bd.Db.ChangeTracker.Clear();
        _bd.Db.AvisosCosto.Remove(await _bd.Db.AvisosCosto.SingleAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => _bd.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task Vender_por_debajo_del_costo_avisa_pero_se_guarda()
    {
        var r = await _inv.CrearAsync("Perdida", "100", "1", false, "u", Rol.Cajero, "120");
        Assert.True(r.Ok);
        Assert.Contains("se vende con pérdida", Assert.Single(r.Avisos));
        var id = (await _bd.Db.Productos.SingleAsync()).Id;
        Assert.Empty((await _inv.CambiarCostoAsync(id, "100", "u", Rol.Cajero)).Avisos); // igual al precio: no hay pérdida
        Assert.Single((await _inv.ModificarAsync(id, "80", false, "a", Rol.Administrador)).Avisos);
    }

    [Fact]
    public async Task El_costo_registrado_no_se_puede_dejar_vacio()
    {
        var id = await ConCosto("90");
        Assert.True((await _inv.ModificarAsync(id, "150", false, "a", Rol.Administrador, "")).Errores.ContainsKey("Costo"));
        Assert.True((await _inv.ModificarAsync(id, "160", false, "a", Rol.Administrador)).Ok); // sin indicarlo, se conserva
        Assert.Equal(90m, (await _inv.ObtenerAsync(id))!.Costo);
    }

    [Theory]
    [InlineData(150, 100, "RD$50.00 (33.3%)")]
    [InlineData(100, 120, "-RD$20.00 (-20.0%)")]
    [InlineData(100, 100, "RD$0.00 (0.0%)")]
    public void Ganancia_por_unidad(int precio, int costo, string texto) =>
        Assert.Equal(texto, GananciaUnidad.De(new Producto { Precio = precio, Costo = costo })!.Texto);

    [Fact]
    public void Sin_costo_no_hay_ganancia_que_mostrar() => Assert.Null(GananciaUnidad.De(new Producto { Precio = 100 }));
}
