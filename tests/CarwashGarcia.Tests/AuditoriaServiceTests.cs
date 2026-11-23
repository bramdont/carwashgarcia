using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;

namespace CarwashGarcia.Tests;

/// <summary>EP-11, HU-70 (SCRUM-259): consultar la bitácora de auditoría con filtros.</summary>
public class AuditoriaServiceTests : IDisposable
{
    private readonly BaseDatos _t = new();
    private readonly AuditoriaService _s;
    private static readonly DateTime Base = new(2026, 3, 10, 15, 0, 0, DateTimeKind.Utc);

    public AuditoriaServiceTests()
    {
        _s = new AuditoriaService(_t.Db);
        _t.Db.AuditLogs.RemoveRange(_t.Db.AuditLogs); // parte de una bitácora vacía (las semillas no deberían escribir, pero por si acaso)
        _t.Db.AuditLogs.AddRange(
            AuditLog.Nuevo(Base.AddDays(-2), "admin", "Usuario.Crear", "Usuario", "2", null, """{"nombre":"Ana"}"""),
            AuditLog.Nuevo(Base.AddDays(-1), "Admin.Dos", "Producto.CambiarPrecio", "Producto", "7", """{"precio":100}""", """{"precio":120}"""),
            AuditLog.Nuevo(Base, "cajero1", "Caja.Abrir", "AperturaCaja", "1", null, """{"fondo":1000}"""),
            AuditLog.Nuevo(Base.AddHours(1), "cajero1", "Factura.SolicitarCancelacion", "Factura", "3", null, null));
        _t.Db.SaveChanges();
    }

    public void Dispose() => _t.Dispose();

    private static DateOnly DiaLocal(DateTime utc) => DateOnly.FromDateTime(utc.ToLocalTime());

    private async Task<PaginaBitacora> Consultar(FiltroBitacora f, int pagina = 1)
    {
        var (r, p) = await _s.ConsultarAsync(f, pagina, Rol.Administrador);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return p;
    }

    [Theory] // criterio 1
    [InlineData(Rol.Cajero)]
    [InlineData(Rol.Lavador)]
    public async Task Solo_el_administrador_consulta_la_bitacora(Rol rol)
    {
        var (r, p) = await _s.ConsultarAsync(new FiltroBitacora(), 1, rol);
        Assert.False(r.Ok);
        Assert.Equal(AuditoriaService.SoloAdministrador, r.Errores["General"]);
        Assert.Empty(p.Registros);
    }

    [Fact]
    public async Task Sin_filtros_lista_todo_del_mas_reciente_al_mas_antiguo()
    {
        var p = await Consultar(new FiltroBitacora());
        Assert.Equal(4, p.TotalRegistros);
        Assert.Equal(["Factura.SolicitarCancelacion", "Caja.Abrir", "Producto.CambiarPrecio", "Usuario.Crear"], p.Registros.Select(a => a.Accion));
    }

    [Fact] // criterio 2: fecha
    public async Task Filtra_por_rango_de_fechas_incluyendo_ambos_dias()
    {
        var dia = DiaLocal(Base.AddDays(-1));
        var p = await Consultar(new FiltroBitacora(Desde: dia, Hasta: dia));
        Assert.Equal(["Producto.CambiarPrecio"], p.Registros.Select(a => a.Accion));

        var desde = await Consultar(new FiltroBitacora(Desde: DiaLocal(Base.AddDays(-1))));
        Assert.DoesNotContain(desde.Registros, a => a.Accion == "Usuario.Crear");
    }

    [Fact]
    public async Task Rechaza_un_rango_con_la_fecha_inicial_posterior_a_la_final()
    {
        var (r, _) = await _s.ConsultarAsync(new FiltroBitacora(Desde: new DateOnly(2026, 3, 10), Hasta: new DateOnly(2026, 3, 9)), 1, Rol.Administrador);
        Assert.Equal(AuditoriaService.RangoInvalido, r.Errores["General"]);
    }

    [Fact] // criterio 2: usuario (parcial y sin distinguir mayúsculas)
    public async Task Filtra_por_usuario_por_coincidencia_parcial()
    {
        var p = await Consultar(new FiltroBitacora(Usuario: "  ADMIN "));
        Assert.Equal(["Admin.Dos", "admin"], p.Registros.Select(a => a.Usuario));
    }

    [Fact] // criterio 2: acción y entidad
    public async Task Filtra_por_accion_y_por_entidad()
    {
        Assert.Equal(["Caja.Abrir"], (await Consultar(new FiltroBitacora(Accion: "Caja.Abrir"))).Registros.Select(a => a.Accion));
        Assert.Equal(["7"], (await Consultar(new FiltroBitacora(Entidad: "Producto"))).Registros.Select(a => a.EntidadId));
        Assert.Empty((await Consultar(new FiltroBitacora(Usuario: "cajero1", Entidad: "Usuario"))).Registros);
    }

    [Fact]
    public async Task Pagina_de_50_en_50_y_ajusta_una_pagina_fuera_de_rango()
    {
        for (var i = 0; i < 60; i++)
            _t.Db.AuditLogs.Add(AuditLog.Nuevo(Base.AddMinutes(-i), "lote", "Prueba.Lote", "Prueba", i.ToString(), null, null));
        _t.Db.SaveChanges();

        var p1 = await Consultar(new FiltroBitacora(Usuario: "lote"));
        Assert.Equal(60, p1.TotalRegistros);
        Assert.Equal(2, p1.TotalPaginas);
        Assert.Equal(AuditoriaService.TamanoPagina, p1.Registros.Count);
        Assert.True(p1.HaySiguiente);

        var p2 = await Consultar(new FiltroBitacora(Usuario: "lote"), pagina: 99);
        Assert.Equal(2, p2.Pagina);
        Assert.Equal(10, p2.Registros.Count);
        Assert.False(p2.HaySiguiente);
    }

    [Fact]
    public async Task Ofrece_las_acciones_y_entidades_registradas_para_los_filtros()
    {
        var (acciones, entidades) = await _s.OpcionesAsync();
        Assert.Equal(["Caja.Abrir", "Factura.SolicitarCancelacion", "Producto.CambiarPrecio", "Usuario.Crear"], acciones);
        Assert.Equal(["AperturaCaja", "Factura", "Producto", "Usuario"], entidades);
    }

    [Fact] // criterio 3: el servicio de consulta no expone ninguna operación de escritura
    public void El_servicio_de_la_bitacora_es_de_solo_lectura()
    {
        var publicos = typeof(AuditoriaService).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly)
            .Select(m => m.Name).OrderBy(n => n);
        Assert.Equal(["ConsultarAsync", "OpcionesAsync"], publicos);
    }
}
