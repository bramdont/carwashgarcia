using CarwashGarcia.Web;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Para ejecutar localmente contra la base de preproducción (perfil "Preproduccion-Azure"): en Staging también se leen
// los user-secrets. En el contenedor no hay archivo de secretos y esto no tiene efecto.
if (builder.Environment.IsStaging()) builder.Configuration.AddUserSecrets<Program>(optional: true);

builder.Services.AddBaseDeDatos(builder.Configuration);
builder.AddPlataforma();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
builder.Services.AddScoped<ConfiguracionService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UsuarioService>();
builder.Services.AddScoped<CatalogoService>();
builder.Services.AddScoped<InventarioService>();
builder.Services.AddScoped<CajaService>();
builder.Services.AddScoped<ClienteService>();
builder.Services.AddScoped<FacturaService>();
builder.Services.AddScoped<CancelacionService>();
builder.Services.AddScoped<CierreService>();
builder.Services.AddScoped<AuditoriaService>();
builder.Services.AddScoped<PagoService>();
builder.Services.AddScoped<LavadorService>();
builder.Services.AddScoped<SolicitudesService>();
builder.Services.AddScoped<CobroService>();
builder.Services.AddScoped<VentasService>();
builder.Services.AddScoped<DashboardService>();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Login";
        o.AccessDeniedPath = "/AccesoDenegado";
        o.Cookie.Name = "cg.auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = Plataforma.CookiesSoloHttps(builder.Configuration) ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest; // RNF-12
        // La expiración real por inactividad la decide SesionValidator según el rol (HU-08);
        // la cookie dura lo bastante para que el cajero no expire nunca por inactividad.
        o.SlidingExpiration = true;
        o.ExpireTimeSpan = TimeSpan.FromDays(365);
        o.Events.OnValidatePrincipal = SesionValidator.ValidarAsync;
        o.Events.OnRedirectToLogin = c =>
        {
            var url = c.HttpContext.Items.ContainsKey(SesionValidator.ItemExpirada) ? c.RedirectUri + "&expirada=1" : c.RedirectUri;
            c.Response.Redirect(url);
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization(Policies.Configurar);

builder.Services.AddRazorPages(o =>
{
    o.Conventions.AllowAnonymousToPage("/Login");
    o.Conventions.AllowAnonymousToPage("/Error");
    o.Conventions.AuthorizeFolder("/Usuarios", Policies.Administrador);
    o.Conventions.AuthorizePage("/Portal/Administrador", Policies.Administrador);
    o.Conventions.AuthorizePage("/Portal/Cajero", Policies.Cajero);
    o.Conventions.AuthorizePage("/Portal/Lavador", Policies.Lavador);
    // RN-05: registrar tarifas y valores lo hace el cajero o el administrador; el resto del catálogo es del administrador.
    o.Conventions.AuthorizePage("/Catalogos/Tarifas", Policies.RegistrarCatalogo);
    o.Conventions.AuthorizePage("/Catalogos/Tipos", Policies.ModificarCatalogo);
    o.Conventions.AuthorizePage("/Catalogos/Negocio", Policies.ModificarCatalogo);
    // Almacén (EP-03): consultar y registrar es del cajero y el administrador; modificar precio y exención es solo del administrador.
    o.Conventions.AuthorizeFolder("/Almacen", Policies.Cajero);
    o.Conventions.AuthorizePage("/Almacen/Editar", Policies.ModificarCatalogo);
    // Caja (EP-04): la abren el cajero y el administrador.
    o.Conventions.AuthorizeFolder("/Caja", Policies.Cajero);
    // Facturación (EP-05): facturan, consultan e imprimen el cajero, el administrador y el lavador (HU-89: solo lavadas y solo sus facturas).
    o.Conventions.AuthorizeFolder("/Facturar", Policies.Facturar);
    o.Conventions.AuthorizeFolder("/Facturas", Policies.Facturar);
    // Clientes (HU-104): los administran el cajero y el administrador; el lavador solo registra uno nuevo desde Facturar.
    o.Conventions.AuthorizePage("/Clientes/Index", Policies.Cajero);
    o.Conventions.AuthorizePage("/Clientes/Editar", Policies.Cajero);
    o.Conventions.AuthorizePage("/Clientes/Crear", Policies.Facturar);
    // Cuentas por cobrar (HU-108): cobran el cajero y el administrador; revertir un cobro lo valida el servicio.
    o.Conventions.AuthorizeFolder("/Cuentas", Policies.Cajero);
    o.Conventions.AuthorizePage("/Facturas/Credito", Policies.Cajero); // pasar una factura a crédito (HU-110)
    // Cierre de caja (EP-07): lo envía el cajero (o el administrador, que tiene sus permisos); aprobar y rechazar lo valida el servicio.
    o.Conventions.AuthorizeFolder("/Cierre", Policies.Cajero);
    // Bandeja de solicitudes (cancelaciones y cierres pendientes): solo el administrador las resuelve.
    o.Conventions.AuthorizeFolder("/Solicitudes", Policies.Administrador);
    // Mis solicitudes y cierres (EP-08, HU-53): cada usuario que envía solicitudes o cierres ve los suyos.
    o.Conventions.AuthorizeFolder("/MisSolicitudes", Policies.Cajero);
    // Bitácora de auditoría (EP-11, HU-70): consulta exclusiva del administrador.
    o.Conventions.AuthorizeFolder("/Auditoria", Policies.Administrador);
    // Pago a lavadores (EP-09): exclusivo del administrador (RF-75, RN-36).
    o.Conventions.AuthorizeFolder("/Pagos", Policies.Administrador);
    // Lavadas de cualquier lavador y visibilidad de montos (EP-10, HU-66 y HU-67): solo el administrador.
    o.Conventions.AuthorizeFolder("/Lavadores", Policies.Administrador);
});

var app = builder.Build();
app.UsePlataforma();
app.RegistrarZonaHoraria();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (app.Configuration.GetValue<bool>("Database:AutoMigrate")) await db.Database.MigrateAsync();
    else if (app.Configuration.GetValue<bool>("Database:EnsureCreated")) await db.Database.EnsureCreatedAsync(); // solo pruebas
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Usuario>>();
    await DbSeeder.SembrarAsync(db, hasher, app.Configuration);
    // Datos de demostración: solo con Seed:Demo:Habilitado=true (preproducción) y nunca en Production.
    await DbSeeder.SembrarDemoAsync(db, hasher, app.Configuration, app.Environment, app.Logger,
        scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();
app.MapSalud();
// Logo del negocio para las facturas: lo ve cualquier usuario con sesión (política por defecto).
app.MapGet("/negocio/logo", async (CatalogoService catalogo) =>
    await catalogo.ObtenerLogoAsync() is { } logo ? Results.File(logo.Bytes, logo.ContentType) : Results.NotFound());

app.Run();

public partial class Program;
