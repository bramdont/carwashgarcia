using System.Net;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarwashGarcia.Tests;

/// <summary>Aplicación completa (SQLite en memoria): login, autorización por URL, sesión y pantallas de usuarios.</summary>
public class IntegracionTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _app;
    public IntegracionTests(AppFactory app) => _app = app;

    private static string U() => "u" + Guid.NewGuid().ToString("N")[..8];

    private async Task<(HttpClient Cliente, string Usuario)> Sesion(Rol rol)
    {
        var usuario = U();
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        var r = await Http.LoginAsync(c, usuario, "Secreta123");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        return (c, usuario);
    }

    // ---------- HU-01 ----------
    [Fact]
    public async Task Sin_sesion_cualquier_pagina_lleva_al_login()
    {
        var r = await _app.NuevoCliente().GetAsync("/Usuarios");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.StartsWith("/Login", r.Ruta());
    }

    [Theory]
    [InlineData(Rol.Administrador, "/Portal/Administrador")]
    [InlineData(Rol.Cajero, "/Portal/Cajero")]
    [InlineData(Rol.Lavador, "/Portal/Lavador")]
    public async Task El_login_correcto_lleva_al_portal_del_rol(Rol rol, string portal)
    {
        var usuario = U();
        _app.AgregarUsuario(usuario, "Secreta123", rol);
        var c = _app.NuevoCliente();
        var r = await Http.LoginAsync(c, usuario, "Secreta123");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal("/", r.Ruta()); // Index → portal
        var index = await c.GetAsync("/");
        Assert.Equal(portal, index.Ruta());
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync(portal)).StatusCode);
    }

    [Fact]
    public async Task Credenciales_incorrectas_muestran_un_mensaje_generico_igual_para_usuario_y_contrasena()
    {
        var usuario = U();
        _app.AgregarUsuario(usuario, "Secreta123", Rol.Cajero);
        var malaClave = await (await Http.LoginAsync(_app.NuevoCliente(), usuario, "mala")).Content.TextoAsync();
        var malUsuario = await (await Http.LoginAsync(_app.NuevoCliente(), "no-existe-" + usuario, "mala")).Content.TextoAsync();
        Assert.Contains("Usuario o contraseña incorrectos.", malaClave);
        Assert.Contains("Usuario o contraseña incorrectos.", malUsuario);
    }

    [Fact]
    public async Task Una_cuenta_inactiva_ve_el_mismo_mensaje_generico()
    {
        var usuario = U();
        _app.AgregarUsuario(usuario, "Secreta123", Rol.Cajero, activo: false);
        var html = await (await Http.LoginAsync(_app.NuevoCliente(), usuario, "Secreta123")).Content.TextoAsync();
        Assert.Contains("Usuario o contraseña incorrectos.", html);
    }

    [Fact]
    public async Task Cerrar_sesion_quita_el_acceso()
    {
        var (c, _) = await Sesion(Rol.Cajero);
        await Http.PostAsync(c, "/Portal/Cajero", "/Logout");
        Assert.Equal(HttpStatusCode.Redirect, (await c.GetAsync("/Portal/Cajero")).StatusCode);
    }

    // ---------- HU-07 ----------
    [Fact] // criterio 5: validado en el servidor al llamar directamente a la URL
    public async Task El_cajero_y_el_lavador_no_pueden_abrir_usuarios_llamando_a_la_url()
    {
        foreach (var rol in new[] { Rol.Cajero, Rol.Lavador })
        {
            var (c, _) = await Sesion(rol);
            foreach (var url in new[] { "/Usuarios", "/Usuarios/Crear", "/Usuarios/Editar?id=1" })
            {
                var r = await c.GetAsync(url);
                Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
                Assert.StartsWith("/AccesoDenegado", r.Ruta());
            }
            // y tampoco pueden ejecutar acciones POST
            var post = await Http.PostAsync(c, rol == Rol.Cajero ? "/Portal/Cajero" : "/Portal/Lavador", "/Usuarios/Crear", ("Nombre", "X"));
            Assert.StartsWith("/AccesoDenegado", post.Ruta());
        }
    }

    [Fact]
    public async Task El_administrador_no_entra_al_portal_del_lavador_pero_si_al_del_cajero()
    {
        var (c, _) = await Sesion(Rol.Administrador);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/Portal/Cajero")).StatusCode);
        Assert.StartsWith("/AccesoDenegado", (await c.GetAsync("/Portal/Lavador")).Ruta());
    }

    [Fact]
    public async Task El_lavador_no_entra_al_panel_del_cajero_y_su_menu_solo_tiene_su_informacion()
    {
        var (c, _) = await Sesion(Rol.Lavador);
        Assert.StartsWith("/AccesoDenegado", (await c.GetAsync("/Portal/Cajero")).Ruta());
        var html = await c.TextoAsync("/Portal/Lavador");
        Assert.Contains("Mi información", html);
        Assert.DoesNotContain("Usuarios y roles", html);
        Assert.DoesNotContain("Panel del cajero", html);
    }

    [Fact] // criterios 1, 2 y 3: menú de hamburguesa con las opciones del rol
    public async Task El_menu_de_hamburguesa_muestra_solo_las_opciones_del_rol()
    {
        var (admin, _) = await Sesion(Rol.Administrador);
        var htmlAdmin = await admin.TextoAsync("/Portal/Administrador");
        Assert.Contains("id=\"menu-abrir\"", htmlAdmin);
        Assert.Contains("Usuarios y roles", htmlAdmin);
        Assert.Contains("Panel del cajero", htmlAdmin);
        Assert.DoesNotContain("Mi información", htmlAdmin);

        var (cajero, _) = await Sesion(Rol.Cajero);
        var htmlCajero = await cajero.TextoAsync("/Portal/Cajero");
        Assert.Contains("Panel del cajero", htmlCajero);
        Assert.DoesNotContain("Usuarios y roles", htmlCajero);
    }

    [Fact] // HU-116 CA-1, CA-3 y CA-7: grupos con título, Configuración plegada y barra inferior con el botón Menú
    public async Task El_menu_se_agrupa_por_tarea_y_configuracion_se_abre_en_sus_pantallas()
    {
        var (admin, _) = await Sesion(Rol.Administrador);
        var panel = await admin.TextoAsync("/Portal/Administrador");
        foreach (var grupo in new[] { "Ventas", "Caja", "Lavadores", "Inventario" })
            Assert.Contains($"data-grupo=\"{grupo}\"", panel);
        Assert.Contains("<details class=\"cg-grupo-menu group mt-space-sm\" data-grupo=\"Configuración\">", panel);   // cerrada
        Assert.Contains("id=\"barra-inferior\"", panel);
        Assert.Contains("id=\"barra-menu\"", panel);

        var usuarios = await admin.TextoAsync("/Usuarios");
        Assert.Contains("data-grupo=\"Configuración\" open=\"open\"", usuarios);                                      // abierta en su pantalla

        var (cajero, _) = await Sesion(Rol.Cajero);
        var htmlCajero = await cajero.TextoAsync("/Portal/Cajero");
        Assert.DoesNotContain("data-grupo=\"Configuración\"", htmlCajero);
        Assert.DoesNotContain("data-grupo=\"Inventario\"", htmlCajero);
        Assert.Equal(HttpStatusCode.OK, (await cajero.GetAsync("/Almacen")).StatusCode);                                // sus permisos no cambian
        Assert.Equal(HttpStatusCode.OK, (await cajero.GetAsync("/Catalogos/Tarifas")).StatusCode);
    }

    // ---------- HU-08 ----------
    [Fact]
    public async Task La_sesion_del_administrador_expira_a_los_30_minutos_de_inactividad()
    {
        var (c, _) = await Sesion(Rol.Administrador);
        _app.Reloj.Avanzar(TimeSpan.FromMinutes(29));
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/Portal/Administrador")).StatusCode); // la actividad renueva el plazo
        _app.Reloj.Avanzar(TimeSpan.FromMinutes(29));
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/Portal/Administrador")).StatusCode);
        _app.Reloj.Avanzar(TimeSpan.FromMinutes(31));
        var r = await c.GetAsync("/Portal/Administrador");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("expirada=1", r.Ruta());
        Assert.Contains("expiró por inactividad", await c.TextoAsync(r.Ruta()));
    }

    [Fact]
    public async Task La_sesion_del_lavador_expira_a_los_15_minutos()
    {
        var (c, _) = await Sesion(Rol.Lavador);
        _app.Reloj.Avanzar(TimeSpan.FromMinutes(14));
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/Portal/Lavador")).StatusCode);
        _app.Reloj.Avanzar(TimeSpan.FromMinutes(16));
        Assert.Equal(HttpStatusCode.Redirect, (await c.GetAsync("/Portal/Lavador")).StatusCode);
    }

    [Fact]
    public async Task La_sesion_del_cajero_no_expira_por_inactividad()
    {
        var (c, _) = await Sesion(Rol.Cajero);
        _app.Reloj.Avanzar(TimeSpan.FromDays(3));
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/Portal/Cajero")).StatusCode);
    }

    // ---------- HU-05 / HU-03: una sesión abierta pierde el acceso al instante ----------
    [Fact]
    public async Task Desactivar_una_cuenta_cierra_su_sesion_abierta_en_la_siguiente_solicitud()
    {
        var (cajero, usuario) = await Sesion(Rol.Cajero);
        Assert.Equal(HttpStatusCode.OK, (await cajero.GetAsync("/Portal/Cajero")).StatusCode);
        _app.Servicio(sp => sp.GetRequiredService<AppDbContext>().Usuarios.Where(u => u.NombreUsuario == usuario)
            .ExecuteUpdate(s => s.SetProperty(u => u.Activo, false)));
        Assert.Equal(HttpStatusCode.Redirect, (await cajero.GetAsync("/Portal/Cajero")).StatusCode);
    }

    [Fact]
    public async Task Cambiar_el_rol_de_una_cuenta_obliga_a_iniciar_sesion_de_nuevo()
    {
        var (c, usuario) = await Sesion(Rol.Cajero);
        _app.Servicio(sp => sp.GetRequiredService<AppDbContext>().Usuarios.Where(u => u.NombreUsuario == usuario)
            .ExecuteUpdate(s => s.SetProperty(u => u.Rol, Rol.Lavador)));
        Assert.Equal(HttpStatusCode.Redirect, (await c.GetAsync("/Portal/Cajero")).StatusCode);
    }

    // ---------- HU-02..06 por la interfaz ----------
    [Fact]
    public async Task Flujo_completo_de_administracion_de_usuarios()
    {
        var (admin, _) = await Sesion(Rol.Administrador);
        var usuario = U();

        // HU-02: crear
        var crear = await Http.PostAsync(admin, "/Usuarios/Crear", "/Usuarios/Crear",
            ("Nombre", "Pedro Martínez"), ("NombreUsuario", usuario), ("Contrasena", "Secreta123"), ("Rol", "Lavador"));
        Assert.Equal(HttpStatusCode.Redirect, crear.StatusCode);
        var lista = await admin.TextoAsync("/Usuarios");
        Assert.Contains("Pedro Martínez", lista);
        var id = _app.Servicio(sp => sp.GetRequiredService<AppDbContext>().Usuarios.Single(u => u.NombreUsuario == usuario).Id);

        // CL-33: duplicado → se queda en el formulario con el error
        var dup = await Http.PostAsync(admin, "/Usuarios/Crear", "/Usuarios/Crear",
            ("Nombre", "Otro"), ("NombreUsuario", usuario.ToUpperInvariant()), ("Contrasena", "Secreta123"), ("Rol", "Cajero"));
        Assert.Equal(HttpStatusCode.OK, dup.StatusCode);
        Assert.Contains("Ese nombre de usuario ya existe.", await dup.Content.TextoAsync());

        // Validación de campos vacíos
        var vacio = await Http.PostAsync(admin, "/Usuarios/Crear", "/Usuarios/Crear", ("Nombre", ""), ("NombreUsuario", ""), ("Contrasena", ""));
        var htmlVacio = await vacio.Content.TextoAsync();
        Assert.Contains("El nombre es obligatorio.", htmlVacio);
        Assert.Contains("Seleccione un rol.", htmlVacio);

        // HU-03: editar
        var editar = await Http.PostAsync(admin, $"/Usuarios/Editar?id={id}", $"/Usuarios/Editar?id={id}&handler=Guardar",
            ("Nombre", "Pedro M."), ("NombreUsuario", usuario), ("Rol", "Cajero"));
        Assert.Equal(HttpStatusCode.Redirect, editar.StatusCode);
        Assert.Contains("Pedro M.", await admin.TextoAsync($"/Usuarios/Editar?id={id}"));

        // HU-04: restablecer contraseña y entrar con la nueva
        var reset = await Http.PostAsync(admin, $"/Usuarios/Editar?id={id}", $"/Usuarios/Editar?id={id}&handler=Restablecer", ("NuevaContrasena", "Nueva12345"));
        Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(_app.NuevoCliente(), usuario, "Nueva12345")).StatusCode);

        // HU-05: desactivar → no entra
        var baja = await Http.PostAsync(admin, $"/Usuarios/Editar?id={id}", $"/Usuarios/Editar?id={id}&handler=Desactivar");
        Assert.Equal(HttpStatusCode.Redirect, baja.StatusCode);
        var intento = await (await Http.LoginAsync(_app.NuevoCliente(), usuario, "Nueva12345")).Content.TextoAsync();
        Assert.Contains("Usuario o contraseña incorrectos.", intento);
        Assert.Contains("Inactivo", await admin.TextoAsync("/Usuarios?Estado=Inactivos"));

        // HU-06: reactivar desde el listado → vuelve a entrar
        var alta = await Http.PostAsync(admin, "/Usuarios", $"/Usuarios?id={id}&handler=Reactivar");
        Assert.Equal(HttpStatusCode.Redirect, alta.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Http.LoginAsync(_app.NuevoCliente(), usuario, "Nueva12345")).StatusCode);

        // Bitácora de cada operación (RF-131)
        var acciones = _app.Servicio(sp => sp.GetRequiredService<AppDbContext>().AuditLogs.Where(a => a.EntidadId == id.ToString()).Select(a => a.Accion).ToList());
        Assert.Equal(new[] { "Usuario.Crear", "Usuario.Desactivar", "Usuario.Editar", "Usuario.Reactivar", "Usuario.RestablecerContrasena" }, acciones.Order());
    }

    [Fact] // CP-HU06-02: reactivar desde la edición de la cuenta
    public async Task Reactivar_desde_la_edicion_de_la_cuenta_devuelve_el_acceso()
    {
        var (admin, _) = await Sesion(Rol.Administrador);
        var (_, usuario) = await Sesion(Rol.Cajero);
        var id = _app.Servicio(sp => sp.GetRequiredService<AppDbContext>().Usuarios.Single(u => u.NombreUsuario == usuario).Id);
        var url = $"/Usuarios/Editar?id={id}";

        Assert.Equal(HttpStatusCode.Redirect, (await Http.PostAsync(admin, url, url + "&handler=Desactivar")).StatusCode);
        Assert.Contains("Reactivar cuenta", await admin.TextoAsync(url));
        Assert.Equal(HttpStatusCode.Redirect, (await Http.PostAsync(admin, url, url + "&handler=Reactivar")).StatusCode);

        Assert.DoesNotContain("Reactivar cuenta", await admin.TextoAsync(url));
        var acciones = _app.Servicio(sp => sp.GetRequiredService<AppDbContext>().AuditLogs.Where(a => a.EntidadId == id.ToString()).Select(a => a.Accion).ToList());
        Assert.Contains("Usuario.Reactivar", acciones);
    }

    [Fact]
    public async Task El_listado_vacio_muestra_el_estado_vacio()
    {
        var (admin, _) = await Sesion(Rol.Administrador);
        Assert.Contains("No hay usuarios que coincidan", await admin.TextoAsync("/Usuarios?Q=zzz-no-existe-zzz"));
    }

    [Fact]
    public async Task Editar_una_cuenta_inexistente_da_404()
    {
        var (admin, _) = await Sesion(Rol.Administrador);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/Usuarios/Editar?id=999999")).StatusCode);
    }
}
