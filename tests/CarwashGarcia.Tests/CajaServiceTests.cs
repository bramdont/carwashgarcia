using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>EP-04: apertura de caja sobre la base real (SQLite en memoria).</summary>
public class CajaServiceTests : IDisposable
{
    private readonly BaseDatos _bd = new();
    private readonly CajaService _caja;
    public CajaServiceTests() => _caja = new CajaService(_bd.Db, _bd.Reloj);
    public void Dispose() => _bd.Dispose();

    // ---------- HU-24 criterio 1 ----------
    [Theory]
    [InlineData(Rol.Cajero)]
    [InlineData(Rol.Administrador)]
    public async Task Cajero_y_administrador_abren_la_caja_con_fecha_hora_usuario_y_fondo(Rol rol)
    {
        var r = await _caja.AbrirAsync("1500.50", "ana", rol);
        Assert.True(r.Ok);
        var a = await _bd.Db.Aperturas.AsNoTracking().SingleAsync();
        Assert.Equal(("ana", 1500.50m, EstadoApertura.Abierta), (a.Usuario, a.FondoInicial, a.Estado));
        Assert.Equal(_bd.Reloj.Ahora.UtcDateTime, a.FechaUtc);
    }

    [Fact]
    public async Task El_lavador_no_puede_abrir_la_caja()
    {
        var r = await _caja.AbrirAsync("100", "lavador1", Rol.Lavador);
        Assert.Equal(CajaService.SinPermiso, r.Errores["General"]);
        Assert.Equal(0, await _bd.Db.Aperturas.CountAsync());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0.00")]
    [InlineData("250")]
    [InlineData("250,75")]
    [InlineData(" 99.99 ")]
    public async Task El_fondo_acepta_cero_y_montos_con_hasta_dos_decimales(string fondo)
    {
        Assert.True((await _caja.AbrirAsync(fondo, "ana", Rol.Cajero)).Ok);
        Assert.Single(await _bd.Db.Aperturas.ToListAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("10.555")]
    [InlineData("10000000")]
    public async Task Un_fondo_invalido_no_abre_la_caja_ni_deja_rastro(string? fondo)
    {
        var r = await _caja.AbrirAsync(fondo, "ana", Rol.Cajero);
        Assert.False(r.Ok);
        Assert.Equal(CajaService.MensajeFondo, r.Errores["Fondo"]);
        Assert.Equal(0, await _bd.Db.Aperturas.CountAsync());
        Assert.Equal(0, await _bd.Db.AuditLogs.CountAsync(x => x.Accion == "Caja.Abrir"));
    }

    // ---------- HU-24 criterio 2 (CL-35) ----------
    [Fact]
    public async Task Si_ya_hay_una_apertura_abierta_se_rechaza_abrir_otra()
    {
        await _caja.AbrirAsync("100", "ana", Rol.Cajero);
        var r = await _caja.AbrirAsync("500", "admin1", Rol.Administrador);
        Assert.False(r.Ok);
        Assert.Contains("Ya hay una caja abierta por ana", r.Errores["General"]);
        var unica = await _bd.Db.Aperturas.AsNoTracking().SingleAsync();
        Assert.Equal(100m, unica.FondoInicial); // la original no se toca
        Assert.Equal(1, await _bd.Db.AuditLogs.CountAsync(x => x.Accion == "Caja.Abrir"));
    }

    [Fact]
    public async Task La_base_impide_dos_aperturas_abiertas_aunque_se_salte_el_servicio()
    {
        _bd.Db.Aperturas.Add(new AperturaCaja { FechaUtc = _bd.Reloj.Ahora.UtcDateTime, Usuario = "a", FondoInicial = 1 });
        await _bd.Db.SaveChangesAsync();
        _bd.Db.Aperturas.Add(new AperturaCaja { FechaUtc = _bd.Reloj.Ahora.UtcDateTime, Usuario = "b", FondoInicial = 2 });
        await Assert.ThrowsAsync<DbUpdateException>(() => _bd.Db.SaveChangesAsync());
    }

    // ---------- HU-24 criterio 3 ----------
    [Theory]
    [InlineData(EstadoApertura.CierreEnviado)]
    [InlineData(EstadoApertura.Cerrada)]
    public async Task La_apertura_siguiente_se_permite_cuando_la_actual_ya_envio_su_cierre(EstadoApertura estado)
    {
        await _caja.AbrirAsync("100", "ana", Rol.Cajero);
        // El envío del cierre lo hará EP-07; aquí se simula el cambio de estado.
        (await _bd.Db.Aperturas.SingleAsync()).Estado = estado;
        await _bd.Db.SaveChangesAsync();

        _bd.Reloj.Avanzar(TimeSpan.FromHours(3));
        Assert.True((await _caja.AbrirAsync("200", "luis", Rol.Cajero)).Ok);

        var aperturas = await _bd.Db.Aperturas.AsNoTracking().OrderBy(a => a.Id).ToListAsync();
        Assert.Equal([estado, EstadoApertura.Abierta], aperturas.Select(a => a.Estado));
        Assert.Equal("luis", (await _caja.VigenteAsync())!.Usuario);
    }

    // ---------- HU-24 criterio 4 ----------
    [Fact]
    public async Task La_apertura_queda_en_la_bitacora()
    {
        await _caja.AbrirAsync("750", "ana", Rol.Cajero);
        var id = (await _bd.Db.Aperturas.SingleAsync()).Id;
        var a = await _bd.Db.AuditLogs.AsNoTracking().SingleAsync(x => x.Accion == "Caja.Abrir");
        Assert.Equal(("Caja", id.ToString(), "ana", null), (a.Entidad, a.EntidadId, a.Usuario, a.ValorAnterior));
        Assert.Contains("\"fondoInicial\":750", a.ValorNuevo);
        Assert.Equal(_bd.Reloj.Ahora.UtcDateTime, a.FechaUtc);
    }

    // ---------- HU-25: punto de enlace para facturación ----------
    [Fact] // criterio 1 (CL-19)
    public async Task Sin_caja_abierta_facturar_recibe_el_aviso_de_abrirla()
    {
        Assert.Null(await _caja.VigenteAsync());
        var (apertura, aviso) = await _caja.AperturaParaFacturarAsync();
        Assert.Null(apertura);
        Assert.Equal(CajaService.CajaCerrada, aviso);
        Assert.Contains("Abra la caja", aviso);
    }

    [Fact] // criterios 2 y 3: toda factura va a la apertura vigente, la misma para cajero y administrador
    public async Task Con_caja_abierta_facturar_recibe_la_apertura_vigente()
    {
        await _caja.AbrirAsync("100", "ana", Rol.Cajero);
        var id = (await _bd.Db.Aperturas.SingleAsync()).Id;

        var (apertura, aviso) = await _caja.AperturaParaFacturarAsync();
        Assert.Equal(id, apertura!.Id);
        Assert.Null(aviso);
        Assert.Equal(id, (await _caja.AperturaParaFacturarAsync()).Apertura!.Id); // otra consulta (p. ej. del administrador): la misma
    }

    [Fact]
    public async Task Una_apertura_con_cierre_enviado_ya_no_es_la_vigente_para_facturar()
    {
        await _caja.AbrirAsync("100", "ana", Rol.Cajero);
        (await _bd.Db.Aperturas.SingleAsync()).Estado = EstadoApertura.CierreEnviado;
        await _bd.Db.SaveChangesAsync();
        Assert.Equal(CajaService.CajaCerrada, (await _caja.AperturaParaFacturarAsync()).Aviso);
    }
}
