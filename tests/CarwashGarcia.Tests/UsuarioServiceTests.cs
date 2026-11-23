using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>HU-02 a HU-06 (SCRUM-181 a SCRUM-185): gestión de cuentas.</summary>
public class UsuarioServiceTests : IDisposable
{
    private readonly BaseDatos _t = new();
    public void Dispose() => _t.Dispose();

    private Task<Usuario> Cargar(string usuario) => _t.Db.Usuarios.AsNoTracking().SingleAsync(u => u.NombreUsuario == usuario);
    private Task<List<AuditLog>> Bitacora(string accion) => _t.Db.AuditLogs.Where(a => a.Accion == accion).ToListAsync();

    // ---------- HU-02 Crear ----------
    [Theory]
    [InlineData(Rol.Administrador)]
    [InlineData(Rol.Cajero)]
    [InlineData(Rol.Lavador)]
    public async Task Crear_guarda_cuenta_activa_con_un_rol_hash_y_bitacora(Rol rol)
    {
        var r = await _t.Usuarios.CrearAsync("  Ana López ", "Ana.Lopez", "Secreta123", rol, "admin");
        Assert.True(r.Ok);
        var u = await Cargar("ana.lopez"); // usuario normalizado
        Assert.Equal("Ana López", u.Nombre);
        Assert.Equal(rol, u.Rol);
        Assert.True(u.Activo);
        Assert.DoesNotContain("Secreta123", u.PasswordHash);
        Assert.Equal(ResultadoLogin.Ok, (await _t.Auth.AutenticarAsync("ana.lopez", "Secreta123")).Resultado);

        var log = Assert.Single(await Bitacora("Usuario.Crear"));
        Assert.Equal("admin", log.Usuario);
        Assert.Equal(u.Id.ToString(), log.EntidadId);
        Assert.DoesNotContain("Secreta123", log.ValorNuevo);
    }

    [Fact] // CL-33
    public async Task Crear_rechaza_un_usuario_duplicado_sin_distinguir_mayusculas()
    {
        _t.AgregarUsuario("ana", "Secreta123", Rol.Cajero);
        var r = await _t.Usuarios.CrearAsync("Otra Ana", "ANA", "Secreta123", Rol.Lavador, "admin");
        Assert.False(r.Ok);
        Assert.Contains("NombreUsuario", r.Errores.Keys);
        Assert.Equal(1, await _t.Db.Usuarios.CountAsync());
        Assert.Empty(await Bitacora("Usuario.Crear"));
    }

    [Theory]
    [InlineData("", "ana", "Secreta123", Rol.Cajero, "Nombre")]
    [InlineData("   ", "ana", "Secreta123", Rol.Cajero, "Nombre")]
    [InlineData("Ana", "", "Secreta123", Rol.Cajero, "NombreUsuario")]
    [InlineData("Ana", "a b", "Secreta123", Rol.Cajero, "NombreUsuario")]
    [InlineData("Ana", "ab", "Secreta123", Rol.Cajero, "NombreUsuario")]
    [InlineData("Ana", "ana", "", Rol.Cajero, "Contrasena")]
    [InlineData("Ana", "ana", "corta", Rol.Cajero, "Contrasena")]
    [InlineData("Ana", "ana", "Secreta123", null, "Rol")]
    [InlineData("Ana", "ana", "Secreta123", (Rol)99, "Rol")]
    public async Task Crear_valida_los_campos_obligatorios(string nombre, string usuario, string contrasena, Rol? rol, string campoConError)
    {
        var r = await _t.Usuarios.CrearAsync(nombre, usuario, contrasena, rol, "admin");
        Assert.Contains(campoConError, r.Errores.Keys);
        Assert.Equal(0, await _t.Db.Usuarios.CountAsync());
    }

    // ---------- HU-03 Editar ----------
    [Fact]
    public async Task Editar_cambia_nombre_usuario_y_rol_y_registra_valor_anterior_y_nuevo()
    {
        var u = _t.AgregarUsuario("ana", "Secreta123", Rol.Cajero, nombre: "Ana");
        var r = await _t.Usuarios.EditarAsync(u.Id, "Ana María", "ana.maria", Rol.Lavador, "admin");
        Assert.True(r.Ok);
        var editado = await Cargar("ana.maria");
        Assert.Equal(("Ana María", Rol.Lavador), (editado.Nombre, editado.Rol));
        Assert.Equal(u.PasswordHash, editado.PasswordHash);

        var log = Assert.Single(await Bitacora("Usuario.Editar"));
        Assert.Contains("\"usuario\":\"ana\"", log.ValorAnterior);
        Assert.Contains("\"rol\":\"Cajero\"", log.ValorAnterior);
        Assert.Contains("\"usuario\":\"ana.maria\"", log.ValorNuevo);
        Assert.Contains("\"rol\":\"Lavador\"", log.ValorNuevo);
    }

    [Fact]
    public async Task Editar_valida_que_el_nuevo_usuario_siga_siendo_unico_pero_permite_conservar_el_propio()
    {
        var ana = _t.AgregarUsuario("ana", "Secreta123", Rol.Cajero);
        _t.AgregarUsuario("beto", "Secreta123", Rol.Cajero);
        var duplicado = await _t.Usuarios.EditarAsync(ana.Id, "Ana", "BETO", Rol.Cajero, "admin");
        Assert.Contains("NombreUsuario", duplicado.Errores.Keys);
        Assert.True((await _t.Usuarios.EditarAsync(ana.Id, "Ana Nueva", "ana", Rol.Cajero, "admin")).Ok);
    }

    [Fact]
    public async Task Editar_sin_cambios_no_genera_bitacora_y_una_cuenta_inexistente_da_error()
    {
        var u = _t.AgregarUsuario("ana", "Secreta123", Rol.Cajero, nombre: "Ana");
        Assert.True((await _t.Usuarios.EditarAsync(u.Id, "Ana", "ana", Rol.Cajero, "admin")).Ok);
        Assert.Empty(await Bitacora("Usuario.Editar"));
        Assert.Contains("General", (await _t.Usuarios.EditarAsync(999, "X", "xxx", Rol.Cajero, "admin")).Errores.Keys);
    }

    [Fact]
    public async Task Editar_no_permite_quitar_el_rol_al_unico_administrador_activo()
    {
        var admin = _t.AgregarUsuario("admin", "Secreta123", Rol.Administrador);
        var r = await _t.Usuarios.EditarAsync(admin.Id, "Admin", "admin", Rol.Cajero, "admin");
        Assert.Contains("Rol", r.Errores.Keys);
        _t.AgregarUsuario("admin2", "Secreta123", Rol.Administrador);
        Assert.True((await _t.Usuarios.EditarAsync(admin.Id, "Admin", "admin", Rol.Cajero, "admin")).Ok);
    }

    // ---------- HU-04 Restablecer contraseña ----------
    [Fact]
    public async Task Restablecer_asigna_la_nueva_contrasena_con_hash_y_no_la_guarda_en_bitacora()
    {
        var u = _t.AgregarUsuario("ana", "Vieja12345", Rol.Cajero);
        var r = await _t.Usuarios.RestablecerContrasenaAsync(u.Id, "Nueva12345", "admin");
        Assert.True(r.Ok);
        Assert.Equal(ResultadoLogin.CredencialesInvalidas, (await _t.Auth.AutenticarAsync("ana", "Vieja12345")).Resultado);
        Assert.Equal(ResultadoLogin.Ok, (await _t.Auth.AutenticarAsync("ana", "Nueva12345")).Resultado);
        Assert.DoesNotContain("Nueva12345", (await Cargar("ana")).PasswordHash);

        var log = Assert.Single(await Bitacora("Usuario.RestablecerContrasena"));
        Assert.Null(log.ValorAnterior);
        Assert.Null(log.ValorNuevo);
    }

    [Theory]
    [InlineData("")]
    [InlineData("corta")]
    public async Task Restablecer_rechaza_contrasenas_vacias_o_cortas(string nueva)
    {
        var u = _t.AgregarUsuario("ana", "Vieja12345", Rol.Cajero);
        Assert.Contains("Contrasena", (await _t.Usuarios.RestablecerContrasenaAsync(u.Id, nueva, "admin")).Errores.Keys);
        Assert.Equal(ResultadoLogin.Ok, (await _t.Auth.AutenticarAsync("ana", "Vieja12345")).Resultado);
    }

    [Fact]
    public async Task Restablecer_devuelve_el_acceso_a_una_cuenta_bloqueada()
    {
        var u = _t.AgregarUsuario("ana", "Vieja12345", Rol.Cajero);
        for (var i = 0; i < 10; i++) await _t.Auth.AutenticarAsync("ana", "mala");
        await _t.Usuarios.RestablecerContrasenaAsync(u.Id, "Nueva12345", "admin");
        Assert.Equal(ResultadoLogin.Ok, (await _t.Auth.AutenticarAsync("ana", "Nueva12345")).Resultado);
    }

    // ---------- HU-05 Borrado lógico ----------
    [Fact]
    public async Task Desactivar_no_borra_la_fila_impide_el_login_y_queda_en_bitacora()
    {
        var u = _t.AgregarUsuario("ana", "Secreta123", Rol.Cajero);
        Assert.True((await _t.Usuarios.DesactivarAsync(u.Id, actorId: 999, "admin")).Ok);
        Assert.False((await Cargar("ana")).Activo); // la fila sigue existiendo
        Assert.Equal(ResultadoLogin.CredencialesInvalidas, (await _t.Auth.AutenticarAsync("ana", "Secreta123")).Resultado);
        Assert.Single(await Bitacora("Usuario.Desactivar"));
    }

    [Fact] // CL-27
    public async Task Un_lavador_inactivo_deja_de_aparecer_entre_los_lavadores_activos()
    {
        var l = _t.AgregarUsuario("luis", "Secreta123", Rol.Lavador);
        _t.AgregarUsuario("caro", "Secreta123", Rol.Cajero);
        Assert.Equal(["luis"], await _t.Usuarios.LavadoresActivos().Select(x => x.NombreUsuario).ToListAsync());
        await _t.Usuarios.DesactivarAsync(l.Id, 999, "admin");
        Assert.Empty(await _t.Usuarios.LavadoresActivos().ToListAsync());
    }

    [Fact]
    public async Task Desactivar_no_deja_desactivar_la_propia_cuenta_ni_al_unico_administrador_ni_dos_veces()
    {
        var admin = _t.AgregarUsuario("admin", "Secreta123", Rol.Administrador);
        Assert.Contains("General", (await _t.Usuarios.DesactivarAsync(admin.Id, actorId: admin.Id, "admin")).Errores.Keys);
        Assert.Contains("General", (await _t.Usuarios.DesactivarAsync(admin.Id, actorId: 999, "otro")).Errores.Keys); // único admin activo
        var u = _t.AgregarUsuario("ana", "Secreta123", Rol.Cajero);
        Assert.True((await _t.Usuarios.DesactivarAsync(u.Id, admin.Id, "admin")).Ok);
        Assert.False((await _t.Usuarios.DesactivarAsync(u.Id, admin.Id, "admin")).Ok);
        Assert.True((await Cargar("admin")).Activo);
    }

    // ---------- HU-06 Reactivar ----------
    [Fact]
    public async Task Reactivar_devuelve_el_acceso_y_el_lavador_vuelve_a_aparecer()
    {
        var l = _t.AgregarUsuario("luis", "Secreta123", Rol.Lavador, activo: false);
        Assert.Empty(await _t.Usuarios.LavadoresActivos().ToListAsync());
        Assert.True((await _t.Usuarios.ReactivarAsync(l.Id, "admin")).Ok);
        Assert.Equal(ResultadoLogin.Ok, (await _t.Auth.AutenticarAsync("luis", "Secreta123")).Resultado);
        Assert.Single(await _t.Usuarios.LavadoresActivos().ToListAsync());
        Assert.Single(await Bitacora("Usuario.Reactivar"));
        Assert.False((await _t.Usuarios.ReactivarAsync(l.Id, "admin")).Ok); // ya estaba activa
    }

    // ---------- Listado ----------
    [Fact]
    public async Task Listar_filtra_por_estado_y_busqueda_y_devuelve_lista_vacia_sin_resultados()
    {
        _t.AgregarUsuario("ana", "Secreta123", Rol.Cajero, nombre: "Ana Pérez");
        _t.AgregarUsuario("beto", "Secreta123", Rol.Lavador, activo: false, nombre: "Beto Ruiz");
        Assert.Equal(2, (await _t.Usuarios.ListarAsync()).Count);
        Assert.Equal(["ana"], (await _t.Usuarios.ListarAsync(estado: FiltroEstado.Activos)).Select(u => u.NombreUsuario));
        Assert.Equal(["beto"], (await _t.Usuarios.ListarAsync(estado: FiltroEstado.Inactivos)).Select(u => u.NombreUsuario));
        Assert.Equal(["beto"], (await _t.Usuarios.ListarAsync("RUIZ")).Select(u => u.NombreUsuario));
        Assert.Empty(await _t.Usuarios.ListarAsync("zzz"));
    }
}
