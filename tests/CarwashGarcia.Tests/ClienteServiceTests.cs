using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>HU-104: registro de clientes.</summary>
public class ClienteServiceTests : IDisposable
{
    private readonly BaseDatos _bd = new();
    private readonly ClienteService _cli;

    public ClienteServiceTests() => _cli = new ClienteService(_bd.Db, _bd.Reloj);
    public void Dispose() => _bd.Dispose();

    private async Task<int> Registrar(string nombre, string telefono = "809-555-0101", string? documento = null, Rol rol = Rol.Cajero, bool otra = false)
    {
        var g = await _cli.RegistrarAsync(nombre, telefono, documento, "cajero1", rol, otra);
        Assert.True(g.Resultado.Ok, string.Join(" | ", g.Resultado.Errores.Values));
        return g.Id!.Value;
    }

    [Theory]
    [InlineData(Rol.Administrador)] [InlineData(Rol.Cajero)] [InlineData(Rol.Lavador)]
    public async Task Quien_factura_registra_clientes_y_queda_en_la_bitacora(Rol rol)
    {
        var id = await Registrar("  Ana   Pérez ", "(809) 555 0101", "001-1234567-8", rol);
        var c = (await _cli.ObtenerAsync(id))!;
        Assert.Equal(("Ana Pérez", "809-555-0101", "00112345678", true, "cajero1"), (c.Nombre, c.Telefono, c.Documento, c.Activo, c.RegistradoPor));
        Assert.Equal(_bd.Reloj.Ahora.UtcDateTime, c.FechaUtc);
        var a = await _bd.Db.AuditLogs.SingleAsync(x => x.Entidad == "Cliente");
        Assert.Equal(("Cliente.Registrar", id.ToString(), "cajero1"), (a.Accion, a.EntidadId, a.Usuario));
    }

    [Theory]
    [InlineData("", "809-555-0101", null, "Nombre")]
    [InlineData("   ", "809-555-0101", null, "Nombre")]
    [InlineData("cliente GENERAL", "809-555-0101", null, "Nombre")]
    [InlineData("Ana", "", null, "Telefono")]
    [InlineData("Ana", "555-0101", null, "Telefono")]
    [InlineData("Ana", "809-555-0101 ext 2", null, "Telefono")]
    [InlineData("Ana", "809-555-0101", "123", "Documento")]
    [InlineData("Ana", "809-555-0101", "A0112345678", "Documento")]
    public async Task Los_datos_invalidos_se_rechazan_en_su_campo(string nombre, string telefono, string? documento, string campo)
    {
        var g = await _cli.RegistrarAsync(nombre, telefono, documento, "cajero1", Rol.Cajero);
        Assert.Equal([campo], g.Resultado.Errores.Keys);
        Assert.Equal(0, await _bd.Db.Clientes.CountAsync());
    }

    [Fact]
    public async Task El_nombre_admite_100_caracteres_y_no_101()
    {
        await Registrar(new string('a', 100));
        Assert.True((await _cli.RegistrarAsync(new string('b', 101), "809-555-0102", null, "cajero1", Rol.Cajero)).Resultado.Errores.ContainsKey("Nombre"));
    }

    [Fact] // CL-75: dos fichas de la misma persona repartirían lo que debe
    public async Task El_mismo_nombre_con_el_mismo_telefono_no_se_registra_dos_veces()
    {
        var id = await Registrar("Juan Pérez");
        foreach (var confirmado in new[] { false, true }) // ni confirmando
        {
            var g = await _cli.RegistrarAsync("juan  perez", "8095550101", null, "cajero1", Rol.Cajero, confirmado);
            Assert.Contains("ya está registrado", g.Resultado.Errores["Telefono"]);
            Assert.Equal(id, g.Repetido!.Id);
        }
        Assert.Equal(1, await _bd.Db.Clientes.CountAsync());
    }

    [Fact] // CL-75
    public async Task Otro_nombre_con_un_telefono_ya_registrado_pide_confirmar()
    {
        var id = await Registrar("Juan Pérez");
        var g = await _cli.RegistrarAsync("Rosa Díaz", "809-555-0101", null, "cajero1", Rol.Cajero);
        Assert.Equal([ClienteService.TelefonoRepetido], g.Resultado.Errores.Keys);
        Assert.Equal(id, g.Repetido!.Id);
        await Registrar("Rosa Díaz", otra: true);
        Assert.Equal(2, await _bd.Db.Clientes.CountAsync());
    }

    [Fact] // dos personas con el mismo nombre se distinguen por el teléfono
    public async Task El_mismo_nombre_con_otro_telefono_es_otro_cliente()
    {
        await Registrar("Juan Pérez", "809-555-0101");
        await Registrar("Juan Pérez", "829-555-0102");
        Assert.Equal(["809-555-0101", "829-555-0102"], (await _cli.OpcionesAsync(Rol.Cajero)).Select(c => c.Telefono));
    }

    [Fact]
    public async Task La_cedula_o_el_rnc_no_se_repiten_y_varios_clientes_pueden_no_tenerlo()
    {
        await Registrar("Taller Uno", "809-555-0101", "1-01-00000-1");
        await Registrar("Sin Documento", "809-555-0102");
        await Registrar("Tampoco", "809-555-0103");
        var g = await _cli.RegistrarAsync("Taller Dos", "809-555-0104", "101000001", "cajero1", Rol.Cajero, true);
        Assert.Contains("Taller Uno", g.Resultado.Errores["Documento"]);
    }

    [Fact]
    public async Task Editan_el_cajero_y_el_administrador_pero_no_el_lavador()
    {
        var id = await Registrar("Ana");
        Assert.False((await _cli.EditarAsync(id, "Otra", "809-555-0101", null, "lavador1", Rol.Lavador)).Resultado.Ok);
        Assert.True((await _cli.EditarAsync(id, "Ana María", "809-555-0109", "00112345678", "cajero1", Rol.Cajero)).Resultado.Ok);
        var c = (await _cli.ObtenerAsync(id))!;
        Assert.Equal(("Ana María", "809-555-0109", "00112345678"), (c.Nombre, c.Telefono, c.Documento));
        Assert.Equal(1, await _bd.Db.AuditLogs.CountAsync(a => a.Accion == "Cliente.Modificar"));

        Assert.True((await _cli.EditarAsync(id, "Ana María", "809-555-0109", "001-1234567-8", "admin1", Rol.Administrador)).Resultado.Ok);
        Assert.Equal(1, await _bd.Db.AuditLogs.CountAsync(a => a.Accion == "Cliente.Modificar")); // sin cambios no hay registro
        Assert.False((await _cli.EditarAsync(9999, "X", "809-555-0101", null, "admin1", Rol.Administrador)).Resultado.Ok);
    }

    [Fact] // corregir el nombre de quien comparte teléfono vuelve a preguntar, pero guardar su cédula no
    public async Task Al_editar_a_quien_comparte_telefono_solo_se_pregunta_si_cambia_el_nombre_o_el_telefono()
    {
        await Registrar("Juan Pérez");
        var rosa = await Registrar("Rosa Díaz", otra: true);
        Assert.True((await _cli.EditarAsync(rosa, "Rosa Díaz", "809-555-0101", "00112345678", "cajero1", Rol.Cajero)).Resultado.Ok);
        Assert.True((await _cli.EditarAsync(rosa, "Rosa D.", "809-555-0101", null, "cajero1", Rol.Cajero)).Resultado.Errores.ContainsKey(ClienteService.TelefonoRepetido));
        Assert.True((await _cli.EditarAsync(rosa, "Juan Perez", "809-555-0101", null, "cajero1", Rol.Cajero, true)).Resultado.Errores.ContainsKey("Telefono"));
    }

    [Fact]
    public async Task Solo_el_administrador_da_de_baja_y_reactiva_y_la_baja_sale_de_la_lista_de_Facturar()
    {
        var id = await Registrar("Ana");
        Assert.False((await _cli.CambiarEstadoAsync(id, false, "cajero1", Rol.Cajero)).Ok);
        Assert.True((await _cli.CambiarEstadoAsync(id, false, "admin1", Rol.Administrador)).Ok);
        Assert.Empty(await _cli.OpcionesAsync(Rol.Cajero));
        Assert.Empty(await _cli.ListarAsync());
        Assert.Single(await _cli.ListarAsync(conBajas: true));
        Assert.Contains("dado de baja", (await _cli.RegistrarAsync("Ana", "809-555-0101", null, "cajero1", Rol.Cajero)).Resultado.Errores["Telefono"]);

        Assert.True((await _cli.CambiarEstadoAsync(id, true, "admin1", Rol.Administrador)).Ok);
        Assert.Single(await _cli.OpcionesAsync(Rol.Cajero));
        Assert.Equal(["Cliente.DarDeBaja", "Cliente.Reactivar"], await _bd.Db.AuditLogs.Where(a => a.Usuario == "admin1").OrderBy(a => a.Id).Select(a => a.Accion).ToListAsync());
    }

    [Fact] // RN-62
    public async Task El_lavador_ve_solo_el_final_del_telefono()
    {
        await Registrar("Ana", "809-555-0134");
        Assert.Equal("termina en 0134", (await _cli.OpcionesAsync(Rol.Lavador)).Single().Telefono);
    }

    [Fact]
    public async Task Un_cliente_no_se_borra()
    {
        var id = await Registrar("Ana");
        _bd.Db.Clientes.Remove(await _bd.Db.Clientes.SingleAsync(c => c.Id == id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _bd.Db.SaveChangesAsync());
    }

    [Theory]
    [InlineData("00112345678", "001-1234567-8")] [InlineData("101000001", "1-01-00000-1")] [InlineData(null, "")]
    public void El_documento_se_muestra_con_guiones(string? guardado, string visto) => Assert.Equal(visto, Contacto.Documento(guardado));
}
