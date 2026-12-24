using System.Text.Json;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>
/// EP-11 Auditoría (HU-68 y HU-69): cada cambio de configuración, de usuarios y cada operación sensible deja su registro en la
/// bitácora, con quién, cuándo, qué acción, sobre qué entidad e id, y el valor anterior y el nuevo, en la misma operación del
/// cambio. Los nombres de las pruebas siguen los casos de prueba de Jira (CP-HU68-01 …).
/// </summary>
public class BitacoraTests : IDisposable
{
    private const string Admin = "admin1";
    private const int Sencillo = 1, Carro = 2;

    private readonly BaseDatos _bd = new();
    private readonly InventarioService _inv;
    private readonly CajaService _caja;
    private readonly FacturaService _fac;
    private readonly CancelacionService _can;
    private readonly CierreService _cie;
    private readonly PagoService _pag;
    private readonly LavadorService _lav;

    public BitacoraTests()
    {
        _bd.Reloj.Ahora = new DateTimeOffset(2026, 3, 16, 15, 30, 0, TimeSpan.Zero);
        _inv = new InventarioService(_bd.Db, _bd.Reloj);
        _caja = new CajaService(_bd.Db, _bd.Reloj);
        _fac = new FacturaService(_bd.Db, _bd.Reloj);
        _can = new CancelacionService(_bd.Db, _bd.Reloj);
        _cie = new CierreService(_bd.Db, _bd.Reloj);
        _pag = new PagoService(_bd.Db, _bd.Reloj);
        _lav = new LavadorService(_bd.Db, _bd.Cfg, _bd.Reloj);
    }

    public void Dispose() => _bd.Dispose();

    // ---------- Soporte ----------
    private static void Ok(Resultado r) => Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));

    private Task<int> Registros() => _bd.Db.AuditLogs.CountAsync();

    /// <summary>El último registro de la acción, con la comprobación común del criterio 1: usuario, fecha y hora, entidad e id.</summary>
    private async Task<AuditLog> Ultimo(string accion, string entidad, string entidadId, string usuario = Admin)
    {
        var a = await _bd.Db.AuditLogs.AsNoTracking().Where(x => x.Accion == accion).OrderBy(x => x.Id).LastOrDefaultAsync();
        Assert.True(a is not null, $"No hay registro {accion} en la bitácora.");
        Assert.Equal(usuario, a!.Usuario);
        Assert.Equal(_bd.Reloj.Ahora.UtcDateTime, a.FechaUtc);
        Assert.Equal(entidad, a.Entidad);
        Assert.Equal(entidadId, a.EntidadId);
        return a;
    }

    private static JsonElement Json(string? valor)
    {
        Assert.False(string.IsNullOrEmpty(valor));
        return JsonDocument.Parse(valor!).RootElement;
    }

    private async Task<int> TipoVehiculo(string nombre)
    {
        Ok(await _bd.Catalogo.CrearTipoVehiculoAsync(nombre, Admin, Rol.Administrador));
        return await _bd.Db.TiposVehiculo.Where(t => t.Nombre == nombre).Select(t => t.Id).SingleAsync();
    }

    private async Task<int> Producto(string nombre, string precio = "50.00", string existencias = "1", bool exento = false)
    {
        Ok(await _inv.CrearAsync(nombre, precio, existencias, exento, Admin, Rol.Administrador));
        return await _bd.Db.Productos.Where(p => p.Nombre == nombre).Select(p => p.Id).SingleAsync();
    }

    private async Task AbrirCaja(string fondo = "1000.00") => Ok(await _caja.AbrirAsync(fondo, "cajero1", Rol.Cajero));

    private async Task<int> Facturar(Usuario lavador)
    {
        Ok(await _bd.Catalogo.RegistrarAsync(CampoDinero.Tarifa, Sencillo, Carro, "250", Admin, Rol.Administrador));
        Ok(await _bd.Catalogo.RegistrarAsync(CampoDinero.ValorPago, Sencillo, Carro, "100", Admin, Rol.Administrador));
        var b = new BorradorFactura(null, false, MetodoPago.Efectivo, null,
            [new LavadaFila { LavadoId = Sencillo, VehiculoId = Carro, LavadorId = lavador.Id, Placa = "A123456" }], []);
        var (r, id) = await _fac.GenerarAsync(b, "cajero1", "Cajero", Rol.Cajero);
        Ok(r);
        _bd.Db.ChangeTracker.Clear();
        return id!.Value;
    }

    // ---------- HU-68 Cambios de configuración y usuarios ----------

    [Fact] // CP-HU68-01, ejemplo 1
    public async Task CP_HU68_01_el_cambio_de_tarifa_guarda_quien_cuando_y_los_dos_valores()
    {
        var v = await TipoVehiculo("Aud HU68 a");
        Ok(await _bd.Catalogo.RegistrarAsync(CampoDinero.Tarifa, Sencillo, v, "300.00", Admin, Rol.Administrador));
        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(5));

        Ok(await _bd.Catalogo.ModificarAsync(CampoDinero.Tarifa, Sencillo, v, "320.00", Admin, Rol.Administrador));

        var a = await Ultimo("Tarifa.Modificar", "Tarifa", $"{Sencillo}-{v}");
        Assert.Equal(300m, Json(a.ValorAnterior).GetProperty("tarifa").GetDecimal());
        Assert.Equal(320m, Json(a.ValorNuevo).GetProperty("tarifa").GetDecimal());
        Assert.Equal("Aud HU68 a", Json(a.ValorNuevo).GetProperty("vehiculo").GetString());
    }

    [Fact] // CP-HU68-01, ejemplo 2
    public async Task CP_HU68_01_el_cambio_de_valor_de_pago_queda_en_la_bitacora()
    {
        var v = await TipoVehiculo("Aud HU68 b");
        Ok(await _bd.Catalogo.RegistrarAsync(CampoDinero.ValorPago, Sencillo, v, "100.00", Admin, Rol.Administrador));

        Ok(await _bd.Catalogo.ModificarAsync(CampoDinero.ValorPago, Sencillo, v, "110.00", Admin, Rol.Administrador));

        var a = await Ultimo("ValorPago.Modificar", "ValorPago", $"{Sencillo}-{v}");
        Assert.Equal(100m, Json(a.ValorAnterior).GetProperty("valorPago").GetDecimal());
        Assert.Equal(110m, Json(a.ValorNuevo).GetProperty("valorPago").GetDecimal());
    }

    [Fact] // CP-HU68-01, ejemplo 3
    public async Task CP_HU68_01_el_cambio_de_precio_y_exencion_de_un_producto_queda_en_la_bitacora()
    {
        var id = await Producto("Aud HU68");

        Ok(await _inv.ModificarAsync(id, "55.00", true, Admin, Rol.Administrador));

        var a = await Ultimo("Producto.Modificar", "Producto", id.ToString());
        var antes = Json(a.ValorAnterior);
        var despues = Json(a.ValorNuevo);
        Assert.Equal(50m, antes.GetProperty("precio").GetDecimal());
        Assert.False(antes.GetProperty("exentoItbis").GetBoolean());
        Assert.Equal(55m, despues.GetProperty("precio").GetDecimal());
        Assert.True(despues.GetProperty("exentoItbis").GetBoolean());
    }

    [Fact] // CP-HU68-01, ejemplo 4
    public async Task CP_HU68_01_marcar_exento_un_tipo_de_lavado_queda_en_la_bitacora()
    {
        Ok(await _bd.Catalogo.CrearTipoLavadoAsync("Aud HU68", false, Admin, Rol.Administrador));
        var id = await _bd.Db.TiposLavado.Where(t => t.Nombre == "Aud HU68").Select(t => t.Id).SingleAsync();

        Ok(await _bd.Catalogo.EditarTipoLavadoAsync(id, "Aud HU68", true, Admin, Rol.Administrador));

        var a = await Ultimo("TipoLavado.Editar", "TipoLavado", id.ToString());
        Assert.False(Json(a.ValorAnterior).GetProperty("exentoItbis").GetBoolean());
        Assert.True(Json(a.ValorNuevo).GetProperty("exentoItbis").GetBoolean());
    }

    [Fact] // CP-HU68-01, ejemplo 5
    public async Task CP_HU68_01_renombrar_un_tipo_de_vehiculo_queda_en_la_bitacora()
    {
        var id = await TipoVehiculo("Aud HU68 c");

        Ok(await _bd.Catalogo.EditarTipoVehiculoAsync(id, "Aud HU68 d", Admin, Rol.Administrador));

        var a = await Ultimo("TipoVehiculo.Editar", "TipoVehiculo", id.ToString());
        Assert.Equal("Aud HU68 c", Json(a.ValorAnterior).GetProperty("nombre").GetString());
        Assert.Equal("Aud HU68 d", Json(a.ValorNuevo).GetProperty("nombre").GetString());
    }

    [Fact] // CP-HU68-01, ejemplo 6
    public async Task CP_HU68_01_el_cambio_de_datos_del_negocio_queda_en_la_bitacora()
    {
        Ok(await _bd.Catalogo.GuardarNegocioAsync("Calle A", null, null, Admin, Rol.Administrador));

        Ok(await _bd.Catalogo.GuardarNegocioAsync("Calle B", null, null, Admin, Rol.Administrador));

        var a = await Ultimo("Negocio.Editar", "Negocio", DatosNegocio.IdUnico.ToString());
        Assert.Equal("Calle A", Json(a.ValorAnterior).GetProperty("direccion").GetString());
        Assert.Equal("Calle B", Json(a.ValorNuevo).GetProperty("direccion").GetString());
    }

    [Fact] // CP-HU68-01, ejemplo 7
    public async Task CP_HU68_01_el_cambio_de_rol_de_un_usuario_queda_en_la_bitacora_sin_la_contrasena()
    {
        var u = _bd.AgregarUsuario("aud_hu68", "Clave-QA-2026", Rol.Cajero, nombre: "Aud HU68");

        Ok(await _bd.Usuarios.EditarAsync(u.Id, "Aud HU68", "aud_hu68", Rol.Lavador, Admin));

        var a = await Ultimo("Usuario.Editar", "Usuario", u.Id.ToString());
        Assert.Equal("Cajero", Json(a.ValorAnterior).GetProperty("rol").GetString());
        Assert.Equal("Lavador", Json(a.ValorNuevo).GetProperty("rol").GetString());
        Assert.DoesNotContain("Clave-QA-2026", a.ValorAnterior + a.ValorNuevo);
        Assert.DoesNotContain(u.PasswordHash, a.ValorAnterior + a.ValorNuevo);
    }

    [Fact] // CP-HU68-02
    public async Task CP_HU68_02_el_cambio_de_visibilidad_de_montos_queda_con_valor_anterior_y_nuevo()
    {
        Ok(await _lav.CambiarVisibilidadMontosAsync(true, Admin, Rol.Administrador));

        var a = await Ultimo("Configuracion.Cambiar", "Configuracion", ConfiguracionService.LavadoresVenMontos);
        Assert.Contains("false", a.ValorAnterior);
        Assert.Contains("true", a.ValorNuevo);
    }

    [Fact] // CP-HU68-03
    public async Task CP_HU68_03_un_cambio_rechazado_no_deja_registro()
    {
        await TipoVehiculo("Atom HU68");
        var u = _bd.AgregarUsuario("otro_hu68", "Clave-QA-2026", Rol.Cajero);
        _bd.AgregarUsuario("ocupado_hu68", "Clave-QA-2026", Rol.Cajero);
        var antes = await Registros();

        Assert.False((await _bd.Catalogo.CrearTipoVehiculoAsync("atom hu68", Admin, Rol.Administrador)).Ok); // duplicado
        Assert.False((await _bd.Catalogo.ModificarAsync(CampoDinero.Tarifa, Sencillo, Carro, "-5", Admin, Rol.Administrador)).Ok);
        Assert.False((await _inv.ModificarAsync(999, "10", false, Admin, Rol.Administrador)).Ok);
        Assert.False((await _bd.Usuarios.EditarAsync(u.Id, "Otro", "ocupado_hu68", Rol.Cajero, Admin)).Ok); // usuario repetido
        Assert.False((await _bd.Catalogo.GuardarNegocioAsync("Calle C", null, null, "cajero1", Rol.Cajero)).Ok); // sin permiso

        _bd.Db.ChangeTracker.Clear();
        Assert.Equal(antes, await Registros());
    }

    [Fact] // CP-HU68-03: el registro y el cambio se guardan juntos o no se guarda ninguno
    public async Task CP_HU68_03_el_registro_se_guarda_en_la_misma_operacion_que_el_cambio()
    {
        var id = await Producto("Atom HU68");
        Ok(await _inv.ModificarAsync(id, "60.00", false, Admin, Rol.Administrador));

        _bd.Db.ChangeTracker.Clear();
        var precio = await _bd.Db.Productos.Where(p => p.Id == id).Select(p => p.Precio).SingleAsync();
        var registros = await _bd.Db.AuditLogs.CountAsync(a => a.Accion == "Producto.Modificar" && a.EntidadId == id.ToString());
        Assert.Equal(60m, precio);
        Assert.Equal(1, registros);
    }

    [Fact] // CP-HU68-04
    public async Task CP_HU68_04_guardar_sin_cambios_no_genera_registro()
    {
        var p = await Producto("SinCambio HU68");
        var v = await TipoVehiculo("SinCambio HU68");
        var u = _bd.AgregarUsuario("sincambio", "Clave-QA-2026", Rol.Cajero, nombre: "Sin Cambio");
        Ok(await _bd.Catalogo.RegistrarAsync(CampoDinero.Tarifa, Sencillo, v, "300", Admin, Rol.Administrador));
        Ok(await _bd.Catalogo.GuardarNegocioAsync("Calle A", null, null, Admin, Rol.Administrador));
        var antes = await Registros();

        // Cada guardado lee de nuevo de la base, como una visita nueva a la pantalla: así el precio llega con la escala con
        // que lo devuelve el motor (SQLite: 50.0) y el del formulario con 2 decimales (50.00). SCRUM-696.
        _bd.Db.ChangeTracker.Clear();
        Ok(await _inv.ModificarAsync(p, "50.00", false, Admin, Rol.Administrador));
        _bd.Db.ChangeTracker.Clear();
        Ok(await _inv.ModificarAsync(p, "50", false, Admin, Rol.Administrador));
        _bd.Db.ChangeTracker.Clear();
        Ok(await _bd.Catalogo.EditarTipoVehiculoAsync(v, "SinCambio HU68", Admin, Rol.Administrador));
        _bd.Db.ChangeTracker.Clear();
        Ok(await _bd.Catalogo.ModificarAsync(CampoDinero.Tarifa, Sencillo, v, "300.00", Admin, Rol.Administrador));
        _bd.Db.ChangeTracker.Clear();
        Ok(await _bd.Catalogo.GuardarNegocioAsync("Calle A", null, null, Admin, Rol.Administrador));
        _bd.Db.ChangeTracker.Clear();
        Ok(await _bd.Usuarios.EditarAsync(u.Id, "Sin Cambio", "sincambio", Rol.Cajero, Admin));
        _bd.Db.ChangeTracker.Clear();
        Ok(await _lav.CambiarVisibilidadMontosAsync(false, Admin, Rol.Administrador));

        _bd.Db.ChangeTracker.Clear();
        Assert.Equal(antes, await Registros());
        Assert.Equal(50m, await _bd.Db.Productos.Where(x => x.Id == p).Select(x => x.Precio).SingleAsync());
    }

    [Fact] // SCRUM-696: los montos se registran con 2 decimales, sin importar cómo los devuelva la base
    public async Task Los_montos_en_la_bitacora_se_guardan_siempre_con_dos_decimales()
    {
        var p = await Producto("Formato HU68", precio: "50");
        var v = await TipoVehiculo("Formato HU68");
        Ok(await _bd.Catalogo.RegistrarAsync(CampoDinero.Tarifa, Sencillo, v, "300", Admin, Rol.Administrador));
        _bd.Db.ChangeTracker.Clear();

        Ok(await _inv.ModificarAsync(p, "55.5", false, Admin, Rol.Administrador));
        Ok(await _bd.Catalogo.ModificarAsync(CampoDinero.Tarifa, Sencillo, v, "320", Admin, Rol.Administrador));

        var producto = await Ultimo("Producto.Modificar", "Producto", p.ToString());
        Assert.Contains("\"precio\":50.00", producto.ValorAnterior);
        Assert.Contains("\"precio\":55.50", producto.ValorNuevo);
        var tarifa = await Ultimo("Tarifa.Modificar", "Tarifa", $"{Sencillo}-{v}");
        Assert.Contains("\"tarifa\":300.00", tarifa.ValorAnterior);
        Assert.Contains("\"tarifa\":320.00", tarifa.ValorNuevo);
        var creado = await _bd.Db.AuditLogs.SingleAsync(a => a.Accion == "Producto.Crear" && a.EntidadId == p.ToString());
        Assert.Contains("\"precio\":50.00", creado.ValorNuevo);
    }

    [Theory] // SCRUM-696
    [InlineData("50", "50.00")]
    [InlineData("50.0", "50.00")]
    [InlineData("50.5", "50.50")]
    [InlineData("1234.56", "1234.56")]
    public void DosDecimales_deja_el_monto_con_dos_decimales_sin_cambiar_su_valor(string entrada, string esperado)
    {
        var v = decimal.Parse(entrada, System.Globalization.CultureInfo.InvariantCulture);
        var r = Dinero.DosDecimales(v);
        Assert.Equal(v, r);
        Assert.Equal(esperado, r.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    // ---------- HU-69 Operaciones ----------

    [Fact] // CP-HU69-01
    public async Task CP_HU69_01_se_registran_envio_correccion_rechazo_y_aprobacion_de_cierres()
    {
        await AbrirCaja();
        var apertura = await _bd.Db.Aperturas.Select(a => a.Id).SingleAsync();

        Ok(await _cie.EnviarAsync(apertura, "1000.00", null, "cajero1", Rol.Cajero));
        var primero = await _bd.Db.Cierres.Select(c => c.Id).SingleAsync();
        var envio = await Ultimo("Cierre.Enviar", "Cierre", primero.ToString(), "cajero1");
        Assert.Equal(1000m, Json(envio.ValorNuevo).GetProperty("conteoFisico").GetDecimal());

        Ok(await _cie.CorregirAsync(primero, "1000.00", "990.00", "Faltaron 10 pesos", "cajero1", Rol.Cajero));
        var correccion = await Ultimo("Cierre.Corregir", "Cierre", primero.ToString(), "cajero1");
        Assert.NotNull(correccion.ValorAnterior);
        Assert.Contains("990", correccion.ValorNuevo);

        Ok(await _cie.RechazarAsync(primero, "Volver a contar", Admin, Rol.Administrador));
        var rechazo = await Ultimo("Cierre.Rechazar", "Cierre", primero.ToString());
        Assert.Equal("Rechazado", Json(rechazo.ValorNuevo).GetProperty("estado").GetString());

        Ok(await _cie.EnviarAsync(apertura, "1000.00", null, "cajero1", Rol.Cajero));
        var segundo = await _bd.Db.Cierres.MaxAsync(c => c.Id);
        Ok(await _cie.AprobarAsync(segundo, Admin, Rol.Administrador));
        var aprobacion = await Ultimo("Cierre.Aprobar", "Cierre", segundo.ToString());
        Assert.Equal("Pendiente", Json(aprobacion.ValorAnterior).GetProperty("estado").GetString());
        Assert.Equal("Aprobado", Json(aprobacion.ValorNuevo).GetProperty("estado").GetString());

        Assert.Equal(2, await _bd.Db.AuditLogs.CountAsync(a => a.Accion == "Cierre.Enviar"));
    }

    [Fact] // CP-HU69-02
    public async Task CP_HU69_02_se_registran_el_pago_a_un_lavador_y_su_reversion()
    {
        await AbrirCaja();
        var luis = _bd.AgregarUsuario("luis", "Secreta123", Rol.Lavador, nombre: "Luis Lavador");
        await Facturar(luis);
        var periodo = new Periodo(Periodo.Hoy(_bd.Reloj).AddDays(-6), Periodo.Hoy(_bd.Reloj));
        var (rc, calculo) = await _pag.CalcularAsync(luis.Id, periodo, Rol.Administrador);
        Ok(rc);

        var (rp, pagoId) = await _pag.RegistrarAsync(luis.Id, calculo!.Periodo, calculo.Firma, Admin, Rol.Administrador, OrigenPago.Fuera);
        Ok(rp);
        var pago = await Ultimo("Pago.Registrar", "PagoLavador", pagoId!.Value.ToString());
        Assert.Contains("100", pago.ValorNuevo);

        _bd.Db.ChangeTracker.Clear();
        Ok(await _pag.RevertirAsync(pagoId.Value, "admin2", Rol.Administrador));
        var reversion = await Ultimo("Pago.Revertir", "PagoLavador", pagoId.Value.ToString(), "admin2");
        Assert.NotNull(reversion.ValorAnterior);
        Assert.NotNull(reversion.ValorNuevo);
    }

    [Fact] // CP-HU69-03
    public async Task CP_HU69_03_se_registran_apertura_movimiento_de_inventario_factura_y_cancelacion()
    {
        await AbrirCaja();
        var apertura = await _bd.Db.Aperturas.Select(a => a.Id).SingleAsync();
        var caja = await Ultimo("Caja.Abrir", "Caja", apertura.ToString(), "cajero1");
        Assert.Equal(1000m, Json(caja.ValorNuevo).GetProperty("fondoInicial").GetDecimal());

        var p = await Producto("Producto HU69", existencias: "0");
        Ok(await _inv.RegistrarMovimientoAsync(p, TipoMovimiento.Entrada, "5", "Compra", Admin, Rol.Administrador));
        var mov = await Ultimo("Movimiento.Registrar", "Movimiento", p.ToString());
        Assert.Equal(0, Json(mov.ValorAnterior).GetProperty("existencias").GetInt32());
        Assert.Equal(5, Json(mov.ValorNuevo).GetProperty("existencias").GetInt32());
        Assert.Equal("Compra", Json(mov.ValorNuevo).GetProperty("motivo").GetString());

        var luis = _bd.AgregarUsuario("luis", "Secreta123", Rol.Lavador);
        var factura = await Facturar(luis);
        await Ultimo("Factura.Generar", "Factura", factura.ToString(), "cajero1");

        Ok(await _can.CancelarDirectamenteAsync(factura, "Auditoría", Admin, Rol.Administrador));
        var cancelacion = await Ultimo("Factura.Cancelar", "Factura", factura.ToString());
        Assert.Equal("Auditoría", Json(cancelacion.ValorNuevo).GetProperty("motivo").GetString());
        Assert.Equal("Cancelada", Json(cancelacion.ValorNuevo).GetProperty("estado").GetString());
    }

    // ---------- Lectura de los valores en la bitácora ----------

    [Fact] // los acentos que el JSON guarda escapados se leen como texto normal en la pantalla
    public void Los_valores_se_muestran_sin_escapes_y_sin_cambiar_el_contenido()
    {
        var guardado = JsonSerializer.Serialize(new { motivo = "Auditoría <b>", monto = 10.5m });
        Assert.Contains("\\u00ED", guardado);

        var legible = AuditoriaService.Legible(guardado);

        Assert.Equal("{\"motivo\":\"Auditoría <b>\",\"monto\":10.5}", legible);
        Assert.Null(AuditoriaService.Legible(null));
        Assert.Equal("texto libre", AuditoriaService.Legible("texto libre"));
    }
}
