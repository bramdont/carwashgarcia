using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>EP-05: reglas de la facturación sobre la base real (SQLite en memoria).</summary>
public class FacturaServiceTests : IDisposable
{
    // Ids sembrados por DbSeeder, en orden de creación.
    private const int Sencillo = 1, Profundo = 2, Especial = 3;
    private const int Motor = 1, Carro = 2;

    private readonly BaseDatos _bd = new();
    private readonly FacturaService _fac;
    private readonly CajaService _caja;
    private readonly InventarioService _inv;
    private readonly Usuario _lavador;

    public FacturaServiceTests()
    {
        _fac = new FacturaService(_bd.Db, _bd.Reloj);
        _caja = new CajaService(_bd.Db, _bd.Reloj);
        _inv = new InventarioService(_bd.Db, _bd.Reloj);
        Assert.True(_caja.AbrirAsync("1000", "cajero1", Rol.Cajero).GetAwaiter().GetResult().Ok);
        _lavador = _bd.AgregarUsuario("lavador1", "Secreta123", Rol.Lavador, nombre: "Luis Lavador");

        Registrar(Sencillo, Carro, "250", "100");
        Registrar(Profundo, Carro, "500", "200");
        Registrar(Sencillo, Motor, "100", null); // incompleta: sin valor de pago
        _bd.Catalogo.EditarTipoLavadoAsync(Especial, "Especial", exento: true, "admin1", Rol.Administrador).GetAwaiter().GetResult();
        Registrar(Especial, Carro, "400", "150"); // exento de ITBIS
    }

    public void Dispose() => _bd.Dispose();

    private void Registrar(int lavado, int vehiculo, string tarifa, string? valorPago)
    {
        Assert.True(_bd.Catalogo.RegistrarAsync(CampoDinero.Tarifa, lavado, vehiculo, tarifa, "admin1", Rol.Administrador).GetAwaiter().GetResult().Ok);
        if (valorPago is not null)
            Assert.True(_bd.Catalogo.RegistrarAsync(CampoDinero.ValorPago, lavado, vehiculo, valorPago, "admin1", Rol.Administrador).GetAwaiter().GetResult().Ok);
    }

    private async Task<int> NuevoProducto(string nombre, string precio = "100", string existencias = "50", bool exento = false)
    {
        Assert.True((await _inv.CrearAsync(nombre, precio, existencias, exento, "cajero1", Rol.Cajero)).Ok);
        return await _bd.Db.Productos.Where(p => p.Nombre == nombre).Select(p => p.Id).SingleAsync();
    }

    private LavadaFila L(int lavado = Sencillo, int vehiculo = Carro, string? placa = null, bool conLavador = true) =>
        new() { LavadoId = lavado, VehiculoId = vehiculo, Placa = placa, LavadorId = conLavador ? _lavador.Id : null };

    private static ProductoFila P(int id, int cantidad = 1) => new() { ProductoId = id, Cantidad = cantidad };

    private static BorradorFactura B(int? cliente = null, bool itbis = false, MetodoPago metodo = MetodoPago.Efectivo, string? referencia = null,
        LavadaFila[]? lavadas = null, ProductoFila[]? productos = null) => new(cliente, itbis, metodo, referencia, lavadas ?? [], productos ?? []);

    private async Task<Factura> Facturar(BorradorFactura b, Rol rol = Rol.Cajero, string actor = "cajero1")
    {
        var (r, id) = await _fac.GenerarAsync(b, actor, "Nombre " + actor, rol);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return (await _fac.ObtenerAsync(id!.Value))!;
    }

    private async Task<Resultado> Rechazada(BorradorFactura b, Rol rol = Rol.Cajero)
    {
        var (r, id) = await _fac.GenerarAsync(b, "cajero1", "Cajero Uno", rol);
        Assert.False(r.Ok);
        Assert.Null(id);
        return r;
    }

    private Task<int> CuentaFacturas() => _bd.Db.Facturas.CountAsync();

    // ---------- HU-99 y HU-100 ----------
    private const int Personalizado = 4;

    private LavadaFila Libre(string? monto, string? pago = "150") { var l = L(Personalizado); l.Monto = monto; l.Pago = pago; return l; }

    [Fact] // RF-203, RF-204, RN-57
    public async Task El_lavado_personalizado_usa_el_monto_y_el_pago_escritos_y_no_los_guarda_en_el_catalogo()
    {
        var f = await Facturar(B(itbis: true, lavadas: [Libre("1,234.50", "400"), Libre("700", "700")]));

        Assert.Equal([1234.50m, 700m], f.Lavadas.OrderBy(l => l.Id).Select(l => l.PrecioBase));
        Assert.Equal([400m, 700m], f.Lavadas.OrderBy(l => l.Id).Select(l => l.ValorPago)); // lo que gana el lavador
        Assert.All(f.Lavadas, l => Assert.Equal("Personalizado", l.Lavado));
        Assert.Equal(1934.50m, f.Subtotal);
        Assert.Equal(348.21m, f.Itbis); // 222.21 + 126.00
        Assert.False(await _bd.Db.Combinaciones.AnyAsync(c => c.TipoLavadoId == Personalizado));
    }

    [Theory] // CL-68
    [InlineData(null)] [InlineData("")] [InlineData("0")] [InlineData("-50")] [InlineData("abc")] [InlineData("10.555")] [InlineData("10000000")]
    public async Task Sin_un_monto_valido_el_lavado_personalizado_no_se_factura(string? monto)
    {
        Assert.Contains("escriba el monto", (await Rechazada(B(lavadas: [Libre(monto)]))).Errores["Lavada_1"]);
        Assert.Equal(FacturaService.MontoInvalido, await _fac.ProblemaDeCombinacionAsync(Personalizado, Carro, monto, "150"));
        Assert.Equal(0, await CuentaFacturas());
    }

    [Theory] // CL-68
    [InlineData(null, "escriba el pago al lavador")] [InlineData("0", "escriba el pago al lavador")] [InlineData("abc", "escriba el pago al lavador")]
    [InlineData("500.01", FacturaService.PagoMayorQueMonto)]
    public async Task Sin_un_pago_al_lavador_valido_el_lavado_personalizado_no_se_factura(string? pago, string error)
    {
        Assert.Contains(error, (await Rechazada(B(lavadas: [Libre("500", pago)]))).Errores["Lavada_1"]);
        Assert.Contains(error, await _fac.ProblemaDeCombinacionAsync(Personalizado, Carro, "500", pago));
    }

    [Fact] // lo enviado no puede cambiar el precio ni el pago de un lavado con tarifa
    public async Task En_un_lavado_con_tarifa_se_ignora_el_monto_enviado()
    {
        var l = L(); l.Monto = "1"; l.Pago = "240";
        var f = await Facturar(B(lavadas: [l]));
        Assert.Equal((250m, 100m), (f.Total, f.Lavadas.Single().ValorPago));
    }

    [Fact] // CL-67, RN-58
    public async Task Un_tipo_eliminado_no_se_factura_y_las_facturas_anteriores_lo_conservan()
    {
        var antes = await Facturar(B(lavadas: [L(Profundo)]));
        Assert.True((await _bd.Catalogo.EliminarTipoLavadoAsync(Profundo, true, "admin1", Rol.Administrador)).Ok);

        Assert.Contains("fue eliminado", (await Rechazada(B(lavadas: [L(Profundo)]))).Errores["Lavada_1"]);
        Assert.Contains("fue eliminado", await _fac.ProblemaDeCombinacionAsync(Profundo, Carro));
        Assert.Equal(("Profundo", 500m), (await _fac.ObtenerAsync(antes.Id))!.Lavadas.Select(l => (l.Lavado, l.PrecioBase)).Single());
    }

    // ---------- HU-26 iniciar una factura ----------
    [Fact] // criterio 3 (CL-07)
    public async Task Sin_cliente_la_factura_dice_Cliente_general()
    {
        var general = await Facturar(B(lavadas: [L()]));
        Assert.Equal(("Cliente general", null), (general.Cliente, general.ClienteId));
        var id = _bd.ClienteRegistrado("Ana Pérez");
        var suya = await Facturar(B(id, lavadas: [L()]));
        Assert.Equal(("Ana Pérez", (int?)id), (suya.Cliente, suya.ClienteId));
    }

    [Fact] // criterio 2: la fecha y hora son las del momento de generar
    public async Task La_factura_guarda_fecha_hora_cajero_y_apertura()
    {
        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(37));
        var f = await Facturar(B(lavadas: [L()]));
        var apertura = await _caja.VigenteAsync();
        Assert.Equal(_bd.Reloj.Ahora.UtcDateTime, f.FechaUtc);
        Assert.Equal(("cajero1", "Nombre cajero1", apertura!.Id, EstadoFactura.Generada), (f.CajeroUsuario, f.CajeroNombre, f.AperturaId, f.Estado));
    }

    [Fact] // CL-76: entre que se abrió Facturar y se generó, el administrador dio de baja al cliente
    public async Task Un_cliente_dado_de_baja_o_inexistente_no_se_factura_ni_gasta_un_numero()
    {
        var id = _bd.ClienteRegistrado("De Baja");
        Assert.True((await new ClienteService(_bd.Db, _bd.Reloj).CambiarEstadoAsync(id, false, "admin1", Rol.Administrador)).Ok);
        foreach (var malo in new[] { id, 9999, 0 })
            Assert.Equal(FacturaService.ClienteNoDisponible, (await Rechazada(B(malo, lavadas: [L()]))).Errores["ClienteId"]);
        Assert.Equal(0, await CuentaFacturas());
        Assert.Equal(1, (await Facturar(B(lavadas: [L()]))).Numero);
    }

    [Fact] // HU-104: la factura guarda el nombre de ese momento
    public async Task Renombrar_al_cliente_no_cambia_sus_facturas()
    {
        var id = _bd.ClienteRegistrado("Ana Peres");
        var f = await Facturar(B(id, lavadas: [L()]));
        Assert.True((await new ClienteService(_bd.Db, _bd.Reloj).EditarAsync(id, "Ana Pérez", "809-555-0100", null, "cajero1", Rol.Cajero)).Resultado.Ok);
        Assert.Equal("Ana Peres", (await _fac.ObtenerAsync(f.Id))!.Cliente);
        Assert.Equal("Ana Pérez", (await Facturar(B(id, lavadas: [L()]))).Cliente);
    }

    // ---------- HU-27 lavadas ----------
    [Fact] // criterios 1, 3 y 5
    public async Task Se_pueden_agregar_cero_una_o_varias_lavadas_con_placa_opcional_y_precio_de_la_tarifa()
    {
        var una = await Facturar(B(lavadas: [L(placa: "A123456")]));
        var l = Assert.Single(una.Lavadas);
        Assert.Equal(("Sencillo", "Carro", "A123456", 250m, 100m), (l.Lavado, l.Vehiculo, l.Placa, l.PrecioBase, l.ValorPago));
        Assert.Equal(_lavador.Id, l.LavadorId);
        Assert.Equal("Luis Lavador", l.LavadorNombre);

        var varias = await Facturar(B(lavadas: [L(), L(Profundo, Carro), L(placa: null)]));
        Assert.Equal(3, varias.Lavadas.Count);
        Assert.Null(varias.Lavadas[0].Placa);
        Assert.Equal(250m + 500m + 250m, varias.Subtotal);
    }

    [Fact] // criterio 4 (CL-04)
    public async Task Una_lavada_sin_lavador_impide_generar_e_indica_cual_esta_incompleta()
    {
        var r = await Rechazada(B(lavadas: [L(), L(Profundo, Carro, conLavador: false)]));
        Assert.Equal("Lavada 2 (Profundo × Carro): no tiene lavador asignado.", r.Errores["Lavada_2"]);
        Assert.False(r.Errores.ContainsKey("Lavada_1"));
        Assert.Equal(0, await CuentaFacturas());
    }

    [Fact] // criterio 4: solo lavadores activos
    public async Task Solo_se_aceptan_lavadores_activos_con_rol_de_lavador()
    {
        var inactivo = _bd.AgregarUsuario("lavador2", "Secreta123", Rol.Lavador, activo: false);
        var cajero = _bd.AgregarUsuario("cajero2", "Secreta123", Rol.Cajero);
        foreach (var id in new[] { inactivo.Id, cajero.Id, 99999 })
        {
            var r = await Rechazada(B(lavadas: [new LavadaFila { LavadoId = Sencillo, VehiculoId = Carro, LavadorId = id }]));
            Assert.Contains("el lavador seleccionado no está activo", r.Errores["Lavada_1"]);
        }
        Assert.Equal(0, await CuentaFacturas());
    }

    [Fact] // HU-05 criterio 3: un lavador dado de baja deja de poder asignarse, pero sus lavadas pendientes se conservan
    public async Task Un_lavador_dado_de_baja_no_se_asigna_y_conserva_sus_lavadas_anteriores()
    {
        var antes = await Facturar(B(lavadas: [L()]));
        var admin = _bd.AgregarUsuario("admin9", "Secreta123", Rol.Administrador);
        Assert.True((await _bd.Usuarios.DesactivarAsync(_lavador.Id, admin.Id, "admin9")).Ok);

        var r = await Rechazada(B(lavadas: [L()]));
        Assert.Contains("no está activo", r.Errores["Lavada_1"]);
        var conservada = Assert.Single((await _fac.ObtenerAsync(antes.Id))!.Lavadas);
        Assert.Equal(_lavador.Id, conservada.LavadorId);
    }

    [Fact] // criterio 6 (CL-05) y HU-15 criterio 3
    public async Task Una_combinacion_incompleta_no_se_puede_facturar_e_indica_que_falta()
    {
        var r = await Rechazada(B(lavadas: [L(Sencillo, Motor)]));
        Assert.Equal("Lavada 1 (Sencillo × Motor): la combinación Sencillo × Motor no tiene valor de pago.", r.Errores["Lavada_1"]);

        var sinNada = await Rechazada(B(lavadas: [L(Especial, Motor)]));
        Assert.Contains("no tiene tarifa ni valor de pago", sinNada.Errores["Lavada_1"]);

        Assert.Equal("la combinación Sencillo × Motor no tiene valor de pago", await _fac.ProblemaDeCombinacionAsync(Sencillo, Motor));
        Assert.Null(await _fac.ProblemaDeCombinacionAsync(Sencillo, Carro));
        Assert.Equal("La combinación no existe.", await _fac.ProblemaDeCombinacionAsync(999, Carro));
        Assert.Equal(0, await CuentaFacturas());
    }

    // ---------- HU-28 productos ----------
    [Fact] // criterio 1 (CL-03)
    public async Task Un_producto_dado_de_baja_no_se_puede_facturar()
    {
        var id = await NuevoProducto("Cera");
        Assert.True((await _inv.DarDeBajaAsync(id, "admin1", Rol.Administrador)).Ok);
        Assert.False(await _inv.DisponibleParaFacturarAsync(id));
        Assert.DoesNotContain(await _inv.ListarActivosAsync(), p => p.Id == id);

        var r = await Rechazada(B(productos: [P(id)]));
        Assert.Contains("«Cera» está dado de baja y no se puede facturar", r.Errores["Producto_1"]);
    }

    [Fact] // criterio 2 (CL-01, CL-02): se advierte pero se permite continuar
    public async Task Vender_mas_de_las_existencias_avisa_pero_deja_continuar_y_el_producto_queda_negativo()
    {
        var id = await NuevoProducto("Shampoo", existencias: "2");
        var vista = await _fac.PrepararAsync(B(productos: [P(id, 5)]));
        Assert.Contains("hay 2 en existencias", Assert.Single(vista.Advertencias));
        Assert.Contains("Actualice la existencia en el almacén", vista.Advertencias[0]);

        var (r, facturaId) = await _fac.GenerarAsync(B(productos: [P(id, 5)]), "cajero1", "Cajero", Rol.Cajero);
        Assert.True(r.Ok);
        Assert.NotNull(facturaId);
        Assert.Contains("hay 2 en existencias", Assert.Single(r.Avisos));
        Assert.Equal(-3, (await _inv.ObtenerAsync(id))!.Existencias);
    }

    [Fact] // la advertencia suma las cantidades del mismo producto en toda la factura
    public async Task La_advertencia_considera_el_total_del_mismo_producto_en_varias_lineas()
    {
        var id = await NuevoProducto("Toalla", existencias: "5");
        var vista = await _fac.PrepararAsync(B(productos: [P(id, 3), P(id, 3)]));
        Assert.Contains("se facturan 6 y hay 5", Assert.Single(vista.Advertencias));
        Assert.All(vista.Productos, p => Assert.NotNull(p.Advertencia));
    }

    [Fact] // criterio 3
    public async Task Se_permiten_facturas_solo_de_productos_sin_lavador()
    {
        var id = await NuevoProducto("Aroma", precio: "80");
        var f = await Facturar(B(productos: [P(id, 2)]));
        Assert.Empty(f.Lavadas);
        Assert.Equal(160m, f.Total);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10_001)]
    public async Task La_cantidad_de_un_producto_debe_estar_entre_1_y_10000(int cantidad)
    {
        var id = await NuevoProducto("Esponja");
        var r = await Rechazada(B(productos: [P(id, cantidad)]));
        Assert.Contains("la cantidad debe ser un entero entre 1 y 10,000", r.Errores["Producto_1"]);
        Assert.Equal(50, (await _inv.ObtenerAsync(id))!.Existencias);
    }

    // ---------- HU-29 ITBIS ----------
    [Fact] // criterios 1, 2 y 4
    public async Task El_ITBIS_es_el_18_por_ciento_de_precio_por_cantidad_redondeado_por_linea()
    {
        var id = await NuevoProducto("Perfume", precio: "33.33");
        var f = await Facturar(B(itbis: true, lavadas: [L()], productos: [P(id, 3)]));
        // lavada: 250 × 18 % = 45.00 · producto: 33.33 × 3 = 99.99 × 18 % = 17.9982 → 18.00
        Assert.Equal(45.00m, f.Lavadas[0].Itbis);
        Assert.Equal(18.00m, f.Productos[0].Itbis);
        Assert.Equal((349.99m, 63.00m, 412.99m), (f.Subtotal, f.Itbis, f.Total));
        Assert.True(f.AplicaItbis);

        var sin = await Facturar(B(itbis: false, lavadas: [L()], productos: [P(id, 3)]));
        Assert.Equal((349.99m, 0m, 349.99m), (sin.Subtotal, sin.Itbis, sin.Total)); // total = suma de precios base
        Assert.All(sin.Lavadas, l => Assert.Equal(0m, l.Itbis));
        Assert.False(sin.AplicaItbis);
    }

    [Fact] // el redondeo es por línea, no sobre el total
    public async Task El_ITBIS_se_redondea_en_cada_linea_y_luego_se_suma()
    {
        var a = await NuevoProducto("Ficha A", precio: "0.25");
        var b = await NuevoProducto("Ficha B", precio: "0.25");
        var f = await Facturar(B(itbis: true, productos: [P(a), P(b)]));
        Assert.Equal([0.05m, 0.05m], f.Productos.Select(p => p.Itbis)); // 0.045 → 0.05 en cada una
        Assert.Equal(0.10m, f.Itbis); // y no 0.09, que saldría de redondear el total
    }

    [Fact] // criterio 3
    public async Task Los_productos_y_tipos_de_lavado_exentos_no_generan_ITBIS()
    {
        var exento = await NuevoProducto("Agua", precio: "100", exento: true);
        var f = await Facturar(B(itbis: true, lavadas: [L(), L(Especial, Carro)], productos: [P(exento, 2)]));
        Assert.Equal(45m, f.Lavadas.Single(l => l.Lavado == "Sencillo").Itbis);
        var especial = f.Lavadas.Single(l => l.Lavado == "Especial");
        Assert.Equal((0m, true), (especial.Itbis, especial.ExentoItbis));
        Assert.Equal((0m, true), (f.Productos[0].Itbis, f.Productos[0].ExentoItbis));
        Assert.Equal((850m, 45m, 895m), (f.Subtotal, f.Itbis, f.Total));
    }

    // ---------- HU-30 método de pago ----------
    [Fact]
    public async Task El_metodo_de_pago_es_uno_solo_y_la_referencia_solo_se_guarda_con_tarjeta_o_transferencia()
    {
        var efectivo = await Facturar(B(referencia: "1234", lavadas: [L()]));
        Assert.Equal((MetodoPago.Efectivo, (string?)null), (efectivo.MetodoPago, efectivo.ReferenciaPago)); // Efectivo por defecto, sin referencia

        var tarjeta = await Facturar(B(metodo: MetodoPago.Tarjeta, referencia: " 4321 ", lavadas: [L()]));
        Assert.Equal((MetodoPago.Tarjeta, "4321"), (tarjeta.MetodoPago, tarjeta.ReferenciaPago));

        var transferencia = await Facturar(B(metodo: MetodoPago.Transferencia, lavadas: [L()]));
        Assert.Equal((MetodoPago.Transferencia, (string?)null), (transferencia.MetodoPago, transferencia.ReferenciaPago)); // la referencia es opcional
    }

    [Fact]
    public async Task Un_metodo_de_pago_invalido_o_una_referencia_demasiado_larga_se_rechazan()
    {
        Assert.True((await Rechazada(B(metodo: (MetodoPago)99, lavadas: [L()]))).Errores.ContainsKey("Metodo"));
        Assert.True((await Rechazada(B(metodo: MetodoPago.Tarjeta, referencia: new string('9', 51), lavadas: [L()]))).Errores.ContainsKey("Referencia"));
    }

    // ---------- HU-31 generar la factura ----------
    [Fact] // criterio 1 (CL-06)
    public async Task No_se_genera_una_factura_sin_lavadas_ni_productos()
    {
        var r = await Rechazada(B());
        Assert.Equal("Agregue al menos una lavada o un producto para generar la factura.", r.Errores["General"]);
        Assert.Equal(0, await CuentaFacturas());
    }

    [Fact] // criterio 2
    public async Task Los_numeros_son_consecutivos_de_8_digitos_y_un_intento_fallido_no_consume_numero()
    {
        var uno = await Facturar(B(lavadas: [L()]));
        Assert.Equal(("00000001", 1), (uno.NumeroFormato, uno.Numero));

        await Rechazada(B(lavadas: [L(conLavador: false)])); // falla: no debe gastar el número 2
        await Rechazada(B());

        var dos = await Facturar(B(lavadas: [L()]));
        Assert.Equal("00000002", dos.NumeroFormato);
        Assert.Equal(2, await _bd.Db.Secuencias.Where(s => s.Nombre == Secuencia.NombreFactura).Select(s => s.Ultimo).SingleAsync());
    }

    [Fact] // criterio 3
    public async Task Cada_producto_genera_una_salida_vinculada_a_la_factura_y_descuenta_existencias()
    {
        var a = await NuevoProducto("Prod A", existencias: "10");
        var b = await NuevoProducto("Prod B", existencias: "4");
        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(5));
        var f = await Facturar(B(productos: [P(a, 3), P(b, 4)]), actor: "ana");

        Assert.Equal(7, (await _inv.ObtenerAsync(a))!.Existencias);
        Assert.Equal(0, (await _inv.ObtenerAsync(b))!.Existencias);
        var ventas = await _bd.Db.Movimientos.AsNoTracking().Where(m => m.Origen == OrigenMovimiento.Venta).OrderBy(m => m.ProductoId).ToListAsync();
        Assert.Equal(2, ventas.Count);
        Assert.All(ventas, m => Assert.Equal((TipoMovimiento.Salida, f.Id, "ana", _bd.Reloj.Ahora.UtcDateTime), (m.Tipo, m.FacturaId, m.Usuario, m.FechaUtc)));
        Assert.Equal([3, 4], ventas.Select(m => m.Cantidad));
        Assert.Contains(f.NumeroFormato, ventas[0].Motivo);
    }

    [Fact] // criterio 4
    public async Task Cada_lavada_queda_asociada_a_su_lavador_como_pendiente_de_pago()
    {
        var otro = _bd.AgregarUsuario("lavador3", "Secreta123", Rol.Lavador, nombre: "Otro Lavador");
        var f = await Facturar(B(lavadas: [L(), new LavadaFila { LavadoId = Profundo, VehiculoId = Carro, LavadorId = otro.Id }]));
        Assert.Equal([_lavador.Id, otro.Id], f.Lavadas.Select(l => l.LavadorId));
        // Lavadas de cada lavador que todavía no tienen pago (EP-09 agregará el pago que las cierra).
        Assert.Equal(1, await _bd.Db.FacturaLavadas.CountAsync(l => l.LavadorId == otro.Id));
        Assert.Equal(100m, f.Lavadas[0].ValorPago);
        Assert.Equal(200m, f.Lavadas[1].ValorPago);
    }

    [Fact] // criterio 5 (CL-26) y HU-12, HU-14, HU-20: los cambios del catálogo solo afectan facturas nuevas
    public async Task Los_precios_y_valores_de_pago_quedan_congelados_en_la_factura()
    {
        var id = await NuevoProducto("Cera", precio: "100", exento: false);
        var vieja = await Facturar(B(itbis: true, lavadas: [L()], productos: [P(id, 2)]));

        Assert.True((await _bd.Catalogo.ModificarAsync(CampoDinero.Tarifa, Sencillo, Carro, "300", "admin1", Rol.Administrador)).Ok);    // HU-12
        Assert.True((await _bd.Catalogo.ModificarAsync(CampoDinero.ValorPago, Sencillo, Carro, "120", "admin1", Rol.Administrador)).Ok); // HU-14
        Assert.True((await _inv.ModificarAsync(id, "150", true, "admin1", Rol.Administrador)).Ok);                                      // HU-20

        var guardada = (await _fac.ObtenerAsync(vieja.Id))!;
        Assert.Equal((250m, 100m, 45m), (guardada.Lavadas[0].PrecioBase, guardada.Lavadas[0].ValorPago, guardada.Lavadas[0].Itbis));
        Assert.Equal((100m, false, 36m, 2), (guardada.Productos[0].PrecioBase, guardada.Productos[0].ExentoItbis, guardada.Productos[0].Itbis, guardada.Productos[0].Cantidad));
        Assert.Equal((450m, 81m, 531m), (guardada.Subtotal, guardada.Itbis, guardada.Total));

        var nueva = await Facturar(B(itbis: true, lavadas: [L()], productos: [P(id, 2)]));
        Assert.Equal((300m, 120m), (nueva.Lavadas[0].PrecioBase, nueva.Lavadas[0].ValorPago));
        Assert.Equal((150m, true, 0m), (nueva.Productos[0].PrecioBase, nueva.Productos[0].ExentoItbis, nueva.Productos[0].Itbis));
    }

    [Fact] // RN-54: el costo de compra se congela en cada venta, para que el margen de un periodo pasado no cambie
    public async Task El_costo_de_compra_queda_congelado_en_la_factura_y_vacio_si_no_se_conocia()
    {
        var id = await NuevoProducto("Cera", precio: "100");
        var sinCosto = await Facturar(B(productos: [P(id)]));
        Assert.True((await _inv.CambiarCostoAsync(id, "60", "cajero1", Rol.Cajero)).Ok);
        var conCosto = await Facturar(B(productos: [P(id, 3)]));
        Assert.True((await _inv.CambiarCostoAsync(id, "75", "cajero1", Rol.Cajero)).Ok);

        Assert.Null((await _fac.ObtenerAsync(sinCosto.Id))!.Productos[0].Costo);
        var linea = (await _fac.ObtenerAsync(conCosto.Id))!.Productos[0];
        Assert.Equal((60m, 100m), (linea.Costo, linea.PrecioBase));
        Assert.Equal(300m, conCosto.Total); // el costo no altera lo que paga el cliente
    }

    [Fact] // la factura conserva los nombres aunque se renombre un tipo
    public async Task La_factura_conserva_los_nombres_de_tipos_y_productos_de_cuando_se_genero()
    {
        var id = await NuevoProducto("Cera Vieja");
        var f = await Facturar(B(lavadas: [L()], productos: [P(id)]));
        Assert.True((await _bd.Catalogo.EditarTipoLavadoAsync(Sencillo, "Básico", false, "admin1", Rol.Administrador)).Ok);
        var guardada = (await _fac.ObtenerAsync(f.Id))!;
        Assert.Equal(("Sencillo", "Cera Vieja"), (guardada.Lavadas[0].Lavado, guardada.Productos[0].Producto));
    }

    [Fact] // criterio 6: todo o nada
    public async Task Si_algo_falla_no_queda_nada_registrado_ni_se_gasta_el_numero()
    {
        var bueno = await NuevoProducto("Bueno", existencias: "10");
        var malo = await NuevoProducto("Malo", existencias: "10");
        await _inv.DarDeBajaAsync(malo, "admin1", Rol.Administrador);
        var movimientosAntes = await _bd.Db.Movimientos.CountAsync();
        var auditoriaAntes = await _bd.Db.AuditLogs.CountAsync();

        await Rechazada(B(lavadas: [L()], productos: [P(bueno, 3), P(malo)]));

        Assert.Equal(0, await CuentaFacturas());
        Assert.Equal(0, await _bd.Db.FacturaLavadas.CountAsync() + await _bd.Db.FacturaProductos.CountAsync());
        Assert.Equal(10, (await _inv.ObtenerAsync(bueno))!.Existencias);
        Assert.Equal(movimientosAntes, await _bd.Db.Movimientos.CountAsync());
        Assert.Equal(auditoriaAntes, await _bd.Db.AuditLogs.CountAsync());
        Assert.Equal(1, (await Facturar(B(lavadas: [L()]))).Numero); // el contador volvió atrás
    }

    [Fact]
    public async Task Generar_una_factura_queda_en_la_bitacora()
    {
        var f = await Facturar(B(itbis: true, lavadas: [L()]), actor: "ana");
        var a = await _bd.Db.AuditLogs.AsNoTracking().SingleAsync(x => x.Accion == "Factura.Generar");
        Assert.Equal(("Factura", f.Id.ToString(), "ana"), (a.Entidad, a.EntidadId, a.Usuario));
        Assert.Contains(f.NumeroFormato, a.ValorNuevo);
        Assert.Contains("295", a.ValorNuevo); // 250 + 45 de ITBIS
    }

    // ---------- HU-25 caja abierta ----------
    [Fact] // criterio 1 (CL-19)
    public async Task Sin_caja_abierta_no_se_puede_facturar()
    {
        (await _bd.Db.Aperturas.SingleAsync()).Estado = EstadoApertura.CierreEnviado;
        await _bd.Db.SaveChangesAsync();
        var r = await Rechazada(B(lavadas: [L()]));
        Assert.Equal(CajaService.CajaCerrada, r.Errores["General"]);
        Assert.Equal(0, await CuentaFacturas());
        Assert.Empty(await _bd.Db.Movimientos.Where(m => m.Origen == OrigenMovimiento.Venta).ToListAsync());
    }

    [Fact] // criterios 2 y 3
    public async Task Las_facturas_del_cajero_y_del_administrador_quedan_en_la_misma_apertura_vigente()
    {
        var apertura = (await _caja.VigenteAsync())!;
        var delCajero = await Facturar(B(lavadas: [L()]), Rol.Cajero, "cajero1");
        var delAdmin = await Facturar(B(lavadas: [L()]), Rol.Administrador, "admin1");
        Assert.Equal([apertura.Id, apertura.Id], [delCajero.AperturaId, delAdmin.AperturaId]);

        // Con una apertura nueva, las facturas siguientes van a ella y las anteriores no cambian.
        (await _bd.Db.Aperturas.SingleAsync()).Estado = EstadoApertura.CierreEnviado;
        await _bd.Db.SaveChangesAsync();
        Assert.True((await _caja.AbrirAsync("0", "luis", Rol.Cajero)).Ok);
        var nueva = await Facturar(B(lavadas: [L()]));
        Assert.NotEqual(apertura.Id, nueva.AperturaId);
        Assert.Equal(nueva.AperturaId, (await _caja.VigenteAsync())!.Id);
        Assert.Equal(apertura.Id, (await _fac.ObtenerAsync(delCajero.Id))!.AperturaId);
    }

    // ---------- HU-89 el lavador factura lavadas ----------
    [Fact] // RF-173, RN-52
    public async Task El_lavador_factura_lavadas_en_la_caja_que_abrio_el_cajero_y_la_factura_queda_a_su_nombre()
    {
        var otro = _bd.AgregarUsuario("lavador2", "Secreta123", Rol.Lavador, nombre: "Otro Lavador");
        var ajena = L(Profundo);
        ajena.LavadorId = otro.Id; // puede facturar la lavada de un compañero
        var f = await Facturar(B(lavadas: [L(), ajena]), Rol.Lavador, "lavador1");
        Assert.Equal((await _caja.VigenteAsync())!.Id, f.AperturaId);
        Assert.Equal(("lavador1", "Nombre lavador1", 750m), (f.CajeroUsuario, f.CajeroNombre, f.Total));
        Assert.Equal([_lavador.Id, otro.Id], f.Lavadas.Select(l => l.LavadorId));
    }

    [Fact] // RF-174: ni solos ni junto a una lavada, y sin tocar las existencias
    public async Task El_lavador_no_factura_productos()
    {
        var id = await NuevoProducto("Cera", existencias: "10");
        foreach (var b in new[] { B(productos: [P(id)]), B(lavadas: [L()], productos: [P(id)]) })
            Assert.Equal(FacturaService.SoloLavadas, (await Rechazada(b, Rol.Lavador)).Errores["General"]);
        Assert.Equal(0, await CuentaFacturas());
        Assert.Equal(10, (await _inv.ObtenerAsync(id))!.Existencias);
    }

    [Theory] // RF-175: solo al lavador se le exige la referencia
    [InlineData(MetodoPago.Tarjeta)]
    [InlineData(MetodoPago.Transferencia)]
    public async Task Al_lavador_se_le_exige_la_referencia_si_no_cobra_en_efectivo(MetodoPago metodo)
    {
        foreach (var vacia in new string?[] { null, "", "   " })
            Assert.Equal(FacturaService.ReferenciaObligatoria, (await Rechazada(B(metodo: metodo, referencia: vacia, lavadas: [L()]), Rol.Lavador)).Errores["Referencia"]);
        Assert.Equal(0, await CuentaFacturas());

        Assert.Equal("4321", (await Facturar(B(metodo: metodo, referencia: "4321", lavadas: [L()]), Rol.Lavador, "lavador1")).ReferenciaPago);
        Assert.Null((await Facturar(B(metodo: metodo, lavadas: [L()]))).ReferenciaPago); // el cajero, como siempre
        Assert.Null((await Facturar(B(lavadas: [L()]), Rol.Lavador, "lavador1")).ReferenciaPago); // en efectivo no hace falta
    }

    [Fact]
    public async Task Con_la_caja_cerrada_al_lavador_se_le_dice_que_pida_abrirla()
    {
        (await _bd.Db.Aperturas.SingleAsync()).Estado = EstadoApertura.CierreEnviado;
        await _bd.Db.SaveChangesAsync();
        Assert.Equal(CajaService.CajaCerradaLavador, (await Rechazada(B(lavadas: [L()]), Rol.Lavador)).Errores["General"]);
        Assert.Equal(CajaService.CajaCerrada, (await Rechazada(B(lavadas: [L()]))).Errores["General"]);
    }

    [Fact] // RF-176, CL-54
    public async Task El_lavador_solo_consulta_las_facturas_que_hizo_el()
    {
        var delCajero = await Facturar(B(lavadas: [L()])); // la lavada es suya, pero la factura no
        var propia = await Facturar(B(lavadas: [L()]), Rol.Lavador, "lavador1");
        var deOtro = await Facturar(B(lavadas: [L()]), Rol.Lavador, "lavador2");

        Assert.Equal([propia.Numero], (await _fac.ListarVisiblesAsync("lavador1", Rol.Lavador)).Select(f => f.Numero));
        Assert.Empty(await _fac.ListarVisiblesAsync("lavador1", Rol.Lavador, numero: deOtro.Numero)); // tampoco buscándola por número
        Assert.NotNull(await _fac.ObtenerVisibleAsync(propia.Id, "lavador1", Rol.Lavador));
        Assert.Null(await _fac.ObtenerVisibleAsync(delCajero.Id, "lavador1", Rol.Lavador));
        Assert.Null(await _fac.ObtenerVisibleAsync(deOtro.Id, "lavador1", Rol.Lavador));

        foreach (var (actor, rol) in new[] { ("cajero1", Rol.Cajero), ("admin1", Rol.Administrador) })
        {
            Assert.Equal(3, (await _fac.ListarVisiblesAsync(actor, rol)).Count);
            Assert.NotNull(await _fac.ObtenerVisibleAsync(propia.Id, actor, rol));
        }
    }

    // ---------- HU-21: la baja de un producto no toca lo ya facturado ----------
    [Fact]
    public async Task Un_producto_dado_de_baja_sigue_visible_en_facturas_y_movimientos_anteriores_y_se_puede_reactivar()
    {
        var id = await NuevoProducto("Cera Premium", existencias: "10");
        var f = await Facturar(B(productos: [P(id, 2)]));
        await _inv.DarDeBajaAsync(id, "admin1", Rol.Administrador);

        Assert.Equal("Cera Premium", (await _fac.ObtenerAsync(f.Id))!.Productos[0].Producto); // criterio 2
        var historial = await _inv.HistorialAsync(id);
        Assert.Contains(historial, m => m.Origen == OrigenMovimiento.Venta && m.FacturaNumero == f.Numero);

        await Rechazada(B(productos: [P(id)])); // criterio 1: no se factura mientras esté de baja
        await _inv.ReactivarAsync(id, "admin1", Rol.Administrador);
        await Facturar(B(productos: [P(id)])); // criterio 3: reactivado, vuelve a venderse
    }

    // ---------- HU-33 consultar facturas ----------
    [Fact]
    public async Task Las_facturas_se_listan_de_la_mas_reciente_a_la_mas_antigua_con_sus_datos()
    {
        var f1 = await Facturar(B(_bd.ClienteRegistrado("Ana"), metodo: MetodoPago.Tarjeta, lavadas: [L()]));
        var f2 = await Facturar(B(lavadas: [L(Profundo, Carro)]));
        var lista = await _fac.ListarAsync();
        Assert.Equal([f2.Numero, f1.Numero], lista.Select(f => f.Numero));
        var primera = lista[1];
        Assert.Equal(("00000001", "Ana", 250m, MetodoPago.Tarjeta, EstadoFactura.Generada), (primera.NumeroFormato, primera.Cliente, primera.Total, primera.Metodo, primera.Estado));
    }

    [Fact]
    public async Task Se_puede_buscar_por_numero_y_por_rango_de_fechas()
    {
        var dias = new List<(Factura F, DateOnly Dia)>();
        for (var i = 0; i < 3; i++)
        {
            var f = await Facturar(B(lavadas: [L()]));
            dias.Add((f, DateOnly.FromDateTime(_bd.Reloj.Ahora.LocalDateTime)));
            _bd.Reloj.Avanzar(TimeSpan.FromDays(1));
        }

        Assert.Equal([dias[1].F.Numero], (await _fac.ListarAsync(numero: dias[1].F.Numero)).Select(f => f.Numero));
        Assert.Empty(await _fac.ListarAsync(numero: 999));
        Assert.Equal([dias[1].F.Numero], (await _fac.ListarAsync(desde: dias[1].Dia, hasta: dias[1].Dia)).Select(f => f.Numero));
        Assert.Equal([dias[2].F.Numero, dias[1].F.Numero], (await _fac.ListarAsync(desde: dias[1].Dia)).Select(f => f.Numero));
        Assert.Equal([dias[1].F.Numero, dias[0].F.Numero], (await _fac.ListarAsync(hasta: dias[1].Dia)).Select(f => f.Numero));
        Assert.Equal(3, (await _fac.ListarAsync(desde: dias[0].Dia, hasta: dias[2].Dia)).Count);
    }

    [Fact]
    public async Task El_detalle_trae_las_lineas_y_una_factura_inexistente_devuelve_null()
    {
        var id = await NuevoProducto("Detalle");
        var f = await Facturar(B(lavadas: [L()], productos: [P(id, 2)]));
        var d = (await _fac.ObtenerAsync(f.Id))!;
        Assert.Equal((1, 1), (d.Lavadas.Count, d.Productos.Count));
        Assert.Null(await _fac.ObtenerAsync(9999));
    }

    // ---------- HU-36 inmutabilidad ----------
    [Fact] // criterio 1 (CL-08)
    public async Task Una_factura_generada_no_se_puede_modificar_ni_en_sus_importes_ni_en_sus_lineas_ni_borrar()
    {
        var id = await NuevoProducto("Inmutable");
        var f = await Facturar(B(itbis: true, lavadas: [L()], productos: [P(id)]));

        _bd.Db.ChangeTracker.Clear();
        (await _bd.Db.Facturas.SingleAsync(x => x.Id == f.Id)).Total = 1m;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _bd.Db.SaveChangesAsync());

        _bd.Db.ChangeTracker.Clear();
        (await _bd.Db.Facturas.SingleAsync(x => x.Id == f.Id)).Cliente = "Otro";
        await Assert.ThrowsAsync<InvalidOperationException>(() => _bd.Db.SaveChangesAsync());

        _bd.Db.ChangeTracker.Clear();
        (await _bd.Db.FacturaLavadas.FirstAsync(x => x.FacturaId == f.Id)).PrecioBase = 1m;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _bd.Db.SaveChangesAsync());

        _bd.Db.ChangeTracker.Clear();
        (await _bd.Db.FacturaProductos.FirstAsync(x => x.FacturaId == f.Id)).Cantidad = 99;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _bd.Db.SaveChangesAsync());

        _bd.Db.ChangeTracker.Clear();
        _bd.Db.Facturas.Remove(await _bd.Db.Facturas.SingleAsync(x => x.Id == f.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _bd.Db.SaveChangesAsync());

        _bd.Db.ChangeTracker.Clear();
        var intacta = (await _fac.ObtenerAsync(f.Id))!;
        Assert.Equal((f.Total, f.Cliente, 250m, 1), (intacta.Total, intacta.Cliente, intacta.Lavadas[0].PrecioBase, intacta.Productos[0].Cantidad));
    }

    [Fact] // criterio 2: la única transición es hacia Cancelada, pasando por Cancelación solicitada
    public async Task El_estado_solo_puede_avanzar_hacia_la_cancelacion()
    {
        async Task Cambiar(int id, EstadoFactura a)
        {
            _bd.Db.ChangeTracker.Clear();
            (await _bd.Db.Facturas.SingleAsync(x => x.Id == id)).Estado = a;
            await _bd.Db.SaveChangesAsync();
        }

        var f = await Facturar(B(lavadas: [L()]));
        await Cambiar(f.Id, EstadoFactura.CancelacionSolicitada);
        await Cambiar(f.Id, EstadoFactura.Generada);            // el administrador rechaza la solicitud
        await Cambiar(f.Id, EstadoFactura.CancelacionSolicitada);
        await Cambiar(f.Id, EstadoFactura.Cancelada);
        Assert.Equal(EstadoFactura.Cancelada, (await _fac.ObtenerAsync(f.Id))!.Estado);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Cambiar(f.Id, EstadoFactura.Generada)); // una cancelada no vuelve atrás
        var directa = await Facturar(B(lavadas: [L()]));
        await Cambiar(directa.Id, EstadoFactura.Cancelada); // cancelación directa del administrador
    }
}
