using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>HU-08 (SCRUM-187): expiración por inactividad; HU-07 (SCRUM-186): menú por rol.</summary>
public class SesionTests : IDisposable
{
    private readonly BaseDatos _t = new();
    public void Dispose() => _t.Dispose();

    [Fact] // criterios 1, 2, 3 y 4: valores iniciales 30 / 15 / sin expiración, leídos de la base
    public async Task Los_minutos_de_inactividad_salen_de_la_tabla_de_configuracion()
    {
        Assert.Equal(30, await _t.Cfg.MinutosInactividadAsync(Rol.Administrador));
        Assert.Equal(15, await _t.Cfg.MinutosInactividadAsync(Rol.Lavador));
        Assert.Null(await _t.Cfg.MinutosInactividadAsync(Rol.Cajero));

        await _t.Db.Configuraciones.Where(c => c.Clave == ConfiguracionService.SesionLavadorMinutos)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Valor, "5"));
        Assert.Equal(5, await _t.Cfg.MinutosInactividadAsync(Rol.Lavador));
    }

    [Fact]
    public async Task Un_parametro_faltante_es_un_error_explicito_y_no_un_valor_escondido_en_el_codigo()
    {
        _t.Db.Configuraciones.RemoveRange(_t.Db.Configuraciones);
        await _t.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => _t.Cfg.MinutosInactividadAsync(Rol.Administrador));
    }

    [Theory]
    [InlineData(29, 30, false)]
    [InlineData(31, 30, true)]
    [InlineData(14, 15, false)]
    [InlineData(16, 15, true)]
    [InlineData(60 * 24 * 7, null, false)] // cajero: nunca expira por inactividad
    public void Expirada_compara_la_inactividad_con_el_limite_del_rol(int minutosInactivo, int? limite, bool esperado)
    {
        var ahora = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal(esperado, SesionPolicy.Expirada(ahora.AddMinutes(-minutosInactivo), ahora, limite));
    }

    [Fact] // HU-07 criterios 2, 3 y 4
    public void El_menu_depende_del_rol()
    {
        var admin = Menu.Para(Rol.Administrador).Select(i => i.Pagina).ToList();
        var cajero = Menu.Para(Rol.Cajero).Select(i => i.Pagina).ToList();
        var lavador = Menu.Para(Rol.Lavador).Select(i => i.Pagina).ToList();

        Assert.Contains("/Usuarios/Index", admin);
        Assert.Contains("/Portal/Cajero", admin);          // el administrador ve las opciones del cajero
        Assert.DoesNotContain("/Portal/Lavador", admin);   // pero no las del lavador

        Assert.Contains("/Auditoria/Index", admin);        // HU-70: la bitácora es solo del administrador

        Assert.Contains("/Portal/Cajero", cajero);
        Assert.DoesNotContain("/Usuarios/Index", cajero);
        Assert.DoesNotContain("/Auditoria/Index", cajero);
        Assert.DoesNotContain("/Portal/Lavador", cajero);

        Assert.Equal(["/Portal/Lavador", "/Facturar/Index", "/Facturas/Index"], lavador); // HU-89: su información, facturar y sus facturas
        Assert.Equal("Mis facturas", Menu.Para(Rol.Lavador).Last().Texto);
        Assert.Single(cajero, "/Facturas/Index");
        Assert.DoesNotContain(Menu.Para(Rol.Administrador), i => i.Texto == "Mis facturas");
    }
}
