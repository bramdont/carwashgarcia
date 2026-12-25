using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>
/// EP-08 Solicitudes y notificaciones: la bandeja del administrador (HU-51), el indicador de pendientes (HU-52) y el estado de
/// las solicitudes y cierres de cada usuario (HU-53). Los nombres siguen los casos de prueba de Jira (CP-HU51-01 …).
/// </summary>
public class SolicitudesServiceTests : IDisposable
{
    private const string Admin = "admin1";
    private const int Sencillo = 1, Carro = 2;

    private readonly BaseDatos _bd = new();
    private readonly CajaService _caja;
    private readonly FacturaService _fac;
    private readonly CancelacionService _can;
    private readonly CierreService _cie;
    private readonly SolicitudesService _sol;
    private readonly Usuario _lavador;

    public SolicitudesServiceTests()
    {
        _bd.Reloj.Ahora = new DateTimeOffset(2026, 3, 16, 15, 30, 0, TimeSpan.Zero);
        _caja = new CajaService(_bd.Db, _bd.Reloj);
        _fac = new FacturaService(_bd.Db, _bd.Reloj);
        _can = new CancelacionService(_bd.Db, _bd.Reloj);
        _cie = new CierreService(_bd.Db, _bd.Reloj);
        _sol = new SolicitudesService(_bd.Db);
        _lavador = _bd.AgregarUsuario("luis", "Secreta123", Rol.Lavador);
        Ok(_bd.Catalogo.RegistrarAsync(CampoDinero.Tarifa, Sencillo, Carro, "100", Admin, Rol.Administrador).GetAwaiter().GetResult());
        Ok(_bd.Catalogo.RegistrarAsync(CampoDinero.ValorPago, Sencillo, Carro, "40", Admin, Rol.Administrador).GetAwaiter().GetResult());
    }

    public void Dispose() => _bd.Dispose();

    private static void Ok(Resultado r) => Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));

    private async Task<int> AbrirCaja(string cajero = "cajero1")
    {
        Ok(await _caja.AbrirAsync("1000.00", cajero, Rol.Cajero));
        return await _bd.Db.Aperturas.MaxAsync(a => a.Id);
    }

    private async Task<int> Facturar(string cliente = "Cliente", string cajero = "cajero1")
    {
        var b = new BorradorFactura(_bd.ClienteRegistrado(cliente), false, MetodoPago.Efectivo, null,
            [new LavadaFila { LavadoId = Sencillo, VehiculoId = Carro, LavadorId = _lavador.Id, Placa = "A123456" }], []);
        var (r, id) = await _fac.GenerarAsync(b, cajero, "Cajero", Rol.Cajero);
        Ok(r);
        return id!.Value;
    }

    private async Task<int> SolicitarCancelacion(string cajero = "cajero1", string cliente = "Cliente")
    {
        var f = await Facturar(cliente, cajero);
        Ok(await _can.SolicitarAsync(f, cajero, Rol.Cajero));
        return f;
    }

    private async Task<int> SolicitudDe(int facturaId) =>
        await _bd.Db.SolicitudesCancelacion.Where(s => s.FacturaId == facturaId).Select(s => s.Id).SingleAsync();

    private async Task<int> EnviarCierre(int apertura, string cajero = "cajero1")
    {
        Ok(await _cie.EnviarAsync(apertura, "1000.00", "Conteo de prueba", cajero, Rol.Cajero)); // con comentario por si hay diferencia
        return await _bd.Db.Cierres.Where(c => c.AperturaId == apertura).MaxAsync(c => c.Id);
    }

    // ---------- HU-51 Bandeja del administrador ----------

    [Fact] // CP-HU51-01
    public async Task CP_HU51_01_la_bandeja_lista_las_cancelaciones_con_fecha_solicitante_y_detalle()
    {
        await AbrirCaja();
        var f = await SolicitarCancelacion("cajero_hu51", "Bandeja HU51");

        var s = Assert.Single(await _can.PendientesAsync());
        Assert.Equal(f, s.FacturaId);
        Assert.Equal("Bandeja HU51", s.Cliente);
        Assert.Equal(100m, s.Total);
        Assert.Equal("cajero_hu51", s.Solicitante);
        Assert.Equal(_bd.Reloj.Ahora.UtcDateTime, s.FechaUtc);
    }

    [Fact] // CP-HU51-02
    public async Task CP_HU51_02_la_bandeja_lista_tambien_los_cierres_pendientes()
    {
        var apertura = await AbrirCaja();
        await Facturar();
        await EnviarCierre(apertura);

        var c = Assert.Single(await _cie.PendientesAsync());
        Assert.Equal(apertura, c.AperturaId);
        Assert.Equal("cajero1", c.Cajero);
        Assert.Equal(_bd.Reloj.Ahora.UtcDateTime, c.FechaEnvioUtc);
        Assert.Equal(100m, c.TotalGeneral);
    }

    [Fact] // CP-HU51-03
    public async Task CP_HU51_03_al_aprobar_o_rechazar_cada_elemento_sale_de_la_bandeja()
    {
        var apertura = await AbrirCaja();
        var aprobar = await SolicitarCancelacion();
        var rechazar = await SolicitarCancelacion();
        Assert.Equal(2, (await _can.PendientesAsync()).Count);

        Ok(await _can.ResolverAsync(await SolicitudDe(aprobar), aprobar: true, "Cobro duplicado", Admin, Rol.Administrador));
        Ok(await _can.ResolverAsync(await SolicitudDe(rechazar), aprobar: false, null, Admin, Rol.Administrador));
        Assert.Empty(await _can.PendientesAsync());

        var c1 = await EnviarCierre(apertura);
        Ok(await _cie.RechazarAsync(c1, "Volver a contar", Admin, Rol.Administrador));
        Assert.Empty(await _cie.PendientesAsync());
        var c2 = await EnviarCierre(apertura);
        Ok(await _cie.AprobarAsync(c2, Admin, Rol.Administrador));
        Assert.Empty(await _cie.PendientesAsync());

        Assert.Equal(new PendientesAdministrador(0, 0), await _sol.PendientesAsync());
    }

    [Fact] // CP-HU51-04
    public async Task CP_HU51_04_un_cierre_enviado_hace_30_horas_sale_marcado_como_atrasado()
    {
        var apertura = await AbrirCaja();
        await EnviarCierre(apertura);
        Assert.False(Assert.Single(await _cie.PendientesAsync()).Atrasado);

        _bd.Reloj.Avanzar(TimeSpan.FromHours(30));

        Assert.True(Assert.Single(await _cie.PendientesAsync()).Atrasado);
    }

    // ---------- HU-52 Indicador ----------

    [Theory] // CP-HU52-01
    [InlineData(0, null)]
    [InlineData(1, "1 solicitud de cancelación espera su decisión.")]
    [InlineData(2, "2 solicitudes de cancelación esperan su decisión.")]
    public void CP_HU52_01_texto_del_indicador_de_cancelaciones(int pendientes, string? texto) =>
        Assert.Equal(texto, SolicitudesService.TextoCancelaciones(pendientes));

    [Theory] // CP-HU52-04, texto de los cierres
    [InlineData(0, null)]
    [InlineData(1, "1 cierre de caja espera su decisión.")]
    [InlineData(3, "3 cierres de caja esperan su decisión.")]
    public void CP_HU52_04_texto_del_indicador_de_cierres(int pendientes, string? texto) =>
        Assert.Equal(texto, SolicitudesService.TextoCierres(pendientes));

    [Fact] // CP-HU52-02
    public async Task CP_HU52_02_el_conteo_sube_al_llegar_una_solicitud_y_baja_al_resolverla()
    {
        await AbrirCaja();
        await SolicitarCancelacion("cajero_hu52");
        Assert.Equal(1, (await _sol.PendientesAsync()).Cancelaciones);

        var otra = await SolicitarCancelacion("cajero_hu52");
        Assert.Equal(2, (await _sol.PendientesAsync()).Cancelaciones);

        Ok(await _can.ResolverAsync(await SolicitudDe(otra), aprobar: false, null, Admin, Rol.Administrador));
        Assert.Equal(1, (await _sol.PendientesAsync()).Cancelaciones);
    }

    [Fact] // CP-HU52-04
    public async Task CP_HU52_04_el_total_cuenta_cancelaciones_y_cierres()
    {
        await EnviarCierre(await AbrirCaja()); // un cierre pendiente…
        await AbrirCaja();
        await SolicitarCancelacion(); // …y una cancelación pendiente en la apertura siguiente

        var p = await _sol.PendientesAsync();

        Assert.Equal(new PendientesAdministrador(1, 1), p);
        Assert.Equal(2, p.Total);
    }

    // ---------- HU-53 Mis solicitudes y cierres ----------

    [Fact] // CP-HU53-01
    public async Task CP_HU53_01_lista_cada_solicitud_y_cierre_con_su_estado_y_fecha_de_resolucion()
    {
        // Cancelaciones aprobada y rechazada, y cierres rechazado y aprobado de la primera apertura.
        var apertura = await AbrirCaja();
        var aprobada = await SolicitarCancelacion();
        var rechazada = await SolicitarCancelacion();
        _bd.Reloj.Avanzar(TimeSpan.FromMinutes(10));
        var resuelto = _bd.Reloj.Ahora.UtcDateTime;
        Ok(await _can.ResolverAsync(await SolicitudDe(aprobada), aprobar: true, "Cobro duplicado", Admin, Rol.Administrador));
        Ok(await _can.ResolverAsync(await SolicitudDe(rechazada), aprobar: false, null, Admin, Rol.Administrador));
        Ok(await _cie.RechazarAsync(await EnviarCierre(apertura), null, Admin, Rol.Administrador));
        Ok(await _cie.AprobarAsync(await EnviarCierre(apertura), Admin, Rol.Administrador));
        // Un cierre pendiente de la segunda apertura y una cancelación pendiente en la tercera.
        var segunda = await AbrirCaja();
        await EnviarCierre(segunda);
        await AbrirCaja();
        var pendiente = await SolicitarCancelacion();

        var mias = await _sol.MiasAsync("cajero1");

        Assert.Equal(6, mias.Count);
        MiSolicitud Cancelacion(int f) => mias.Single(m => m.Tipo == TipoSolicitud.Cancelacion && m.Id == f);
        Assert.Equal(EstadoMiSolicitud.Pendiente, Cancelacion(pendiente).Estado);
        Assert.Null(Cancelacion(pendiente).FechaResolucionUtc);
        Assert.Equal(EstadoMiSolicitud.Aprobada, Cancelacion(aprobada).Estado);
        Assert.Equal(resuelto, Cancelacion(aprobada).FechaResolucionUtc);
        Assert.Equal(Admin, Cancelacion(aprobada).ResueltoPor);
        Assert.Equal(EstadoMiSolicitud.Rechazada, Cancelacion(rechazada).Estado);
        Assert.Equal(resuelto, Cancelacion(rechazada).FechaResolucionUtc);

        var cierres = mias.Where(m => m.Tipo == TipoSolicitud.Cierre).ToList();
        Assert.Equal(3, cierres.Count);
        Assert.Single(cierres, c => c.Estado == EstadoMiSolicitud.Rechazada && c.Id == apertura && c.FechaResolucionUtc == resuelto);
        Assert.Single(cierres, c => c.Estado == EstadoMiSolicitud.Aprobada && c.Id == apertura && c.FechaResolucionUtc == resuelto);
        Assert.Single(cierres, c => c.Estado == EstadoMiSolicitud.Pendiente && c.Id == segunda && c.FechaResolucionUtc is null);
        Assert.Equal($"Factura {(await _fac.ObtenerAsync(pendiente))!.NumeroFormato}", Cancelacion(pendiente).Referencia);
        Assert.Equal($"{(await Turnos.DeAsync(_bd.Db, [segunda]))[segunda].Etiqueta} (apertura n.º {segunda})", cierres.Single(c => c.Estado == EstadoMiSolicitud.Pendiente).Referencia);
    }

    [Fact] // CP-HU53-01: las más recientes primero
    public async Task CP_HU53_01_ordena_de_la_mas_reciente_a_la_mas_antigua()
    {
        await AbrirCaja();
        var vieja = await SolicitarCancelacion();
        _bd.Reloj.Avanzar(TimeSpan.FromHours(1));
        var nueva = await SolicitarCancelacion();

        var mias = await _sol.MiasAsync("cajero1");

        Assert.Equal([nueva, vieja], mias.Select(m => m.Id));
    }

    [Fact] // CP-HU53-02
    public async Task CP_HU53_02_en_las_rechazadas_se_ve_el_motivo_si_existe()
    {
        var apertura = await AbrirCaja();
        var conMotivo = await SolicitarCancelacion();
        var sinMotivo = await SolicitarCancelacion();
        Ok(await _can.ResolverAsync(await SolicitudDe(conMotivo), aprobar: false, "La factura es válida", Admin, Rol.Administrador));
        Ok(await _can.ResolverAsync(await SolicitudDe(sinMotivo), aprobar: false, "   ", Admin, Rol.Administrador));
        var cierre = await EnviarCierre(apertura);
        Ok(await _cie.RechazarAsync(cierre, "Falta contar monedas", Admin, Rol.Administrador));

        var mias = await _sol.MiasAsync("cajero1");

        Assert.Equal("La factura es válida", mias.Single(m => m.Id == conMotivo && m.Tipo == TipoSolicitud.Cancelacion).Motivo);
        Assert.Null(mias.Single(m => m.Id == sinMotivo && m.Tipo == TipoSolicitud.Cancelacion).Motivo);
        Assert.Equal("Falta contar monedas", mias.Single(m => m.Tipo == TipoSolicitud.Cierre).Motivo);
    }

    [Fact] // CP-HU53-03 (decisión: cada usuario ve solo lo suyo, también el administrador)
    public async Task CP_HU53_03_cada_usuario_solo_ve_sus_propias_solicitudes_y_cierres()
    {
        await EnviarCierre(await AbrirCaja("cajero2"), "cajero2");
        await AbrirCaja("cajero1");
        await SolicitarCancelacion("cajero1");
        await SolicitarCancelacion("cajero2");

        var mias = await _sol.MiasAsync("cajero1");
        var deOtro = await _sol.MiasAsync("cajero2");

        Assert.Single(mias);
        Assert.All(mias, m => Assert.Equal(TipoSolicitud.Cancelacion, m.Tipo));
        Assert.Equal(2, deOtro.Count);
        Assert.Empty(await _sol.MiasAsync(Admin));
    }
}
