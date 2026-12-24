using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>EP-02 (SCRUM-189 a SCRUM-196): tipos, tarifas, valores de pago y datos del negocio.</summary>
public class CatalogoServiceTests : IDisposable
{
    private readonly BaseDatos _t = new();
    public void Dispose() => _t.Dispose();

    private CatalogoService C => _t.Catalogo;
    private Task<List<AuditLog>> Bitacora(string accion) => _t.Db.AuditLogs.Where(a => a.Accion == accion).ToListAsync();
    private async Task<int> IdLavado(string nombre) => (await _t.Db.TiposLavado.SingleAsync(t => t.Nombre == nombre)).Id;
    private async Task<int> IdVehiculo(string nombre) => (await _t.Db.TiposVehiculo.SingleAsync(t => t.Nombre == nombre)).Id;
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    // ---------- HU-09 Tipos de lavado ----------
    [Fact] // criterio 1
    public async Task Trae_los_tipos_de_lavado_iniciales_con_Sencillo_por_defecto()
    {
        var lavados = await C.ListarLavadosAsync();
        Assert.Equal(["Sencillo", "Profundo", "Especial", "Personalizado"], lavados.Select(t => t.Nombre));
        Assert.Equal(["Sencillo"], lavados.Where(t => t.PorDefecto).Select(t => t.Nombre));
    }

    [Fact] // criterios 2, 3 y 5
    public async Task El_administrador_crea_un_tipo_de_lavado_exento_y_queda_en_bitacora()
    {
        var r = await C.CrearTipoLavadoAsync("  Premium ", exento: true, "admin", Rol.Administrador);
        Assert.True(r.Ok);
        var t = await _t.Db.TiposLavado.SingleAsync(x => x.Nombre == "Premium");
        Assert.True(t.ExentoItbis);
        Assert.False(t.PorDefecto);
        var log = Assert.Single(await Bitacora("TipoLavado.Crear"));
        Assert.Equal("admin", log.Usuario);
        Assert.Contains("Premium", log.ValorNuevo);
    }

    [Theory] // criterio 2: solo el administrador
    [InlineData(Rol.Cajero)]
    [InlineData(Rol.Lavador)]
    public async Task Otros_roles_no_crean_ni_modifican_tipos_de_lavado(Rol rol)
    {
        Assert.False((await C.CrearTipoLavadoAsync("Premium", false, "x", rol)).Ok);
        Assert.False((await C.EditarTipoLavadoAsync(await IdLavado("Sencillo"), "Otro", true, "x", rol)).Ok);
        Assert.Equal(4, await _t.Db.TiposLavado.CountAsync());
        Assert.Equal("Sencillo", (await _t.Db.TiposLavado.AsNoTracking().OrderBy(t => t.Id).FirstAsync()).Nombre);
    }

    [Fact] // criterio 4
    public async Task Al_crear_un_tipo_de_lavado_avisa_de_las_combinaciones_sin_tarifa_ni_valor_de_pago()
    {
        var r = await C.CrearTipoLavadoAsync("Premium", false, "admin", Rol.Administrador);
        Assert.Equal(4, r.Avisos.Count); // una por cada tipo de vehículo
        Assert.Contains("Premium × Carro: falta tarifa y valor de pago", r.Avisos);
    }

    [Fact]
    public async Task Modificar_el_tipo_de_lavado_cambia_nombre_y_marca_de_ITBIS_y_registra_antes_y_despues()
    {
        var id = await IdLavado("Profundo");
        Assert.True((await C.EditarTipoLavadoAsync(id, "Profundo Plus", true, "admin", Rol.Administrador)).Ok);
        var t = await _t.Db.TiposLavado.AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.Equal(("Profundo Plus", true), (t.Nombre, t.ExentoItbis));
        var log = Assert.Single(await Bitacora("TipoLavado.Editar"));
        Assert.Contains("\"exentoItbis\":false", log.ValorAnterior);
        Assert.Contains("\"exentoItbis\":true", log.ValorNuevo);
        // sin cambios: no hay nueva entrada
        await C.EditarTipoLavadoAsync(id, "Profundo Plus", true, "admin", Rol.Administrador);
        Assert.Single(await Bitacora("TipoLavado.Editar"));
    }

    [Theory]
    [InlineData("", "Nombre")]
    [InlineData("   ", "Nombre")]
    [InlineData("sencillo", "Nombre")] // duplicado sin distinguir mayúsculas
    public async Task Crear_tipo_de_lavado_valida_nombre_obligatorio_y_unico(string nombre, string campo)
    {
        var r = await C.CrearTipoLavadoAsync(nombre, false, "admin", Rol.Administrador);
        Assert.Contains(campo, r.Errores.Keys);
        Assert.Equal(4, await _t.Db.TiposLavado.CountAsync());
    }

    [Fact]
    public async Task Renombrar_a_un_nombre_existente_o_editar_un_tipo_inexistente_da_error()
    {
        Assert.Contains("Nombre", (await C.EditarTipoLavadoAsync(await IdLavado("Profundo"), "ESPECIAL", false, "a", Rol.Administrador)).Errores.Keys);
        Assert.Contains("General", (await C.EditarTipoLavadoAsync(999, "X", false, "a", Rol.Administrador)).Errores.Keys);
    }

    // ---------- HU-10 Tipos de vehículo ----------
    [Fact] // criterio 1
    public async Task Trae_los_tipos_de_vehiculo_iniciales()
    {
        Assert.Equal(["Motor", "Carro", "Camión", "Autobús"], (await C.ListarVehiculosAsync()).Select(t => t.Nombre));
    }

    [Fact] // criterios 2, 3 y 4
    public async Task Solo_el_administrador_crea_tipos_de_vehiculo_y_se_avisa_de_las_combinaciones_incompletas()
    {
        Assert.False((await C.CrearTipoVehiculoAsync("Tractor", "caja", Rol.Cajero)).Ok);
        var r = await C.CrearTipoVehiculoAsync("Tractor", "admin", Rol.Administrador);
        Assert.True(r.Ok);
        Assert.Equal(4, r.Avisos.Count); // una por cada tipo de lavado
        Assert.Contains("Especial × Tractor: falta tarifa y valor de pago", r.Avisos);
        Assert.Contains("Personalizado × Tractor: falta valor de pago", r.Avisos); // no lleva tarifa
        Assert.Single(await Bitacora("TipoVehiculo.Crear"));
    }

    [Fact]
    public async Task Modificar_tipo_de_vehiculo_es_solo_del_administrador_valida_duplicados_y_queda_en_bitacora()
    {
        var id = await IdVehiculo("Motor");
        Assert.False((await C.EditarTipoVehiculoAsync(id, "Moto", "caja", Rol.Cajero)).Ok);
        Assert.Contains("Nombre", (await C.EditarTipoVehiculoAsync(id, "carro", "admin", Rol.Administrador)).Errores.Keys);
        Assert.True((await C.EditarTipoVehiculoAsync(id, "Moto", "admin", Rol.Administrador)).Ok);
        var log = Assert.Single(await Bitacora("TipoVehiculo.Editar"));
        Assert.Contains("Motor", log.ValorAnterior);
        Assert.Contains("Moto", log.ValorNuevo);
    }

    // ---------- HU-11 / HU-13 Registrar tarifa y valor de pago ----------
    [Theory] // criterios 1 a 4 de HU-11 y 1 a 3 de HU-13
    [InlineData(CampoDinero.Tarifa, Rol.Cajero)]
    [InlineData(CampoDinero.Tarifa, Rol.Administrador)]
    [InlineData(CampoDinero.ValorPago, Rol.Cajero)]
    [InlineData(CampoDinero.ValorPago, Rol.Administrador)]
    public async Task Cajero_y_administrador_registran_el_valor_de_una_combinacion_cualquiera(CampoDinero campo, Rol rol)
    {
        var l = await IdLavado("Especial");
        var v = await IdVehiculo("Autobús"); // cualquier vehículo con cualquier lavado
        var r = await C.RegistrarAsync(campo, l, v, "350.50", "usuario", rol);
        Assert.True(r.Ok);
        var c = await _t.Db.Combinaciones.SingleAsync();
        Assert.Equal(350.50m, campo == CampoDinero.Tarifa ? c.Tarifa : c.ValorPago);
        Assert.Null(campo == CampoDinero.Tarifa ? c.ValorPago : c.Tarifa); // registrar uno no toca el otro
        Assert.Single(await Bitacora($"{campo}.Registrar"));
    }

    [Fact]
    public async Task El_lavador_no_puede_registrar()
    {
        var r = await C.RegistrarAsync(CampoDinero.Tarifa, await IdLavado("Sencillo"), await IdVehiculo("Carro"), "100", "luis", Rol.Lavador);
        Assert.Contains("General", r.Errores.Keys);
        Assert.Empty(_t.Db.Combinaciones);
    }

    [Theory] // existe una sola tarifa / un solo valor por combinación
    [InlineData(CampoDinero.Tarifa)]
    [InlineData(CampoDinero.ValorPago)]
    public async Task Solo_se_registra_si_la_combinacion_no_lo_tiene_y_el_cajero_no_puede_sobrescribir(CampoDinero campo)
    {
        int l = await IdLavado("Sencillo"), v = await IdVehiculo("Carro");
        await C.RegistrarAsync(campo, l, v, "100", "caja", Rol.Cajero);
        var otra = await C.RegistrarAsync(campo, l, v, "999", "caja", Rol.Cajero);
        Assert.Contains("Valor", otra.Errores.Keys);
        var c = await _t.Db.Combinaciones.SingleAsync();
        Assert.Equal(100m, campo == CampoDinero.Tarifa ? c.Tarifa : c.ValorPago);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("abc")]
    [InlineData("10.999")]
    [InlineData("10000000")]
    public async Task Los_montos_invalidos_se_rechazan(string monto)
    {
        var r = await C.RegistrarAsync(CampoDinero.Tarifa, await IdLavado("Sencillo"), await IdVehiculo("Carro"), monto, "caja", Rol.Cajero);
        Assert.Contains("Valor", r.Errores.Keys);
        Assert.Empty(_t.Db.Combinaciones);
    }

    [Theory]
    [InlineData("150", 150)]
    [InlineData("150.5", 150.5)]
    [InlineData("150,50", 150.50)]
    [InlineData("1,250.75", 1250.75)]
    [InlineData(" 99.99 ", 99.99)]
    public void Dinero_acepta_los_formatos_habituales(string texto, double esperado)
    {
        Assert.True(Dinero.TryParse(texto, out var v));
        Assert.Equal((decimal)esperado, v);
    }

    [Fact]
    public async Task Una_combinacion_inexistente_se_rechaza()
    {
        var r = await C.RegistrarAsync(CampoDinero.Tarifa, 999, 999, "100", "caja", Rol.Cajero);
        Assert.Contains("General", r.Errores.Keys);
    }

    // ---------- HU-12 / HU-14 Modificar ----------
    [Theory] // criterio 1: el cajero no modifica (CL-28)
    [InlineData(CampoDinero.Tarifa)]
    [InlineData(CampoDinero.ValorPago)]
    public async Task El_cajero_no_puede_modificar_un_valor_registrado(CampoDinero campo)
    {
        int l = await IdLavado("Sencillo"), v = await IdVehiculo("Carro");
        await C.RegistrarAsync(campo, l, v, "100", "caja", Rol.Cajero);
        var r = await C.ModificarAsync(campo, l, v, "200", "caja", Rol.Cajero);
        Assert.Contains("General", r.Errores.Keys);
        var c = await _t.Db.Combinaciones.AsNoTracking().SingleAsync();
        Assert.Equal(100m, campo == CampoDinero.Tarifa ? c.Tarifa : c.ValorPago);
        Assert.Empty(await Bitacora($"{campo}.Modificar"));
    }

    [Theory] // criterio 3 (y 2 de HU-14: el valor de pago cambia solo hacia adelante)
    [InlineData(CampoDinero.Tarifa)]
    [InlineData(CampoDinero.ValorPago)]
    public async Task El_administrador_modifica_y_queda_en_bitacora_con_valor_anterior_y_nuevo(CampoDinero campo)
    {
        int l = await IdLavado("Sencillo"), v = await IdVehiculo("Carro");
        await C.RegistrarAsync(campo, l, v, "100", "caja", Rol.Cajero);
        Assert.True((await C.ModificarAsync(campo, l, v, "125.25", "admin", Rol.Administrador)).Ok);
        var c = await _t.Db.Combinaciones.AsNoTracking().SingleAsync();
        Assert.Equal(125.25m, campo == CampoDinero.Tarifa ? c.Tarifa : c.ValorPago);
        var log = Assert.Single(await Bitacora($"{campo}.Modificar"));
        Assert.Contains("100", log.ValorAnterior);
        Assert.Contains("125.25", log.ValorNuevo);
        // mismo valor: sin nueva entrada
        await C.ModificarAsync(campo, l, v, "125.25", "admin", Rol.Administrador);
        Assert.Single(await Bitacora($"{campo}.Modificar"));
    }

    [Fact]
    public async Task No_se_puede_modificar_lo_que_aun_no_esta_registrado_ni_con_monto_invalido()
    {
        int l = await IdLavado("Sencillo"), v = await IdVehiculo("Carro");
        Assert.Contains("Valor", (await C.ModificarAsync(CampoDinero.Tarifa, l, v, "100", "admin", Rol.Administrador)).Errores.Keys);
        await C.RegistrarAsync(CampoDinero.Tarifa, l, v, "100", "admin", Rol.Administrador);
        Assert.Contains("Valor", (await C.ModificarAsync(CampoDinero.Tarifa, l, v, "-1", "admin", Rol.Administrador)).Errores.Keys);
    }

    // ---------- HU-15 Combinaciones incompletas ----------
    [Fact] // criterios 1 y 3 (la regla que usará facturación)
    public async Task Lista_las_combinaciones_incompletas_indicando_que_falta_y_expone_si_estan_completas()
    {
        var todas = await C.ListarCombinacionesAsync();
        Assert.Equal(16, todas.Count); // 4 lavados × 4 vehículos
        Assert.All(todas, c => Assert.Equal(c.Lavado == "Personalizado" ? "Valor de pago" : "Tarifa y valor de pago", c.Falta));

        int l = await IdLavado("Sencillo"), v = await IdVehiculo("Carro");
        await C.RegistrarAsync(CampoDinero.Tarifa, l, v, "100", "caja", Rol.Cajero);
        var combo = (await C.ListarCombinacionesAsync()).Single(c => c.LavadoId == l && c.VehiculoId == v);
        Assert.Equal("Valor de pago", combo.Falta);
        Assert.False(await C.CombinacionCompletaAsync(l, v));

        await C.RegistrarAsync(CampoDinero.ValorPago, l, v, "40", "caja", Rol.Cajero);
        Assert.True(await C.CombinacionCompletaAsync(l, v));
        Assert.Equal(15, (await C.ListarCombinacionesAsync(soloIncompletas: true)).Count);

        var soloValor = await IdVehiculo("Motor");
        await C.RegistrarAsync(CampoDinero.ValorPago, l, soloValor, "30", "caja", Rol.Cajero);
        Assert.Equal("Tarifa", (await C.ListarCombinacionesAsync()).Single(c => c.LavadoId == l && c.VehiculoId == soloValor).Falta);
    }

    // ---------- HU-99 Eliminar tipos de lavado ----------
    [Fact] // RF-202, RN-58
    public async Task Un_tipo_eliminado_desaparece_del_catalogo_y_al_restaurarlo_recupera_sus_valores()
    {
        int l = await IdLavado("Especial"), v = await IdVehiculo("Carro");
        await C.RegistrarAsync(CampoDinero.Tarifa, l, v, "900", "caja", Rol.Cajero);

        Assert.True((await C.EliminarTipoLavadoAsync(l, true, "admin", Rol.Administrador)).Ok);
        Assert.DoesNotContain(await C.ListarLavadosAsync(), t => t.Id == l);
        Assert.Contains(await C.ListarLavadosEliminadosAsync(), t => t.Id == l);
        Assert.DoesNotContain(await C.ListarCombinacionesAsync(), c => c.LavadoId == l);
        Assert.False((await C.RegistrarAsync(CampoDinero.ValorPago, l, v, "90", "caja", Rol.Cajero)).Ok);
        Assert.False((await C.EditarTipoLavadoAsync(l, "Otro", false, "admin", Rol.Administrador)).Ok);
        Assert.Contains("Restáurelo", (await C.CrearTipoLavadoAsync("especial", false, "admin", Rol.Administrador)).Errores["Nombre"]); // CL-67
        Assert.Contains("\"eliminado\":true", Assert.Single(await Bitacora("TipoLavado.Eliminar")).ValorNuevo);

        Assert.True((await C.EliminarTipoLavadoAsync(l, false, "admin", Rol.Administrador)).Ok);
        Assert.Equal(900m, (await C.ListarCombinacionesAsync()).Single(c => c.LavadoId == l && c.VehiculoId == v).Tarifa);
        Assert.Single(await Bitacora("TipoLavado.Restaurar"));
    }

    [Fact]
    public async Task No_se_elimina_el_tipo_por_defecto_y_solo_elimina_el_administrador()
    {
        Assert.Equal(CatalogoService.LavadoPorDefecto, (await C.EliminarTipoLavadoAsync(await IdLavado("Sencillo"), true, "admin", Rol.Administrador)).Errores["General"]);
        foreach (var rol in new[] { Rol.Cajero, Rol.Lavador })
            Assert.Equal(CatalogoService.SoloAdministrador, (await C.EliminarTipoLavadoAsync(await IdLavado("Especial"), true, "x", rol)).Errores["General"]);
        Assert.Empty(await C.ListarLavadosEliminadosAsync());
    }

    // ---------- HU-100 Lavado personalizado ----------
    [Fact] // RF-203: sin tarifa, solo valor de pago
    public async Task El_lavado_personalizado_no_admite_tarifa_y_se_completa_con_el_valor_de_pago()
    {
        int l = await IdLavado("Personalizado"), v = await IdVehiculo("Carro");
        Assert.Contains("se escribe al facturar", (await C.RegistrarAsync(CampoDinero.Tarifa, l, v, "500", "caja", Rol.Cajero)).Errores["Valor"]);
        Assert.False(await C.CombinacionCompletaAsync(l, v));
        Assert.True((await C.RegistrarAsync(CampoDinero.ValorPago, l, v, "150", "caja", Rol.Cajero)).Ok);
        Assert.True(await C.CombinacionCompletaAsync(l, v));
    }

    [Theory] // la migración sobre una base que ya funciona, como producción
    [InlineData("PERSONALIZADO", 1)] // ya existía: se conserva y pasa a pedir el monto
    [InlineData("Otro", 2)]          // no existía: se crea
    public async Task La_migracion_deja_un_lavado_personalizado_sin_tocar_los_demas(string nombre, int personalizado)
    {
        using var conn = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        conn.Open();
        using var db = new CarwashGarcia.Web.Data.AppDbContext(new DbContextOptionsBuilder<CarwashGarcia.Web.Data.AppDbContext>().UseSqlite(conn).Options);
        await db.Database.MigrateAsync("TelefonoDelNegocio");
        await db.Database.ExecuteSqlRawAsync("INSERT INTO TiposLavado (Nombre, ExentoItbis, PorDefecto) VALUES ({0}, 0, 0)", nombre);
        await db.Database.MigrateAsync();

        var tipos = await db.TiposLavado.AsNoTracking().OrderBy(t => t.Id).ToListAsync();
        Assert.Equal(personalizado, tipos.Count);
        Assert.Equal(nombre, tipos[0].Nombre);
        Assert.Equal("personalizado", Assert.Single(tipos, t => t.MontoAlFacturar).Nombre.ToLowerInvariant());
        Assert.DoesNotContain(tipos, t => t.Eliminado);
    }

    // ---------- HU-16 Datos del negocio ----------
    [Fact] // criterio 1
    public async Task Existe_un_unico_registro_de_datos_del_negocio()
    {
        Assert.Equal(1, await _t.Db.DatosNegocio.CountAsync());
        await C.GuardarNegocioAsync("Calle 1", "123456789", null, "admin", Rol.Administrador);
        await C.GuardarNegocioAsync("Calle 2", "123456789", null, "admin", Rol.Administrador);
        Assert.Equal(1, await _t.Db.DatosNegocio.CountAsync());
    }

    [Fact] // criterios 2 y 3
    public async Task El_administrador_guarda_direccion_RNC_y_logo_y_queda_en_bitacora()
    {
        var r = await C.GuardarNegocioAsync("  Av. Principal 10, Santo Domingo ", "1-31-12345-6", Png, "admin", Rol.Administrador);
        Assert.True(r.Ok);
        var n = await C.ObtenerNegocioAsync();
        Assert.Equal("Av. Principal 10, Santo Domingo", n.Direccion);
        Assert.Equal("131123456", n.Rnc);
        Assert.Equal("image/png", n.LogoContentType);
        var logo = await C.ObtenerLogoAsync();
        Assert.Equal(Png, logo!.Value.Bytes);
        var log = Assert.Single(await Bitacora("Negocio.Editar"));
        Assert.Contains("Av. Principal", log.ValorNuevo);
        Assert.DoesNotContain("PNG", log.ValorNuevo); // el binario del logo no va a la bitácora
    }

    [Fact]
    public async Task Sin_logo_nuevo_se_conserva_el_actual_y_sin_cambios_no_hay_bitacora()
    {
        await C.GuardarNegocioAsync("Calle 1", "123456789", Png, "admin", Rol.Administrador);
        await C.GuardarNegocioAsync("Calle 2", "123456789", null, "admin", Rol.Administrador);
        Assert.NotNull(await C.ObtenerLogoAsync());
        await C.GuardarNegocioAsync("Calle 2", "123456789", null, "admin", Rol.Administrador);
        Assert.Equal(2, (await Bitacora("Negocio.Editar")).Count);
    }

    [Theory] // HU-96
    [InlineData("8095550196", "809-555-0196")]
    [InlineData(" (809) 555 0196 ", "809-555-0196")]
    [InlineData("+1 849-555-0196", "849-555-0196")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public async Task El_telefono_del_negocio_se_guarda_con_formato_y_queda_en_bitacora(string? escrito, string? guardado)
    {
        await C.GuardarNegocioAsync("Calle 1", null, null, "admin", Rol.Administrador, "829-555-0100");
        Assert.True((await C.GuardarNegocioAsync("Calle 1", null, null, "admin", Rol.Administrador, escrito)).Ok);
        Assert.Equal(guardado, (await C.ObtenerNegocioAsync()).Telefono);
        var log = (await Bitacora("Negocio.Editar"))[^1];
        Assert.Contains("829-555-0100", log.ValorAnterior);
        if (guardado is not null) Assert.Contains(guardado, log.ValorNuevo);
    }

    [Theory] // HU-96
    [InlineData("809555019")]
    [InlineData("80955501967")]
    [InlineData("809-555-01AB")]
    [InlineData("809-555-0196 ext. 2")]
    public async Task Un_telefono_que_no_tiene_10_digitos_se_rechaza(string telefono) =>
        Assert.Equal(CatalogoService.MensajeTelefono, (await C.GuardarNegocioAsync("Calle", null, null, "admin", Rol.Administrador, telefono)).Errores["Telefono"]);

    [Fact]
    public async Task Solo_el_administrador_modifica_los_datos_del_negocio()
    {
        var r = await C.GuardarNegocioAsync("Calle 1", "123456789", Png, "caja", Rol.Cajero);
        Assert.False(r.Ok);
        Assert.Null((await C.ObtenerNegocioAsync()).Direccion);
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("abcdefghi")]
    [InlineData("1234567890123")]
    public async Task Rechaza_un_RNC_con_formato_invalido(string rnc)
    {
        Assert.Contains("Rnc", (await C.GuardarNegocioAsync("Calle", rnc, null, "admin", Rol.Administrador)).Errores.Keys);
    }

    [Fact]
    public async Task Rechaza_logos_que_no_son_PNG_o_JPG_o_pasan_de_2_MB()
    {
        var svg = System.Text.Encoding.UTF8.GetBytes("<svg onload=alert(1)></svg>");
        Assert.Contains("Logo", (await C.GuardarNegocioAsync(null, null, svg, "admin", Rol.Administrador)).Errores.Keys);
        var grande = new byte[CatalogoService.MaxLogoBytes + 1];
        Png.CopyTo(grande, 0);
        Assert.Contains("Logo", (await C.GuardarNegocioAsync(null, null, grande, "admin", Rol.Administrador)).Errores.Keys);
        Assert.Null(await C.ObtenerLogoAsync());
        Assert.True((await C.GuardarNegocioAsync(null, null, [0xFF, 0xD8, 0xFF, 0xE0, 1], "admin", Rol.Administrador)).Ok); // JPG
        Assert.Equal("image/jpeg", (await C.ObtenerLogoAsync())!.Value.ContentType);
    }

    [Fact]
    public async Task Rechaza_una_direccion_demasiado_larga()
    {
        Assert.Contains("Direccion", (await C.GuardarNegocioAsync(new string('x', 301), null, null, "admin", Rol.Administrador)).Errores.Keys);
    }
}
