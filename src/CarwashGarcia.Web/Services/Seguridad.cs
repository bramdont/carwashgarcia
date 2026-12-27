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

/// <param name="Roles">Roles que pueden usar la opción (y la ven en las tarjetas de su panel).</param>
/// <param name="EnMenu">Roles que la ven en el menú lateral; si es null, los mismos de <paramref name="Roles"/> (HU-116 CA-5).</param>
public record MenuItem(string Texto, string Pagina, string Icono, Rol[] Roles, string? Tipo = null, string Grupo = "", Rol[]? EnMenu = null)
{
    public bool VisibleEnMenu(Rol rol) => (EnMenu ?? Roles).Contains(rol);
}

/// <summary>Una opción ya resuelta para pintarla en el menú lateral (Pages/Shared/_OpcionMenu.cshtml): si es la pantalla actual y su contador.</summary>
public record OpcionMenu(MenuItem Item, bool Activo, int Contador);

/// <summary>Un grupo del menú lateral (HU-116). El grupo sin título va arriba; <see cref="Plegado"/> lo deja cerrado al entrar.</summary>
public record MenuGrupo(string Titulo, bool Plegado, IReadOnlyList<MenuItem> Items);

/// <summary>Única fuente del menú de hamburguesa; cada opción declara los roles que la usan y su grupo (HU-07, HU-116).</summary>
public static class Menu
{
    public const string GrupoVentas = "Ventas", GrupoCaja = "Caja", GrupoLavadores = "Lavadores", GrupoInventario = "Inventario", GrupoConfiguracion = "Configuración";

    /// <summary>Orden de los grupos con título; Configuración queda plegada al entrar (HU-116 CA-3).</summary>
    private static readonly (string Titulo, bool Plegado)[] Grupos =
    [
        (GrupoVentas, false), (GrupoCaja, false), (GrupoLavadores, false), (GrupoInventario, false), (GrupoConfiguracion, true),
    ];

    private static readonly Rol[] SoloAdmin = [Rol.Administrador];

    private static readonly MenuItem[] Items =
    [
        // Inicio: una sola opción, el panel del rol (HU-116 CA-2).
        new("Inicio", "/Portal/Administrador", "home", [Rol.Administrador]),
        new("Inicio", "/Portal/Lavador", "home", [Rol.Lavador]),
        new("Inicio", "/Portal/Cajero", "home", [Rol.Cajero]),
        // La bandeja va arriba y solo para el administrador, que es quien resuelve (HU-52, HU-116 CA-4).
        new("Bandeja de solicitudes", "/Solicitudes/Index", "inbox", [Rol.Administrador]),
        new("Facturar", "/Facturar/Index", "receipt_long", [Rol.Administrador, Rol.Cajero, Rol.Lavador], Grupo: GrupoVentas),
        new("Lista de facturas", "/Facturas/Index", "description", [Rol.Administrador, Rol.Cajero], Grupo: GrupoVentas),
        new("Mis facturas", "/Facturas/Index", "description", [Rol.Lavador], Grupo: GrupoVentas),
        new("Clientes", "/Clientes/Index", "contacts", [Rol.Administrador, Rol.Cajero], Grupo: GrupoVentas),
        new("Por cobrar", "/Cuentas/Index", "request_page", [Rol.Administrador, Rol.Cajero], Grupo: GrupoVentas),
        new("Caja", "/Caja/Index", "lock_open", [Rol.Administrador, Rol.Cajero], Grupo: GrupoCaja),
        new("Cierre de caja", "/Cierre/Index", "account_balance", [Rol.Administrador, Rol.Cajero], Grupo: GrupoCaja),
        new("Mis cierres", "/MisSolicitudes/Index", "fact_check", [Rol.Administrador, Rol.Cajero], Grupo: GrupoCaja),
        // El administrador conserva el panel del cajero (RN-41).
        new("Panel del cajero", "/Portal/Cajero", "point_of_sale", [Rol.Administrador], Grupo: GrupoCaja),
        new("Lavadas por lavador", "/Lavadores/Index", "groups", [Rol.Administrador], Grupo: GrupoLavadores),
        new("Pago a lavadores", "/Pagos/Index", "paid", [Rol.Administrador], Grupo: GrupoLavadores),
        new("Historial de pagos", "/Pagos/Historial", "request_quote", [Rol.Administrador], Grupo: GrupoLavadores),
        // El cajero sigue usando Almacén y Tarifas (RN-05), pero desde las tarjetas de su panel, no desde el menú (HU-116 CA-5).
        new("Almacén", "/Almacen/Index", "inventory_2", [Rol.Administrador, Rol.Cajero], Grupo: GrupoInventario, EnMenu: SoloAdmin),
        new("Tarifas y pagos", "/Catalogos/Tarifas", "payments", [Rol.Administrador, Rol.Cajero], Grupo: GrupoConfiguracion, EnMenu: SoloAdmin),
        new("Tipos de lavado", "/Catalogos/Tipos", "local_car_wash", [Rol.Administrador], Tipo: "lavado", Grupo: GrupoConfiguracion),
        new("Tipos de vehículo", "/Catalogos/Tipos", "directions_car", [Rol.Administrador], Tipo: "vehiculo", Grupo: GrupoConfiguracion),
        new("Datos del negocio", "/Catalogos/Negocio", "storefront", [Rol.Administrador], Grupo: GrupoConfiguracion),
        new("Usuarios y roles", "/Usuarios/Index", "manage_accounts", [Rol.Administrador], Grupo: GrupoConfiguracion),
        new("Bitácora de auditoría", "/Auditoria/Index", "history", [Rol.Administrador], Grupo: GrupoConfiguracion),
    ];

    /// <summary>Todas las opciones que el rol puede usar, en el orden del menú.</summary>
    public static IEnumerable<MenuItem> Para(Rol rol) => Items.Where(i => i.Roles.Contains(rol));

    /// <summary>Opciones del menú lateral del rol, por grupo. El primero (sin título) es Inicio; los grupos vacíos no salen (HU-116 CA-1).</summary>
    public static IReadOnlyList<MenuGrupo> GruposPara(Rol rol)
    {
        var visibles = Para(rol).Where(i => i.VisibleEnMenu(rol)).ToList();
        var lista = new List<MenuGrupo> { new("", false, visibles.Where(i => i.Grupo == "").ToList()) };
        foreach (var (titulo, plegado) in Grupos)
        {
            var items = visibles.Where(i => i.Grupo == titulo).ToList();
            if (items.Count > 0) lista.Add(new(titulo, plegado, items));
        }
        return lista;
    }

    /// <summary>Páginas de la barra inferior del celular, en orden; cada rol ve solo las que puede usar (HU-116 CA-7).</summary>
    private static readonly string[] PaginasBarra = ["/Facturar/Index", "/Facturas/Index", "/Caja/Index"];

    public static IEnumerable<MenuItem> BarraInferior(Rol rol) =>
        PaginasBarra.Select(p => Para(rol).FirstOrDefault(i => i.Pagina == p)).OfType<MenuItem>();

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
