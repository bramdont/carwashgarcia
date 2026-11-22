using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>HU-01 (SCRUM-180): iniciar sesión.</summary>
public class AuthServiceTests : IDisposable
{
    private readonly BaseDatos _t = new();
    public void Dispose() => _t.Dispose();

    [Fact] // criterio 1
    public async Task Credenciales_correctas_devuelven_el_usuario_con_su_rol()
    {
        _t.AgregarUsuario("ana", "Secreta123", Rol.Cajero);
        var r = await _t.Auth.AutenticarAsync("ana", "Secreta123");
        Assert.Equal(ResultadoLogin.Ok, r.Resultado);
        Assert.Equal(Rol.Cajero, r.Usuario!.Rol);
    }

    [Fact]
    public async Task El_nombre_de_usuario_no_distingue_mayusculas()
    {
        _t.AgregarUsuario("ana", "Secreta123", Rol.Cajero);
        Assert.Equal(ResultadoLogin.Ok, (await _t.Auth.AutenticarAsync("  ANA ", "Secreta123")).Resultado);
    }

    [Theory] // criterio 2: mismo resultado (mensaje genérico) para contraseña mala, usuario inexistente y campos vacíos
    [InlineData("ana", "mala")]
    [InlineData("noexiste", "Secreta123")]
    [InlineData("", "")]
    [InlineData(null, null)]
    public async Task Credenciales_incorrectas_dan_el_mismo_resultado_generico(string? usuario, string? contrasena)
    {
        _t.AgregarUsuario("ana", "Secreta123", Rol.Cajero);
        var r = await _t.Auth.AutenticarAsync(usuario, contrasena);
        Assert.Equal(ResultadoLogin.CredencialesInvalidas, r.Resultado);
        Assert.Null(r.Usuario);
    }

    [Fact] // criterio 3
    public async Task Una_cuenta_inactiva_no_puede_iniciar_sesion_ni_siquiera_con_la_contrasena_correcta()
    {
        _t.AgregarUsuario("ana", "Secreta123", Rol.Cajero, activo: false);
        var r = await _t.Auth.AutenticarAsync("ana", "Secreta123");
        Assert.Equal(ResultadoLogin.CredencialesInvalidas, r.Resultado);
    }

    [Theory] // criterio 4: aplica a todos los roles
    [InlineData(Rol.Administrador)]
    [InlineData(Rol.Cajero)]
    [InlineData(Rol.Lavador)]
    public async Task Tras_10_intentos_fallidos_se_bloquea_una_hora(Rol rol)
    {
        _t.AgregarUsuario("ana", "Secreta123", rol);
        for (var i = 1; i <= 9; i++)
            Assert.Equal(ResultadoLogin.CredencialesInvalidas, (await _t.Auth.AutenticarAsync("ana", "mala")).Resultado);
        Assert.Equal(ResultadoLogin.CuentaBloqueada, (await _t.Auth.AutenticarAsync("ana", "mala")).Resultado); // el 10.º

        // Con la contraseña correcta sigue bloqueada
        Assert.Equal(ResultadoLogin.CuentaBloqueada, (await _t.Auth.AutenticarAsync("ana", "Secreta123")).Resultado);
        _t.Reloj.Avanzar(TimeSpan.FromMinutes(59));
        Assert.Equal(ResultadoLogin.CuentaBloqueada, (await _t.Auth.AutenticarAsync("ana", "Secreta123")).Resultado);
        // Pasada la hora vuelve a entrar
        _t.Reloj.Avanzar(TimeSpan.FromMinutes(2));
        Assert.Equal(ResultadoLogin.Ok, (await _t.Auth.AutenticarAsync("ana", "Secreta123")).Resultado);
    }

    [Fact]
    public async Task Un_acceso_correcto_reinicia_el_contador_de_intentos()
    {
        _t.AgregarUsuario("ana", "Secreta123", Rol.Cajero);
        for (var i = 0; i < 9; i++) await _t.Auth.AutenticarAsync("ana", "mala");
        Assert.Equal(ResultadoLogin.Ok, (await _t.Auth.AutenticarAsync("ana", "Secreta123")).Resultado);
        for (var i = 0; i < 9; i++) await _t.Auth.AutenticarAsync("ana", "mala");
        Assert.Equal(ResultadoLogin.Ok, (await _t.Auth.AutenticarAsync("ana", "Secreta123")).Resultado);
    }

    [Fact]
    public async Task Los_intentos_durante_el_bloqueo_no_lo_extienden_y_no_revelan_el_bloqueo_sin_la_contrasena()
    {
        _t.AgregarUsuario("ana", "Secreta123", Rol.Cajero);
        for (var i = 0; i < 10; i++) await _t.Auth.AutenticarAsync("ana", "mala");
        _t.Reloj.Avanzar(TimeSpan.FromMinutes(30));
        Assert.Equal(ResultadoLogin.CredencialesInvalidas, (await _t.Auth.AutenticarAsync("ana", "otra-mala")).Resultado);
        _t.Reloj.Avanzar(TimeSpan.FromMinutes(31)); // 61 min desde el bloqueo original
        Assert.Equal(ResultadoLogin.Ok, (await _t.Auth.AutenticarAsync("ana", "Secreta123")).Resultado);
    }

    [Fact] // criterio 5: los números salen de la tabla de configuración
    public async Task Intentos_y_duracion_del_bloqueo_se_leen_de_la_tabla_de_configuracion()
    {
        await _t.Db.Configuraciones.Where(c => c.Clave == ConfiguracionService.MaxIntentos).ExecuteUpdateAsync(s => s.SetProperty(c => c.Valor, "3"));
        await _t.Db.Configuraciones.Where(c => c.Clave == ConfiguracionService.BloqueoMinutos).ExecuteUpdateAsync(s => s.SetProperty(c => c.Valor, "5"));
        _t.AgregarUsuario("ana", "Secreta123", Rol.Cajero);

        await _t.Auth.AutenticarAsync("ana", "mala");
        await _t.Auth.AutenticarAsync("ana", "mala");
        Assert.Equal(ResultadoLogin.CuentaBloqueada, (await _t.Auth.AutenticarAsync("ana", "mala")).Resultado);
        _t.Reloj.Avanzar(TimeSpan.FromMinutes(6));
        Assert.Equal(ResultadoLogin.Ok, (await _t.Auth.AutenticarAsync("ana", "Secreta123")).Resultado);
    }

    [Fact] // criterio 6
    public async Task La_contrasena_se_guarda_con_hash_con_sal_y_se_valida_contra_el_hash()
    {
        var a = _t.AgregarUsuario("ana", "Secreta123", Rol.Cajero);
        var b = _t.AgregarUsuario("beto", "Secreta123", Rol.Cajero);
        Assert.DoesNotContain("Secreta123", a.PasswordHash);
        Assert.NotEqual(a.PasswordHash, b.PasswordHash); // misma contraseña, distinta sal
        Assert.Equal(ResultadoLogin.Ok, (await _t.Auth.AutenticarAsync("beto", "Secreta123")).Resultado);
    }
}
