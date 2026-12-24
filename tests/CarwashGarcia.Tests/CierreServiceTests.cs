using System.Globalization;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>EP-07: cierre de caja sobre la base real (SQLite en memoria), con los escenarios de QA de cada historia.</summary>
public class CierreServiceTests : IDisposable
{
    private readonly BaseDatos _bd = new();
    private readonly CajaService _caja;
    private readonly FacturaService _fac;
    private readonly InventarioService _inv;
    private readonly CancelacionService _can;
    private readonly CierreService _cie;
    private int _apertura1;

    public CierreServiceTests()
    {
        _caja = new CajaService(_bd.Db, _bd.Reloj);
        _fac = new FacturaService(_bd.Db, _bd.Reloj);
        _inv = new InventarioService(_bd.Db, _bd.Reloj);
        _can = new CancelacionService(_bd.Db, _bd.Reloj);
        _cie = new CierreService(_bd.Db, _bd.Reloj);
        _apertura1 = Abrir("1000").GetAwaiter().GetResult();
    }

    public void Dispose() => _bd.Dispose();

    // ---------- Ayudas ----------
    private async Task<int> Abrir(string fondo = "1000")
    {
        var r = await _caja.AbrirAsync(fondo, "cajero1", Rol.Cajero);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return (await _caja.VigenteAsync())!.Id;
    }

    /// <summary>Genera una factura solo de un producto cuyo precio es el total pedido (sin ITBIS), en la apertura vigente.</summary>
    private async Task<Factura> Facturar(decimal total, MetodoPago metodo = MetodoPago.Efectivo, string actor = "cajero1", Rol rol = Rol.Cajero)
    {
        var nombre = "P" + Guid.NewGuid().ToString("N")[..10];
        Assert.True((await _inv.CrearAsync(nombre, total.ToString("0.00", CultureInfo.InvariantCulture), "100", false, "cajero1", Rol.Cajero)).Ok);
        var producto = await _bd.Db.Productos.Where(p => p.Nombre == nombre).Select(p => p.Id).SingleAsync();
        var (r, id) = await _fac.GenerarAsync(new BorradorFactura(null, false, metodo, null, [], [new ProductoFila { ProductoId = producto, Cantidad = 1 }]), actor, "Nombre " + actor, rol);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return (await _fac.ObtenerAsync(id!.Value))!;
    }

    private async Task<Resultado> Enviar(int aperturaId, string? conteo, string? comentario = null, Rol rol = Rol.Cajero, string actor = "cajero1") =>
        await _cie.EnviarAsync(aperturaId, conteo, comentario, actor, rol);

    private async Task<CierreCaja> EnviarBien(int aperturaId, string conteo, string? comentario = null)
    {
        var r = await Enviar(aperturaId, conteo, comentario);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return (await _cie.CierresDeAperturaAsync(aperturaId)).First();
    }

    private async Task<Resultado> Aprobar(CierreCaja c) => await _cie.AprobarAsync(c.Id, "admin1", Rol.Administrador);
    private async Task<Resultado> Rechazar(CierreCaja c, string? motivo = null) => await _cie.RechazarAsync(c.Id, motivo, "admin1", Rol.Administrador);

    private async Task<AperturaCaja> Apertura(int id) { _bd.Db.ChangeTracker.Clear(); return await _bd.Db.Aperturas.AsNoTracking().SingleAsync(a => a.Id == id); }
    private async Task<CierreCaja> Cierre(int id) { _bd.Db.ChangeTracker.Clear(); return await _bd.Db.Cierres.AsNoTracking().SingleAsync(c => c.Id == id); }

    // ---------- HU-89 cobrado por persona ----------
    [Fact] // RF-177
    public async Task El_panel_desglosa_lo_cobrado_por_persona_y_suma_igual_que_los_totales()
    {
        await Facturar(300m); await Facturar(100m, MetodoPago.Tarjeta);
        await Facturar(250m, actor: "admin1", rol: Rol.Administrador);
        await Facturar(80m, MetodoPago.Transferencia, "admin1", Rol.Administrador);
        var cancelada = await Facturar(999m);
        Assert.True((await _can.CancelarDirectamenteAsync(cancelada.Id, "error", "admin1", Rol.Administrador)).Ok);

        var p = (await _cie.PanelAsync(_apertura1, esAdmin: false))!;
        Assert.Equal([("admin1", "Nombre admin1", 2, 250m, 0m, 80m), ("cajero1", "Nombre cajero1", 2, 300m, 100m, 0m)],
            p.PorPersona.Select(x => (x.Usuario, x.Nombre, x.Totales.Facturas, x.Totales.Efectivo, x.Totales.Tarjeta, x.Totales.Transferencia)));
        Assert.Equal((p.Efectivo, p.Tarjeta, p.Transferencia, p.TotalGeneral),
            (p.PorPersona.Sum(x => x.Totales.Efectivo), p.PorPersona.Sum(x => x.Totales.Tarjeta), p.PorPersona.Sum(x => x.Totales.Transferencia), p.PorPersona.Sum(x => x.Totales.Total)));

        // Enviado el cierre, y con facturas en la apertura siguiente, el desglose del cierre sigue siendo el mismo.
        await EnviarBien(_apertura1, "1550");
        await Abrir("0"); await Facturar(500m);
        var enviado = (await _cie.PanelAsync(_apertura1, esAdmin: true))!;
        Assert.Equal(p.PorPersona, enviado.PorPersona);
        Assert.Equal(enviado.TotalGeneral, enviado.PorPersona.Sum(x => x.Totales.Total));
    }

    [Fact]
    public async Task Sin_facturas_no_hay_desglose() => Assert.Empty((await _cie.PanelAsync(_apertura1, esAdmin: false))!.PorPersona);

    // ---------- HU-43 resumen del cierre ----------
    [Fact] // criterios 2 y 3
    public async Task El_resumen_incluye_el_total_general_y_los_totales_por_metodo_de_pago()
    {
        await Facturar(300m); await Facturar(150m);
        await Facturar(708m, MetodoPago.Tarjeta);
        await Facturar(250m, MetodoPago.Transferencia);
        var r = (await _cie.ResumenAsync(_apertura1))!;
        Assert.Equal((450m, 708m, 250m, 1408m, 4), (r.Efectivo, r.Tarjeta, r.Transferencia, r.TotalGeneral, r.Facturas));
        Assert.Equal("RD$1,408.00", Dinero.Formato(r.TotalGeneral));
    }

    [Fact] // criterio 4
    public async Task El_efectivo_esperado_es_el_fondo_inicial_mas_el_total_en_efectivo()
    {
        await Facturar(450m); await Facturar(708m, MetodoPago.Tarjeta);
        var r = (await _cie.ResumenAsync(_apertura1))!;
        Assert.Equal((1000m, 1450m), (r.FondoInicial, r.EfectivoEsperado)); // la tarjeta no entra
        Assert.Equal("RD$1,450.00", Dinero.Formato(r.EfectivoEsperado));
    }

    [Fact] // criterio 2: todas las facturas no canceladas de la apertura aunque abarquen varios días
    public async Task El_resumen_incluye_las_facturas_no_canceladas_de_varios_dias_y_excluye_las_canceladas()
    {
        await Facturar(200m);
        _bd.Reloj.Avanzar(TimeSpan.FromDays(1)); await Facturar(300m);
        _bd.Reloj.Avanzar(TimeSpan.FromDays(1)); await Facturar(400m);
        var cancelada = await Facturar(500m);
        Assert.True((await _can.CancelarDirectamenteAsync(cancelada.Id, "Error", "admin1", Rol.Administrador)).Ok);

        var r = (await _cie.ResumenAsync(_apertura1))!;
        Assert.Equal((900m, 3), (r.Efectivo, r.Facturas));
    }

    [Fact] // criterio 6: un único cierre para todo el negocio, no uno por cajero
    public async Task Las_facturas_del_administrador_y_del_cajero_suman_en_el_mismo_cierre()
    {
        await Facturar(100m, actor: "admin1", rol: Rol.Administrador);
        await Facturar(200m, actor: "cajero_hu43");
        Assert.Equal(300m, (await _cie.ResumenAsync(_apertura1))!.Efectivo);
    }

    [Fact] // criterio 5 y CL-36: solo las facturas de su apertura
    public async Task El_resumen_es_solo_de_su_apertura_y_una_apertura_inexistente_devuelve_null()
    {
        await Facturar(500m);
        await EnviarBien(_apertura1, "1500");
        var segunda = await Abrir("800");
        await Facturar(100m);
        Assert.Equal(500m, (await _cie.ResumenAsync(_apertura1))!.Efectivo);
        Assert.Equal(100m, (await _cie.ResumenAsync(segunda))!.Efectivo);
        Assert.Null(await _cie.ResumenAsync(9999));
    }

    // ---------- HU-44 conteo físico y diferencia ----------
    [Theory] // criterios 1 y 2 (QA CP-HU44-01): fondo 1000 + efectivo 500 = esperado 1500; la tarjeta de 300 no cuenta
    [InlineData("1500.00", 0, "RD$0.00")]
    [InlineData("1500.01", 0.01, "RD$0.01")]
    [InlineData("1499.99", -0.01, "-RD$0.01")]
    [InlineData("1600.00", 100, "RD$100.00")]
    [InlineData("1400.00", -100, "-RD$100.00")]
    public async Task La_diferencia_es_el_conteo_fisico_menos_el_efectivo_esperado(string conteo, double esperada, string texto)
    {
        await Facturar(500m); await Facturar(300m, MetodoPago.Tarjeta);
        var r = (await _cie.ResumenAsync(_apertura1))!;
        var diferencia = decimal.Parse(conteo, CultureInfo.InvariantCulture) - r.EfectivoEsperado;
        Assert.Equal((decimal)esperada, diferencia);
        Assert.Equal(texto, Dinero.FormatoDiferencia(diferencia));

        var enviado = await EnviarBien(_apertura1, conteo, diferencia == 0 ? null : "Explicación");
        Assert.Equal((decimal)esperada, enviado.Diferencia); // positiva = sobrante, negativa = faltante
    }

    [Theory] // criterio 3 (CL-21): con diferencia hace falta un comentario
    [InlineData("1500.01", "sobrante")]
    [InlineData("1499.99", "faltante")]
    public async Task Con_diferencia_distinta_de_cero_se_exige_un_comentario_antes_de_enviar(string conteo, string tipo)
    {
        await Facturar(500m);
        foreach (var vacio in new string?[] { null, "", "   " })
        {
            var r = await Enviar(_apertura1, conteo, vacio);
            Assert.False(r.Ok);
            Assert.Contains("escriba un comentario que la explique", r.Errores["Comentario"]);
            Assert.Contains(tipo, r.Errores["Comentario"]);
        }
        Assert.Equal(0, await _bd.Db.Cierres.CountAsync());
        Assert.Equal(EstadoApertura.Abierta, (await Apertura(_apertura1)).Estado); // la apertura sigue abierta
    }

    [Fact] // QA CP-HU44-03: con diferencia cero no se exige comentario
    public async Task Con_diferencia_cero_no_se_exige_comentario()
    {
        await Facturar(500m);
        var c = await EnviarBien(_apertura1, "1500.00");
        Assert.Equal((EstadoCierre.Pendiente, 0m, (string?)null), (c.Estado, c.Diferencia, c.Comentario));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("10.555")]
    [InlineData("10000000")]
    public async Task Un_conteo_fisico_invalido_se_rechaza(string conteo)
    {
        var r = await Enviar(_apertura1, conteo, "x");
        Assert.Equal(CierreService.MensajeConteo, r.Errores["ConteoFisico"]);
        Assert.Equal(0, await _bd.Db.Cierres.CountAsync());
    }

    [Fact]
    public async Task Un_conteo_en_cero_es_valido_y_el_comentario_no_puede_pasar_de_300_caracteres()
    {
        var sinFacturas = await EnviarBien(_apertura1, "0", "Caja vacía por completo"); // esperado = fondo 1000: faltante de 1000
        Assert.Equal(-1000m, sinFacturas.Diferencia);

        var otra = await Abrir("0");
        var r = await Enviar(otra, "0", new string('x', 301));
        Assert.True(r.Errores.ContainsKey("Comentario"));
    }

    // ---------- HU-45 enviar el cierre ----------
    [Fact] // criterio 2 (QA CP-HU45-02)
    public async Task El_cierre_enviado_queda_pendiente_con_sus_datos_y_llega_a_la_bandeja_del_administrador()
    {
        await Facturar(500m); await Facturar(300m, MetodoPago.Tarjeta);
        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(5));
        var c = await EnviarBien(_apertura1, "1450", "Faltan 50");

        Assert.Equal((EstadoCierre.Pendiente, "cajero1", _bd.Reloj.Ahora.UtcDateTime, _apertura1), (c.Estado, c.Cajero, c.FechaEnvioUtc, c.AperturaId));
        Assert.Equal((1000m, 500m, 300m, 0m, 800m, 1500m, 1450m, -50m, "Faltan 50"),
            (c.FondoInicial, c.TotalEfectivo, c.TotalTarjeta, c.TotalTransferencia, c.TotalGeneral, c.EfectivoEsperado, c.ConteoFisico, c.Diferencia, c.Comentario));
        Assert.Equal(EstadoApertura.CierreEnviado, (await Apertura(_apertura1)).Estado);

        var bandeja = Assert.Single(await _cie.PendientesAsync()); // con la fecha y el cajero que lo envió
        Assert.Equal(("cajero1", _bd.Reloj.Ahora.UtcDateTime, 800m, -50m, false), (bandeja.Cajero, bandeja.FechaEnvioUtc, bandeja.TotalGeneral, bandeja.Diferencia, bandeja.Atrasado));
        Assert.Equal(1, await _cie.ContarPendientesAsync());
    }

    [Fact] // criterio 1 (CL-13, QA CP-HU45-01)
    public async Task No_se_envia_el_cierre_si_hay_solicitudes_de_cancelacion_pendientes()
    {
        var f = await Facturar(500m);
        Assert.True((await _can.SolicitarAsync(f.Id, "ana", Rol.Cajero)).Ok);

        var r = await Enviar(_apertura1, "1500");
        Assert.Contains("solicitudes de cancelación pendientes", r.Errores["General"]);
        Assert.Equal(EstadoApertura.Abierta, (await Apertura(_apertura1)).Estado);
        Assert.Equal(0, await _bd.Db.Cierres.CountAsync());

        // el administrador la resuelve y entonces sí se puede enviar
        var s = await _bd.Db.SolicitudesCancelacion.AsNoTracking().SingleAsync();
        Assert.True((await _can.ResolverAsync(s.Id, aprobar: false, null, "admin1", Rol.Administrador)).Ok);
        Assert.True((await Enviar(_apertura1, "1500")).Ok);
    }

    [Fact] // criterio 3 (CL-16, QA CP-HU45-03)
    public async Task Desde_el_envio_se_permite_la_apertura_siguiente_y_las_facturas_nuevas_van_a_ella()
    {
        await Facturar(500m);
        Assert.False((await _caja.AbrirAsync("800", "cajero1", Rol.Cajero)).Ok); // antes de enviar no se puede (RF-137)

        var c = await EnviarBien(_apertura1, "1500");
        var segunda = await Abrir("800");
        var nueva = await Facturar(100m);

        Assert.Equal(segunda, nueva.AperturaId);
        var intacto = await Cierre(c.Id);
        Assert.Equal((500m, 500m), (intacto.TotalGeneral, intacto.TotalEfectivo)); // el cierre enviado no cambia sus totales
        Assert.Equal(500m, (await _cie.ResumenAsync(_apertura1))!.Efectivo);
    }

    [Theory] // criterio 4 (QA CP-HU45-04): hay cierres anteriores pendientes o rechazados
    [InlineData(false)]
    [InlineData(true)]
    public async Task Se_puede_enviar_aunque_haya_cierres_anteriores_pendientes_o_rechazados(bool anteriorRechazado)
    {
        await Facturar(500m);
        var primero = await EnviarBien(_apertura1, "1500");
        if (anteriorRechazado) Assert.True((await Rechazar(primero)).Ok);

        var segunda = await Abrir("800");
        await Facturar(100m);
        var segundo = await EnviarBien(segunda, "900");
        Assert.Equal(EstadoCierre.Pendiente, segundo.Estado);
        // con el anterior pendiente la bandeja tiene los dos; con el anterior rechazado, solo el nuevo
        Assert.Equal(anteriorRechazado ? 1 : 2, (await _cie.PendientesAsync()).Count);
    }

    [Fact] // criterio 5 (QA CP-HU45-05)
    public async Task El_envio_queda_en_la_bitacora_con_usuario_fecha_y_totales()
    {
        await Facturar(500m);
        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(3));
        var c = await EnviarBien(_apertura1, "1500");
        var a = await _bd.Db.AuditLogs.AsNoTracking().SingleAsync(x => x.Accion == "Cierre.Enviar");
        Assert.Equal(("Cierre", c.Id.ToString(), "cajero1", _bd.Reloj.Ahora.UtcDateTime, (string?)null), (a.Entidad, a.EntidadId, a.Usuario, a.FechaUtc, a.ValorAnterior));
        Assert.Contains("\"total\":500", a.ValorNuevo);
        Assert.Contains("\"efectivoEsperado\":1500", a.ValorNuevo);
    }

    [Fact]
    public async Task Un_cierre_ya_enviado_o_aprobado_no_se_envia_de_nuevo_y_el_lavador_no_puede_enviar()
    {
        var c = await EnviarBien(_apertura1, "1000");
        Assert.Contains("ya fue enviado", (await Enviar(_apertura1, "1000")).Errores["General"]);
        Assert.True((await Aprobar(c)).Ok);
        Assert.Contains("ya fue aprobado", (await Enviar(_apertura1, "1000")).Errores["General"]);

        var otra = await Abrir();
        Assert.Equal(CierreService.SinPermiso, (await Enviar(otra, "1000", rol: Rol.Lavador)).Errores["General"]);
        Assert.Equal("La apertura no existe.", (await Enviar(9999, "1000")).Errores["General"]);
        Assert.True((await Enviar(otra, "1000", rol: Rol.Administrador, actor: "admin1")).Ok); // el administrador tiene los permisos del cajero (RN-41)
    }

    // ---------- HU-46 corregir un cierre pendiente ----------
    private async Task<CierreCaja> CierrePendienteDeQa()
    {
        await Facturar(500m); // efectivo 500, fondo 1000 → esperado 1500
        return await EnviarBien(_apertura1, "1450", "Faltan 50");
    }

    [Theory] // criterio 2 (QA CP-HU46-02)
    [InlineData("950.00", "1450.00", "", 0)]
    [InlineData("1000.00", "1500.00", "", 0)]
    [InlineData("1000.00", "1480.00", "Faltan 20", -20)]
    public async Task La_diferencia_se_recalcula_al_guardar_la_correccion(string fondo, string conteo, string comentario, double diferencia)
    {
        var c = await CierrePendienteDeQa();
        var r = await _cie.CorregirAsync(c.Id, fondo, conteo, comentario, "cajero1", Rol.Cajero);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));

        var corregido = await Cierre(c.Id);
        Assert.Equal((decimal)diferencia, corregido.Diferencia);
        Assert.Equal(decimal.Parse(fondo, CultureInfo.InvariantCulture) + 500m, corregido.EfectivoEsperado);
    }

    [Fact] // criterio 1: solo se edita lo que ingresa el cajero; los totales no cambian
    public async Task La_correccion_no_toca_los_totales_y_corrige_tambien_el_fondo_de_la_apertura()
    {
        var c = await CierrePendienteDeQa();
        Assert.True((await _cie.CorregirAsync(c.Id, "950", "1450", null, "cajero1", Rol.Cajero)).Ok);

        var corregido = await Cierre(c.Id);
        Assert.Equal((500m, 0m, 0m, 500m, 950m), (corregido.TotalEfectivo, corregido.TotalTarjeta, corregido.TotalTransferencia, corregido.TotalGeneral, corregido.FondoInicial));
        Assert.Equal(950m, (await Apertura(_apertura1)).FondoInicial);
        Assert.Equal(EstadoCierre.Pendiente, corregido.Estado);
    }

    [Fact]
    public async Task La_correccion_con_diferencia_sin_comentario_se_rechaza_y_no_cambia_nada()
    {
        var c = await CierrePendienteDeQa();
        var r = await _cie.CorregirAsync(c.Id, "1000", "1480", "  ", "cajero1", Rol.Cajero);
        Assert.Contains("escriba un comentario", r.Errores["Comentario"]);
        Assert.Equal((1450m, "Faltan 50"), ((await Cierre(c.Id)).ConteoFisico, (await Cierre(c.Id)).Comentario));
        Assert.True((await _cie.CorregirAsync(c.Id, "x", "1450", null, "cajero1", Rol.Cajero)).Errores.ContainsKey("FondoInicial"));
        Assert.True((await _cie.CorregirAsync(c.Id, "1000", "x", null, "cajero1", Rol.Cajero)).Errores.ContainsKey("ConteoFisico"));
    }

    [Fact] // solo un cierre pendiente se puede corregir
    public async Task Solo_se_corrige_un_cierre_pendiente_y_el_lavador_no_puede()
    {
        var c = await CierrePendienteDeQa();
        Assert.Equal(CierreService.SinPermiso, (await _cie.CorregirAsync(c.Id, "1000", "1500", null, "luis", Rol.Lavador)).Errores["General"]);
        Assert.Equal("El cierre no existe.", (await _cie.CorregirAsync(9999, "1000", "1500", null, "cajero1", Rol.Cajero)).Errores["General"]);

        Assert.True((await Aprobar(c)).Ok);
        Assert.Contains("Solo se puede corregir un cierre pendiente", (await _cie.CorregirAsync(c.Id, "1000", "1500", null, "cajero1", Rol.Cajero)).Errores["General"]);
    }

    [Fact] // criterio 3 (QA CP-HU46-03)
    public async Task Las_facturas_de_un_cierre_pendiente_no_se_pueden_cancelar()
    {
        var f = await Facturar(500m);
        await EnviarBien(_apertura1, "1500");
        var r = await _can.CancelarDirectamenteAsync(f.Id, "Intento", "admin1", Rol.Administrador);
        Assert.Equal("La factura pertenece a un cierre de caja pendiente de aprobación y no se puede cancelar.", r.Errores["General"]);
    }

    [Fact] // criterio 4 (QA CP-HU46-04)
    public async Task La_correccion_queda_en_la_bitacora_con_valor_anterior_y_nuevo()
    {
        var c = await CierrePendienteDeQa();
        Assert.True((await _cie.CorregirAsync(c.Id, "1000", "1500", null, "cajero1", Rol.Cajero)).Ok);
        var a = await _bd.Db.AuditLogs.AsNoTracking().SingleAsync(x => x.Accion == "Cierre.Corregir");
        Assert.Equal(("Cierre", c.Id.ToString(), "cajero1"), (a.Entidad, a.EntidadId, a.Usuario));
        Assert.Contains("\"conteoFisico\":1450", a.ValorAnterior);
        Assert.Contains("\"conteoFisico\":1500", a.ValorNuevo);

        // sin cambios no se registra nada
        Assert.True((await _cie.CorregirAsync(c.Id, "1000", "1500", null, "cajero1", Rol.Cajero)).Ok);
        Assert.Equal(1, await _bd.Db.AuditLogs.CountAsync(x => x.Accion == "Cierre.Corregir"));
    }

    // ---------- HU-47 aprobar ----------
    [Fact] // criterio 1 (QA CP-HU47-01) y 6
    public async Task Un_cierre_aprobado_es_definitivo_sus_facturas_no_se_cancelan_y_queda_en_la_bitacora()
    {
        var f = await Facturar(500m);
        var c = await EnviarBien(_apertura1, "1500");
        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(4));
        Assert.True((await Aprobar(c)).Ok);

        var aprobado = await Cierre(c.Id);
        Assert.Equal((EstadoCierre.Aprobado, "admin1", _bd.Reloj.Ahora.UtcDateTime, false), (aprobado.Estado, aprobado.ResueltoPor, aprobado.FechaResolucionUtc, aprobado.FueAtrasadoAlAprobar));
        Assert.Equal(EstadoApertura.Cerrada, (await Apertura(_apertura1)).Estado);
        Assert.Equal("La factura pertenece a un cierre de caja ya aprobado y no se puede cancelar.",
            (await _can.CancelarDirectamenteAsync(f.Id, "Intento", "admin1", Rol.Administrador)).Errores["General"]);
        Assert.Contains("Este cierre ya fue resuelto", (await Aprobar(c)).Errores["General"]);

        var a = await _bd.Db.AuditLogs.AsNoTracking().SingleAsync(x => x.Accion == "Cierre.Aprobar");
        Assert.Equal(("Cierre", c.Id.ToString(), "admin1", _bd.Reloj.Ahora.UtcDateTime), (a.Entidad, a.EntidadId, a.Usuario, a.FechaUtc));
    }

    [Fact]
    public async Task Solo_el_administrador_aprueba_y_rechaza()
    {
        var c = await EnviarBien(_apertura1, "1000");
        Assert.Equal(CierreService.SoloAdministrador, (await _cie.AprobarAsync(c.Id, "ana", Rol.Cajero)).Errores["General"]);
        Assert.Equal(CierreService.SoloAdministrador, (await _cie.RechazarAsync(c.Id, null, "ana", Rol.Cajero)).Errores["General"]);
        Assert.Equal(CierreService.SoloAdministrador, (await _cie.AprobarAsync(c.Id, "luis", Rol.Lavador)).Errores["General"]);
        Assert.Equal(EstadoCierre.Pendiente, (await Cierre(c.Id)).Estado);
        Assert.Equal("El cierre no existe.", (await _cie.AprobarAsync(9999, "admin1", Rol.Administrador)).Errores["General"]);
    }

    [Theory] // criterio 2 (CL-39, QA CP-HU47-02)
    [InlineData(false, "pendiente de aprobación")]
    [InlineData(true, "rechazado")]
    public async Task No_se_aprueba_un_cierre_mientras_haya_uno_anterior_pendiente_o_rechazado_y_se_indica_cual(bool rechazarElPrimero, string texto)
    {
        var c1 = await EnviarBien(_apertura1, "1000");
        if (rechazarElPrimero) Assert.True((await Rechazar(c1)).Ok);
        var segunda = await Abrir("800");
        var c2 = await EnviarBien(segunda, "800");

        var r = await Aprobar(c2);
        Assert.False(r.Ok);
        Assert.Contains($"apertura n.º {_apertura1}", r.Errores["General"]); // indica cuál falta
        Assert.Contains(texto, r.Errores["General"]);
        Assert.Equal(EstadoCierre.Pendiente, (await Cierre(c2.Id)).Estado);
    }

    [Fact] // CL-15, RF-71 (QA CP-HU47-03): los cierres de varios turnos se aprueban el mismo día
    public async Task Los_cierres_de_varios_turnos_se_aprueban_el_mismo_dia_en_orden()
    {
        var c1 = await EnviarBien(_apertura1, "1000");
        var c2 = await EnviarBien(await Abrir("800"), "800");
        var c3 = await EnviarBien(await Abrir("500"), "500");

        Assert.False((await Aprobar(c2)).Ok); // sigue el orden
        foreach (var c in new[] { c1, c2, c3 })
        {
            Assert.True((await Aprobar(c)).Ok);
            Assert.Equal((EstadoCierre.Aprobado, false), ((await Cierre(c.Id)).Estado, (await Cierre(c.Id)).FueAtrasadoAlAprobar));
        }
    }

    // ---------- HU-90 cierres por turno ----------
    [Fact] // RF-178: el número es el orden dentro del día local de la apertura
    public async Task Cada_apertura_es_un_turno_numerado_dentro_de_su_dia()
    {
        await EnviarBien(_apertura1, "1000");
        var segunda = await Abrir(); await EnviarBien(segunda, "1000");
        _bd.Reloj.Avanzar(TimeSpan.FromDays(1));
        var tercera = await Abrir();

        var dia = VentasService.DiaLocal((await Apertura(_apertura1)).FechaUtc);
        var turnos = await Turnos.DeAsync(_bd.Db, [_apertura1, tercera]);
        Assert.Equal(new Turno(1, dia), turnos[_apertura1]);
        Assert.Equal(new Turno(2, dia), turnos[segunda]); // también trae los demás turnos de esos días
        Assert.Equal(new Turno(1, dia.AddDays(1)), turnos[tercera]);
        Assert.Equal($"Turno 2 · {dia:dd/MM/yyyy}", turnos[segunda].Etiqueta);
        Assert.Empty(await Turnos.DeAsync(_bd.Db, []));
    }

    [Fact] // CL-55: un turno que pasa de medianoche es del día en que abrió
    public async Task Un_turno_que_pasa_de_medianoche_es_del_dia_en_que_abrio()
    {
        var abierta = await Apertura(_apertura1);
        _bd.Reloj.Avanzar(TimeSpan.FromHours(24));
        await EnviarBien(_apertura1, "1000");
        var siguiente = await Abrir();
        var turnos = await Turnos.DeAsync(_bd.Db, [_apertura1, siguiente]);
        Assert.Equal(new Turno(1, VentasService.DiaLocal(abierta.FechaUtc)), turnos[_apertura1]);
        Assert.Equal(1, turnos[siguiente].Numero);
    }

    [Fact] // RF-179
    public async Task Los_cierres_se_agrupan_por_dia_con_total_faltantes_y_sobrantes()
    {
        await Facturar(500m);
        var c1 = await EnviarBien(_apertura1, "1480", "Faltan 20");
        var segunda = await Abrir("100");
        await Facturar(300m, MetodoPago.Tarjeta);
        var c2 = await EnviarBien(segunda, "150", "Sobran 50");
        Assert.True((await Rechazar(c2)).Ok);

        var dia = Assert.Single(await _cie.PorDiaAsync());
        Assert.Equal((500m, 20m, 0m, 2, 1), (dia.Total, dia.Faltantes, dia.Sobrantes, dia.Turnos, dia.SinCierre)); // el rechazado no suma
        Assert.Equal([c2.Id, c1.Id], dia.Cierres.Select(c => c.CierreId)); // pero se ve

        await EnviarBien(segunda, "150", "Sobran 50");
        _bd.Reloj.Avanzar(TimeSpan.FromDays(1));
        await EnviarBien(await Abrir("0"), "0");
        var dias = await _cie.PorDiaAsync();
        Assert.Equal(2, dias.Count);
        Assert.Equal((0m, 1, 0), (dias[0].Total, dias[0].Turnos, dias[0].SinCierre)); // el más reciente primero
        Assert.Equal((800m, 20m, 50m, 2, 0), (dias[1].Total, dias[1].Faltantes, dias[1].Sobrantes, dias[1].Turnos, dias[1].SinCierre));
        Assert.Equal(3, dias[1].Cierres.Count);
        Assert.Single(await _cie.PorDiaAsync(dias: 1));
    }

    [Fact] // RF-180: al abrir se dice qué turno sigue y cuánto se contó en el anterior
    public async Task La_caja_dice_que_turno_sigue_y_el_efectivo_contado_en_el_anterior()
    {
        await EnviarBien(_apertura1, "990", "Faltan 10");
        var s = await _caja.SiguienteAsync();
        Assert.Equal(2, s.Turno.Numero);
        Assert.Equal((1, 990m, "cajero1"), (s.Anterior!.Turno.Numero, s.Anterior.ConteoFisico, s.Anterior.Cajero));

        _bd.Reloj.Avanzar(TimeSpan.FromDays(1));
        s = await _caja.SiguienteAsync();
        Assert.Equal((1, 990m), (s.Turno.Numero, s.Anterior!.ConteoFisico));
    }

    [Fact]
    public async Task Sin_cierres_anteriores_el_siguiente_turno_no_tiene_referencia()
    {
        using var bd = new BaseDatos();
        var s = await new CajaService(bd.Db, bd.Reloj).SiguienteAsync();
        Assert.Equal((1, null), (s.Turno.Numero, s.Anterior));
    }

    [Theory] // RF-181: la coma de miles no convierte mil en uno
    [InlineData("1,000", 1000)]
    [InlineData("12,345.50", 12345.50)]
    [InlineData("1000,50", 1000.50)]
    public async Task El_conteo_con_coma_de_miles_se_lee_completo(string conteo, decimal esperado)
    {
        var c = await EnviarBien(_apertura1, conteo, "Prueba");
        Assert.Equal(esperado, c.ConteoFisico);
    }

    [Fact] // criterio 4 (CL-40, QA CP-HU47-04)
    public async Task Varios_cierres_atrasados_se_aprueban_el_mismo_dia_uno_por_uno_y_en_orden()
    {
        var c1 = await EnviarBien(_apertura1, "1000"); // se envía el día 0
        _bd.Reloj.Avanzar(TimeSpan.FromDays(1));
        var a2 = await Abrir("100"); var c2 = await EnviarBien(a2, "100"); // día 1
        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(5));
        var a3 = await Abrir("100"); var c3 = await EnviarBien(a3, "100"); // día 1
        _bd.Reloj.Avanzar(TimeSpan.FromDays(2)); // ahora: enviados hace ~3, 2 y 2 días

        Assert.All(await _cie.PendientesAsync(), p => Assert.True(p.Atrasado));
        Assert.Contains("apertura n.º " + _apertura1, (await Aprobar(c2)).Errores["General"]); // en orden: primero el 1
        Assert.True((await Aprobar(c1)).Ok);
        Assert.True((await Aprobar(c2)).Ok);
        Assert.True((await Aprobar(c3)).Ok);

        foreach (var c in new[] { c1, c2, c3 })
        {
            var aprobado = await Cierre(c.Id);
            Assert.Equal((EstadoCierre.Aprobado, true), (aprobado.Estado, aprobado.FueAtrasadoAlAprobar));
            Assert.Equal(_bd.Reloj.Ahora.UtcDateTime, aprobado.FechaResolucionUtc); // los tres con fecha de hoy
        }
    }

    [Fact] // los atrasados y el cierre de hoy se aprueban el mismo día
    public async Task Aprobar_atrasados_no_impide_aprobar_el_cierre_normal_del_dia()
    {
        var atrasado = await EnviarBien(_apertura1, "1000");
        _bd.Reloj.Avanzar(TimeSpan.FromDays(3));
        var a2 = await Abrir("100");
        var normal = await EnviarBien(a2, "100");

        Assert.True((await Aprobar(atrasado)).Ok);
        Assert.True((await Aprobar(normal)).Ok); // no atrasado
    }

    [Fact] // criterio 5 (QA CP-HU47-05): no hay aprobación masiva en el servicio
    public void No_existe_una_operacion_de_aprobacion_masiva()
    {
        var metodos = typeof(CierreService).GetMethods().Where(m => m.Name.Contains("Aprobar", StringComparison.OrdinalIgnoreCase)).ToList();
        var unico = Assert.Single(metodos);
        Assert.Equal(new[] { typeof(int), typeof(string), typeof(Rol) }, unico.GetParameters().Select(p => p.ParameterType)); // un solo cierre por llamada
    }

    // ---------- HU-48 rechazar y rehacer ----------
    [Fact] // criterios 1 y 4 (QA CP-HU48-01 y CP-HU48-04) y HU-40 criterio 2 (CL-10)
    public async Task Al_rechazar_las_facturas_quedan_libres_para_cancelarse_y_el_cierre_rechazado_se_conserva()
    {
        var f = await Facturar(500m);
        var c = await EnviarBien(_apertura1, "1500");
        Assert.False((await _can.CancelarDirectamenteAsync(f.Id, "Liberada", "admin1", Rol.Administrador)).Ok); // pendiente: bloqueada

        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(2));
        Assert.True((await Rechazar(c, "Falta revisar el conteo")).Ok);

        var rechazado = await Cierre(c.Id);
        Assert.Equal((EstadoCierre.Rechazado, "admin1", "Falta revisar el conteo", _bd.Reloj.Ahora.UtcDateTime), (rechazado.Estado, rechazado.ResueltoPor, rechazado.MotivoRechazo, rechazado.FechaResolucionUtc));
        Assert.Equal(EstadoApertura.CierreRechazado, (await Apertura(_apertura1)).Estado);
        Assert.True((await _can.CancelarDirectamenteAsync(f.Id, "Liberada", "admin1", Rol.Administrador)).Ok); // ahora sí
        Assert.Single(await _cie.CierresDeAperturaAsync(_apertura1)); // se conserva, consultable como Rechazado
        Assert.Single(await _bd.Db.AuditLogs.Where(a => a.Accion == "Cierre.Rechazar").ToListAsync());
    }

    [Fact] // criterio 2 (CL-18, QA CP-HU48-02): el mismo día
    public async Task El_cajero_rehace_el_cierre_de_la_misma_apertura_incluso_el_mismo_dia()
    {
        await Facturar(500m);
        var c1 = await EnviarBien(_apertura1, "1500");
        Assert.True((await Rechazar(c1)).Ok);

        var c2 = await EnviarBien(_apertura1, "1500");
        Assert.NotEqual(c1.Id, c2.Id);
        Assert.Equal((EstadoCierre.Pendiente, _apertura1, c1.PrimerEnvioUtc), (c2.Estado, c2.AperturaId, c2.PrimerEnvioUtc));
        Assert.Equal(EstadoApertura.CierreEnviado, (await Apertura(_apertura1)).Estado);
        Assert.Equal(2, (await _cie.CierresDeAperturaAsync(_apertura1)).Count);
    }

    [Fact] // criterio 3 (CL-36, QA CP-HU48-03)
    public async Task Las_facturas_de_la_apertura_siguiente_no_se_mezclan_con_el_cierre_rehecho()
    {
        await Facturar(500m);
        var c1 = await EnviarBien(_apertura1, "1500");
        var segunda = await Abrir("800");
        await Facturar(100m);
        Assert.True((await Rechazar(c1)).Ok);

        var rehecho = await EnviarBien(_apertura1, "1500");
        Assert.Equal((500m, 500m), (rehecho.TotalEfectivo, rehecho.TotalGeneral)); // sin los 100 de la apertura nueva
        Assert.Equal(EstadoApertura.Abierta, (await Apertura(segunda)).Estado);    // la nueva sigue abierta y se factura en ella
        var enLaNueva = await Facturar(50m);
        Assert.Equal(segunda, enLaNueva.AperturaId);
        Assert.True((await Enviar(segunda, "950")).Ok);                              // y se puede enviar su cierre
    }

    [Fact] // el cierre rehecho recalcula los totales (por ejemplo, tras cancelar una factura liberada)
    public async Task El_cierre_rehecho_recalcula_los_totales()
    {
        var f1 = await Facturar(500m);
        await Facturar(200m);
        var c1 = await EnviarBien(_apertura1, "1700");
        Assert.True((await Rechazar(c1)).Ok);
        Assert.True((await _can.CancelarDirectamenteAsync(f1.Id, "Error", "admin1", Rol.Administrador)).Ok);

        var rehecho = await EnviarBien(_apertura1, "1200");
        Assert.Equal((200m, 1200m, 0m), (rehecho.TotalEfectivo, rehecho.EfectivoEsperado, rehecho.Diferencia));
    }

    [Fact]
    public async Task Al_rechazar_el_motivo_es_opcional_pero_no_puede_pasar_de_300_y_un_cierre_resuelto_no_se_rechaza()
    {
        var c = await EnviarBien(_apertura1, "1000");
        Assert.True((await _cie.RechazarAsync(c.Id, new string('x', 301), "admin1", Rol.Administrador)).Errores.ContainsKey("Motivo"));
        Assert.True((await Rechazar(c, null)).Ok);
        Assert.Contains("ya fue resuelto", (await Rechazar(c)).Errores["General"]);
    }

    // ---------- HU-49 atrasados ----------
    [Theory] // QA CP-HU49-01
    [InlineData(23 * 60 + 59, false)]
    [InlineData(24 * 60, false)]
    [InlineData(24 * 60 + 1, true)]
    public async Task Un_cierre_es_atrasado_si_pasaron_mas_de_24_horas_desde_su_envio(int minutos, bool atrasado)
    {
        await EnviarBien(_apertura1, "1000");
        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(minutos));
        Assert.Equal(atrasado, Assert.Single(await _cie.PendientesAsync()).Atrasado);
        Assert.Equal(atrasado, Assert.Single(await _cie.RecientesAsync()).Atrasado);
        Assert.Equal(atrasado, CierreService.EsAtrasado(_bd.Reloj.Ahora.UtcDateTime - TimeSpan.FromMinutes(minutos), _bd.Reloj.Ahora.UtcDateTime));
    }

    [Fact] // QA CP-HU49-02: se rechazó y se reenvió, cuenta desde el primer envío
    public async Task Si_se_rechazo_y_reenvio_el_atraso_cuenta_desde_el_primer_envio()
    {
        var c1 = await EnviarBien(_apertura1, "1000");
        _bd.Reloj.Avanzar(TimeSpan.FromHours(29));
        Assert.True((await Rechazar(c1)).Ok);
        _bd.Reloj.Avanzar(TimeSpan.FromHours(1)); // primer envío hace 30 h
        await EnviarBien(_apertura1, "1000");
        _bd.Reloj.Avanzar(TimeSpan.FromHours(0)); // el reenvío fue hace instantes, pero el atraso es del primer envío

        var p = Assert.Single(await _cie.PendientesAsync());
        Assert.True(p.Atrasado);
        Assert.Equal(c1.PrimerEnvioUtc, (await _cie.CierresDeAperturaAsync(_apertura1)).First().PrimerEnvioUtc);
    }

    [Fact] // los aprobados y rechazados no figuran como atrasados
    public async Task Solo_los_cierres_pendientes_pueden_figurar_como_atrasados()
    {
        var c = await EnviarBien(_apertura1, "1000");
        _bd.Reloj.Avanzar(TimeSpan.FromDays(3));
        Assert.True((await Aprobar(c)).Ok);
        Assert.Empty(await _cie.PendientesAsync());
        Assert.False(Assert.Single(await _cie.RecientesAsync()).Atrasado);
    }

    // ---------- HU-50 advertir días sin cierre ----------
    [Fact] // QA CP-HU50-01
    public async Task Al_abrir_el_modulo_se_advierten_los_dias_o_aperturas_pendientes()
    {
        _bd.Reloj.Avanzar(TimeSpan.FromDays(2)); // la apertura vigente se abrió hace 2 días
        var advertencias = await _cie.AdvertenciasAsync();
        var a = Assert.Single(advertencias);
        Assert.Contains($"apertura n.º {_apertura1}", a);
        Assert.Contains("2 días", a);
        Assert.Contains("todos esos días", a);
    }

    [Fact] // QA CP-HU50-02
    public async Task Sin_dias_anteriores_pendientes_no_hay_advertencia()
    {
        Assert.Empty(await _cie.AdvertenciasAsync()); // abierta hoy, sin otros cierres
        var c = await EnviarBien(_apertura1, "1000");
        Assert.True((await Aprobar(c)).Ok);
        await Abrir();
        Assert.Empty(await _cie.AdvertenciasAsync()); // todos los cierres anteriores aprobados
    }

    [Fact] // CL-17: cierres de aperturas anteriores sin aprobar
    public async Task Los_cierres_anteriores_pendientes_o_rechazados_tambien_se_advierten()
    {
        var c1 = await EnviarBien(_apertura1, "1000");
        var segunda = await Abrir();
        var c2 = await EnviarBien(segunda, "1000");
        var tercera = await Abrir();
        Assert.True((await Rechazar(c1)).Ok);

        // Los turnos de hoy no son «de días anteriores»: el enviado solo espera, y el rechazado se avisa aparte (RF-182).
        Assert.Empty(await _cie.AdvertenciasAsync());
        Assert.Contains($"apertura n.º {_apertura1}", Assert.Single(await _cie.PorRehacerHoyAsync()));

        _bd.Reloj.Avanzar(TimeSpan.FromDays(1));
        Assert.Empty(await _cie.PorRehacerHoyAsync());
        var advertencias = await _cie.AdvertenciasAsync();
        Assert.Equal(3, advertencias.Count);
        Assert.Contains(advertencias, a => a.Contains($"apertura n.º {_apertura1}") && a.Contains("rechazado"));
        Assert.Contains(advertencias, a => a.Contains($"apertura n.º {segunda}") && a.Contains("pendiente de aprobación"));
        Assert.Contains(advertencias, a => a.Contains($"apertura n.º {tercera}") && a.Contains("1 día")); // la vigente es de ayer
        Assert.Equal(EstadoCierre.Pendiente, (await Cierre(c2.Id)).Estado);
    }

    [Fact] // criterio 2: el cierre de la apertura incluye las facturas de todos esos días (QA CP-HU50-03)
    public async Task El_cierre_incluye_las_facturas_de_todos_los_dias_de_la_apertura()
    {
        await Facturar(100m);
        _bd.Reloj.Avanzar(TimeSpan.FromDays(1)); await Facturar(100m);
        _bd.Reloj.Avanzar(TimeSpan.FromDays(1)); await Facturar(100m);
        Assert.Equal(300m, (await _cie.ResumenAsync(_apertura1))!.Efectivo);
        var c = await EnviarBien(_apertura1, "1300");
        Assert.Equal((300m, 0m), (c.TotalEfectivo, c.Diferencia));
    }

    // ---------- Integridad en la base ----------
    [Fact]
    public async Task La_base_impide_dos_cierres_pendientes_o_dos_aprobados_de_la_misma_apertura()
    {
        var c = await EnviarBien(_apertura1, "1000");
        CierreCaja Copia(EstadoCierre e) => new()
        {
            AperturaId = _apertura1, Cajero = "x", FechaEnvioUtc = _bd.Reloj.Ahora.UtcDateTime, PrimerEnvioUtc = _bd.Reloj.Ahora.UtcDateTime, Estado = e,
        };

        _bd.Db.ChangeTracker.Clear();
        _bd.Db.Cierres.Add(Copia(EstadoCierre.Pendiente));
        await Assert.ThrowsAsync<DbUpdateException>(() => _bd.Db.SaveChangesAsync()); // ya hay uno pendiente

        Assert.True((await Aprobar(c)).Ok);
        _bd.Db.ChangeTracker.Clear();
        _bd.Db.Cierres.Add(Copia(EstadoCierre.Aprobado));
        await Assert.ThrowsAsync<DbUpdateException>(() => _bd.Db.SaveChangesAsync()); // ya hay uno aprobado

        _bd.Db.ChangeTracker.Clear();
        _bd.Db.Cierres.Add(Copia(EstadoCierre.Rechazado)); // los rechazados sí pueden ser varios
        _bd.Db.Cierres.Add(Copia(EstadoCierre.Rechazado));
        await _bd.Db.SaveChangesAsync();
    }

    [Fact]
    public async Task El_panel_usa_los_totales_del_cierre_activo_y_los_calculados_si_no_hay_ninguno()
    {
        await Facturar(500m);
        var antes = (await _cie.PanelAsync(_apertura1, esAdmin: false))!;
        Assert.Equal((null, true, 500m), (antes.Activo, antes.PuedeEnviar, antes.Efectivo));

        await EnviarBien(_apertura1, "1500");
        var despues = (await _cie.PanelAsync(_apertura1, esAdmin: true))!;
        Assert.Equal((EstadoCierre.Pendiente, false, true, 1500m), (despues.Activo!.Estado, despues.PuedeEnviar, despues.EsAdmin, despues.EfectivoEsperado));
        Assert.Null(await _cie.PanelAsync(9999, false));
    }
}
