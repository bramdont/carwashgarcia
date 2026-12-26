using CarwashGarcia.Web.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CarwashGarcia.Web.Services;

/// <summary>Políticas de autorización. RN-41: el administrador tiene los permisos del cajero, pero no los del lavador.</summary>
public static class Policies
{
    public const string Administrador = nameof(Administrador);
    public const string Cajero = nameof(Cajero);
    public const string Lavador = nameof(Lavador);
    /// <summary>RN-52: facturar y consultar facturas. El lavador solo factura lavadas y solo ve las suyas; eso lo aplica FacturaService.</summary>
    public const string Facturar = nameof(Facturar);
    /// <summary>RN-05: tarifas, valores de pago y productos los registra el cajero o el administrador.</summary>
    public const string RegistrarCatalogo = nameof(RegistrarCatalogo);
    /// <summary>RN-05: modificar precios, tarifas, exenciones, tipos y dar de baja/reactivar es exclusivo del administrador.</summary>
    public const string ModificarCatalogo = nameof(ModificarCatalogo);

    public static void Configurar(AuthorizationOptions o)
    {
        o.AddPolicy(Administrador, p => p.RequireRole(nameof(Rol.Administrador)));
        o.AddPolicy(Cajero, p => p.RequireRole(nameof(Rol.Administrador), nameof(Rol.Cajero)));
        o.AddPolicy(Lavador, p => p.RequireRole(nameof(Rol.Lavador)));
        o.AddPolicy(Facturar, p => p.RequireRole(nameof(Rol.Administrador), nameof(Rol.Cajero), nameof(Rol.Lavador)));
        o.AddPolicy(RegistrarCatalogo, p => p.RequireRole(nameof(Rol.Administrador), nameof(Rol.Cajero)));
        o.AddPolicy(ModificarCatalogo, p => p.RequireRole(nameof(Rol.Administrador)));
        // Toda página exige sesión salvo que se marque explícitamente como anónima.
        o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    }
}

public record MenuItem(string Texto, string Pagina, string Icono, Rol[] Roles, string? Tipo = null);

/// <summary>Única fuente del menú de hamburguesa; cada opción declara los roles que la ven.</summary>
public static class Menu
{
    private static readonly MenuItem[] Items =
    [
        new("Panel de administración", "/Portal/Administrador", "dashboard", [Rol.Administrador]),
        new("Panel del cajero", "/Portal/Cajero", "point_of_sale", [Rol.Administrador, Rol.Cajero]),
        new("Mi información", "/Portal/Lavador", "badge", [Rol.Lavador]),
        new("Usuarios y roles", "/Usuarios/Index", "manage_accounts", [Rol.Administrador]),
        new("Tarifas y pagos", "/Catalogos/Tarifas", "payments", [Rol.Administrador, Rol.Cajero]),
        new("Caja", "/Caja/Index", "lock_open", [Rol.Administrador, Rol.Cajero]),
        new("Facturar", "/Facturar/Index", "receipt_long", [Rol.Administrador, Rol.Cajero, Rol.Lavador]),
        new("Lista de facturas", "/Facturas/Index", "description", [Rol.Administrador, Rol.Cajero]),
        new("Mis facturas", "/Facturas/Index", "description", [Rol.Lavador]),
        new("Clientes", "/Clientes/Index", "contacts", [Rol.Administrador, Rol.Cajero]),
        new("Cuentas por cobrar", "/Cuentas/Index", "request_page", [Rol.Administrador, Rol.Cajero]),
        new("Cierre de caja", "/Cierre/Index", "account_balance", [Rol.Administrador, Rol.Cajero]),
        new("Mis solicitudes y cierres", "/MisSolicitudes/Index", "fact_check", [Rol.Administrador, Rol.Cajero]),
        new("Bandeja de solicitudes", "/Solicitudes/Index", "inbox", [Rol.Administrador]),
        new("Almacén", "/Almacen/Index", "inventory_2", [Rol.Administrador, Rol.Cajero]),
        new("Pago a lavadores", "/Pagos/Index", "paid", [Rol.Administrador]),
        new("Historial de pagos", "/Pagos/Historial", "request_quote", [Rol.Administrador]),
        new("Lavadas por lavador", "/Lavadores/Index", "groups", [Rol.Administrador]),
        new("Tipos de lavado", "/Catalogos/Tipos", "local_car_wash", [Rol.Administrador], Tipo: "lavado"),
        new("Tipos de vehículo", "/Catalogos/Tipos", "directions_car", [Rol.Administrador], Tipo: "vehiculo"),
        new("Datos del negocio", "/Catalogos/Negocio", "storefront", [Rol.Administrador]),
        new("Bitácora de auditoría", "/Auditoria/Index", "history", [Rol.Administrador]),
    ];

    public static IEnumerable<MenuItem> Para(Rol rol) => Items.Where(i => i.Roles.Contains(rol));

    public static string Inicio(Rol rol) => rol switch
    {
        Rol.Administrador => "/Portal/Administrador",
        Rol.Cajero => "/Portal/Cajero",
        _ => "/Portal/Lavador",
    };
}

public static class ModelStateExtensions
{
    /// <summary>Vuelca los errores del servicio al ModelState. "General" va como error de la página.</summary>
    public static void AddErrores(this ModelStateDictionary ms, Resultado r, string campoContrasena = "Contrasena")
    {
        foreach (var (campo, mensaje) in r.Errores)
            ms.AddModelError(campo switch { "General" => "", "Contrasena" => campoContrasena, _ => campo }, mensaje);
    }
}
