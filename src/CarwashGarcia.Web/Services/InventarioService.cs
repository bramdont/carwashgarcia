using System.Globalization;
using System.Text.Json;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

/// <summary>Fila del historial de un producto (HU-22).</summary>
public record MovimientoVista(DateTime FechaUtc, TipoMovimiento Tipo, int Cantidad, string? Motivo, string Usuario, OrigenMovimiento Origen, int? FacturaId, int? FacturaNumero = null);

/// <summary>Ganancia de vender una unidad: en RD$ y como porcentaje del precio de venta, las dos sin ITBIS (RF-185).</summary>
public record GananciaUnidad(decimal Monto, decimal Porcentaje)
{
    /// <summary>Null si el producto no tiene costo: sin él no se sabe cuánto se gana.</summary>
    public static GananciaUnidad? De(Producto p) => p.Costo is not { } costo ? null
        : new(p.Precio - costo, Math.Round((p.Precio - costo) / p.Precio * 100, 1, MidpointRounding.AwayFromZero));

    public string Texto => $"{Dinero.FormatoDiferencia(Monto)} ({Porcentaje.ToString("0.0", CultureInfo.InvariantCulture)}%)";
}

/// <summary>
/// Almacén e inventario (EP-03). Regla común RN-05: registrar productos y movimientos lo hace el cajero o el administrador;
/// modificar nombre, precio o exención y dar de baja o reactivar es exclusivo del administrador. El costo de compra lo modifican los dos,
/// y si lo hace un cajero, el administrador recibe un aviso (RN-55).
/// </summary>
public class InventarioService(AppDbContext db, TimeProvider clock)
{
    public const int MaxCantidad = 1_000_000;
    public const string MotivoInicial = "Existencias iniciales";
    public const string SoloAdministrador = "Solo el administrador puede realizar esta operación.";
    public const string SinPermisoRegistrar = "Su rol no puede registrar productos ni movimientos.";

    private static bool EsAdmin(Rol rol) => rol == Rol.Administrador;
    private static bool PuedeRegistrar(Rol rol) => rol is Rol.Administrador or Rol.Cajero;

    // ---------- Consulta (HU-17, HU-23) ----------
    public Task<List<Producto>> ListarAsync(bool soloNegativos = false) =>
        db.Productos.AsNoTracking().Where(p => !soloNegativos || p.Existencias < 0).OrderBy(p => p.Nombre).ToListAsync();

    public Task<Producto?> ObtenerAsync(int id) => db.Productos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);

    /// <summary>Productos con existencias negativas, con su existencia actual, de los más negativos a los menos (HU-23).</summary>
    public Task<List<Producto>> NegativosAsync() =>
        db.Productos.AsNoTracking().Where(p => p.Existencias < 0).OrderBy(p => p.Existencias).ThenBy(p => p.Nombre).ToListAsync();

    public Task<int> ContarNegativosAsync() => db.Productos.CountAsync(p => p.Existencias < 0);

    /// <summary>Movimientos del producto, del más reciente al más antiguo (HU-22).</summary>
    public async Task<List<MovimientoVista>> HistorialAsync(int productoId)
    {
        // Los movimientos automáticos de ventas y cancelaciones traen el número de la factura vinculada (HU-22 criterio 2).
        var filas = await (from m in db.Movimientos.AsNoTracking()
                           where m.ProductoId == productoId
                           join f in db.Facturas.AsNoTracking() on m.FacturaId equals f.Id into facturas
                           from f in facturas.DefaultIfEmpty()
                           select new { Movimiento = m, Numero = (int?)f.Numero }).ToListAsync();
        return filas.OrderByDescending(x => x.Movimiento.FechaUtc).ThenByDescending(x => x.Movimiento.Id)
            .Select(x => new MovimientoVista(x.Movimiento.FechaUtc, x.Movimiento.Tipo, x.Movimiento.Cantidad, x.Movimiento.Motivo,
                x.Movimiento.Usuario, x.Movimiento.Origen, x.Movimiento.FacturaId, x.Numero))
            .ToList();
    }

    /// <summary>Productos que se pueden facturar: solo los activos (HU-21 criterio 1, CL-03).</summary>
    public Task<List<Producto>> ListarActivosAsync() =>
        db.Productos.AsNoTracking().Where(p => p.Activo).OrderBy(p => p.Nombre).ToListAsync();

    // ---------- Registrar producto (HU-18) ----------
    public async Task<Resultado> CrearAsync(string? nombre, string? precio, string? existenciasIniciales, bool exento, string actor, Rol rol, string? costo = null)
    {
        var r = new Resultado();
        if (!PuedeRegistrar(rol)) return r.Error("General", SinPermisoRegistrar);

        var n = await ValidarNombreAsync(r, nombre);

        if (!Dinero.TryParse(precio, out var monto)) r.Error("Precio", MensajePrecio);

        // El costo es opcional: si no se conoce, el producto queda «Sin costo» (RF-183).
        decimal? montoCosto = null;
        if (!string.IsNullOrWhiteSpace(costo))
        {
            if (Dinero.TryParse(costo, out var c)) montoCosto = c;
            else r.Error("Costo", MensajeCosto);
        }

        var inicial = 0;
        if (!string.IsNullOrWhiteSpace(existenciasIniciales) && !TryCantidad(existenciasIniciales, permitirCero: true, out inicial))
            r.Error("Existencias", MensajeCantidad(permitirCero: true));
        if (!r.Ok) return r;

        var ahora = clock.GetUtcNow().UtcDateTime;
        try
        {
            await db.EnTransaccionAsync(async tx =>
            {
                var producto = new Producto { Nombre = n, Precio = monto, Costo = montoCosto, Existencias = inicial, ExentoItbis = exento };
                db.Productos.Add(producto);
                await db.SaveChangesAsync();
                // Las existencias iniciales generan un movimiento de entrada (HU-18 criterio 4).
                if (inicial > 0)
                    db.Movimientos.Add(new MovimientoInventario
                    {
                        ProductoId = producto.Id, Tipo = TipoMovimiento.Entrada, Cantidad = inicial, Motivo = MotivoInicial,
                        Origen = OrigenMovimiento.Inicial, Usuario = actor, FechaUtc = ahora,
                    });
                db.AuditLogs.Add(Bitacora(actor, "Producto.Crear", producto.Id.ToString(), null, Snapshot(producto)));
                await db.SaveChangesAsync();
                await tx.CommitAsync();
                return true;
            });
        }
        catch (DbUpdateException)
        {
            return r.Error("Nombre", MensajeNombreRepetido);
        }
        AvisarSiPierde(r, monto, montoCosto);
        return r;
    }

    // ---------- Modificar nombre, precio, exención y costo (HU-20, HU-91, HU-97) ----------
    /// <param name="nombre">Null deja el nombre como está.</param>
    /// <param name="costo">Null deja el costo como está. Vacío solo vale si el producto aún no tiene costo.</param>
    public async Task<Resultado> ModificarAsync(int id, string? precio, bool exento, string actor, Rol rol, string? costo = null, string? nombre = null)
    {
        var r = new Resultado();
        if (!EsAdmin(rol)) return r.Error("General", SoloAdministrador);
        var producto = await db.Productos.FirstOrDefaultAsync(p => p.Id == id);
        if (producto is null) return r.Error("General", "El producto no existe.");
        var n = nombre is null ? producto.Nombre : await ValidarNombreAsync(r, nombre, id);
        if (!Dinero.TryParse(precio, out var monto)) r.Error("Precio", MensajePrecio);
        var montoCosto = producto.Costo;
        if (costo is not null && !(producto.Costo is null && string.IsNullOrWhiteSpace(costo)))
        {
            if (Dinero.TryParse(costo, out var c)) montoCosto = c;
            else r.Error("Costo", string.IsNullOrWhiteSpace(costo) ? "El costo ya registrado no se puede dejar vacío; escriba el nuevo." : MensajeCosto);
        }
        if (!r.Ok) return r;

        // Se comparan los valores, no el texto de la instantánea: SQLite devuelve 50.0 y el formulario trae 50.00, que son el
        // mismo precio. Guardar sin cambios no modifica nada ni deja registro en la bitácora (HU-68 criterio 2, SCRUM-696).
        if (producto.Nombre == n && producto.Precio == monto && producto.ExentoItbis == exento && producto.Costo == montoCosto) return r;

        var anterior = Snapshot(producto);
        producto.Nombre = n;
        producto.Precio = monto;
        producto.Costo = montoCosto;
        producto.ExentoItbis = exento;
        var nuevo = Snapshot(producto);

        // Solo cambia el catálogo: las facturas ya emitidas guardan su propio nombre y precio (HU-20 criterio 2, HU-97 criterio 3).
        db.AuditLogs.Add(Bitacora(actor, "Producto.Modificar", id.ToString(), anterior, nuevo));
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return r.Error("General", "Las existencias del producto cambiaron mientras lo editaba; intente guardar de nuevo."); }
        catch (DbUpdateException) { return r.Error("Nombre", MensajeNombreRepetido); } // otro usuario registró ese nombre a la vez
        AvisarSiPierde(r, monto, montoCosto);
        return r;
    }

    // ---------- Costo de compra (HU-91) ----------
    /// <summary>
    /// Registra o cambia solo el costo de compra. Si un cajero cambia uno ya registrado, deja un aviso para el administrador en la
    /// misma operación (RF-186); completar un costo que faltaba es el registro inicial y no avisa. Siempre queda en la bitácora.
    /// </summary>
    public async Task<Resultado> CambiarCostoAsync(int id, string? costo, string actor, Rol rol)
    {
        var r = new Resultado();
        if (!PuedeRegistrar(rol)) return r.Error("General", SinPermisoRegistrar);
        var producto = await db.Productos.FirstOrDefaultAsync(p => p.Id == id);
        if (producto is null) return r.Error("General", "El producto no existe.");
        if (!Dinero.TryParse(costo, out var monto)) return r.Error("Costo", MensajeCosto);
        if (producto.Costo == monto) return r;

        var ahora = clock.GetUtcNow().UtcDateTime;
        var anterior = Snapshot(producto);
        var costoAnterior = producto.Costo;
        producto.Costo = monto;
        db.AuditLogs.Add(Bitacora(actor, "Producto.Costo", id.ToString(), anterior, Snapshot(producto)));
        if (!EsAdmin(rol) && costoAnterior is { } previo)
            db.AvisosCosto.Add(new AvisoCosto
            {
                ProductoId = id, Producto = producto.Nombre, CostoAnterior = previo, CostoNuevo = monto, Usuario = actor, FechaUtc = ahora,
                UsuarioNombre = await db.Usuarios.Where(u => u.NombreUsuario == actor).Select(u => u.Nombre).FirstOrDefaultAsync() ?? actor,
            });
        await db.SaveChangesAsync();
        AvisarSiPierde(r, producto.Precio, monto);
        return r;
    }

    /// <summary>Vender por debajo del costo se avisa, pero no se impide (RF-187).</summary>
    private static void AvisarSiPierde(Resultado r, decimal precio, decimal? costo)
    {
        if (costo > precio) r.Avisos.Add($"El precio de venta ({Dinero.Formato(precio)}) es menor que el costo de compra ({Dinero.Formato(costo.Value)}): cada unidad se vende con pérdida.");
    }

    // ---------- Avisos de cambio de costo (HU-91) ----------
    public const int MaxAvisos = 30;

    public Task<int> ContarAvisosCostoAsync() => db.AvisosCosto.CountAsync(a => a.VistoUtc == null);

    /// <summary>Todos los avisos sin ver y, después, los últimos ya vistos, hasta completar <see cref="MaxAvisos"/>.</summary>
    public async Task<List<AvisoCosto>> AvisosCostoAsync(Rol rol)
    {
        if (!EsAdmin(rol)) return [];
        var avisos = await db.AvisosCosto.AsNoTracking().Where(a => a.VistoUtc == null).OrderByDescending(a => a.Id).ToListAsync();
        if (avisos.Count < MaxAvisos)
            avisos.AddRange(await db.AvisosCosto.AsNoTracking().Where(a => a.VistoUtc != null).OrderByDescending(a => a.Id)
                .Take(MaxAvisos - avisos.Count).ToListAsync());
        return avisos;
    }

    /// <summary>
    /// Marca como vistos los avisos hasta <paramref name="hastaId"/>, el más reciente que había en pantalla: uno que llegó después
    /// de abrirla sigue sin ver.
    /// </summary>
    public async Task<Resultado> MarcarAvisosVistosAsync(int hastaId, string actor, Rol rol)
    {
        var r = new Resultado();
        if (!EsAdmin(rol)) return r.Error("General", SoloAdministrador);
        foreach (var a in await db.AvisosCosto.Where(a => a.VistoUtc == null && a.Id <= hastaId).ToListAsync())
        {
            a.VistoPor = actor;
            a.VistoUtc = clock.GetUtcNow().UtcDateTime;
        }
        await db.SaveChangesAsync();
        return r;
    }

    // ---------- Baja y reactivación (HU-21) ----------
    public Task<Resultado> DarDeBajaAsync(int id, string actor, Rol rol) => CambiarEstadoAsync(id, activo: false, actor, rol);
    public Task<Resultado> ReactivarAsync(int id, string actor, Rol rol) => CambiarEstadoAsync(id, activo: true, actor, rol);

    private async Task<Resultado> CambiarEstadoAsync(int id, bool activo, string actor, Rol rol)
    {
        var r = new Resultado();
        if (!EsAdmin(rol)) return r.Error("General", SoloAdministrador);
        var producto = await db.Productos.FirstOrDefaultAsync(p => p.Id == id);
        if (producto is null) return r.Error("General", "El producto no existe.");
        if (producto.Activo == activo) return r.Error("General", activo ? "El producto ya está activo." : "El producto ya está dado de baja.");

        producto.Activo = activo;
        db.AuditLogs.Add(Bitacora(actor, activo ? "Producto.Reactivar" : "Producto.Baja", id.ToString(),
            JsonSerializer.Serialize(new { activo = !activo }), JsonSerializer.Serialize(new { activo })));
        await db.SaveChangesAsync();
        return r;
    }

    /// <summary>Facturación solo puede vender productos activos (HU-21 criterio 1, CL-03).</summary>
    public Task<bool> DisponibleParaFacturarAsync(int id) => db.Productos.AnyAsync(p => p.Id == id && p.Activo);

    // ---------- Movimientos manuales (HU-19) ----------
    public async Task<Resultado> RegistrarMovimientoAsync(int productoId, TipoMovimiento tipo, string? cantidad, string? motivo, string actor, Rol rol)
    {
        var r = new Resultado();
        if (!PuedeRegistrar(rol)) return r.Error("General", SinPermisoRegistrar);
        var producto = await db.Productos.FirstOrDefaultAsync(p => p.Id == productoId);
        if (producto is null) return r.Error("General", "El producto no existe.");

        var m = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        if (m?.Length > 200) r.Error("Motivo", "El motivo no puede pasar de 200 caracteres.");
        if (tipo == TipoMovimiento.Salida && m is null) r.Error("Motivo", "El motivo es obligatorio en las salidas."); // CL-29
        if (!TryCantidad(cantidad, permitirCero: false, out var unidades)) r.Error("Cantidad", MensajeCantidad(permitirCero: false));
        else if (tipo == TipoMovimiento.Salida && unidades > Math.Max(producto.Existencias, 0))
            r.Error("Cantidad", $"La salida ({unidades}) supera las existencias disponibles ({producto.Existencias}).");
        if (!r.Ok) return r;

        var anterior = producto.Existencias;
        producto.Existencias += tipo == TipoMovimiento.Entrada ? unidades : -unidades;
        db.Movimientos.Add(new MovimientoInventario
        {
            ProductoId = productoId, Tipo = tipo, Cantidad = unidades, Motivo = m, Origen = OrigenMovimiento.Manual,
            Usuario = actor, FechaUtc = clock.GetUtcNow().UtcDateTime,
        });
        db.AuditLogs.Add(Bitacora(actor, "Movimiento.Registrar", productoId.ToString(),
            JsonSerializer.Serialize(new { producto = producto.Nombre, existencias = anterior }),
            JsonSerializer.Serialize(new { producto = producto.Nombre, tipo = tipo.ToString(), cantidad = unidades, motivo = m, existencias = producto.Existencias })));
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { r.Error("General", "Las existencias del producto cambiaron mientras registraba el movimiento; revise e intente de nuevo."); }
        return r;
    }

    // ---------- Soporte ----------
    private const string MensajeNombreRepetido = "Ya existe un producto con ese nombre.";

    /// <summary>El nombre es obligatorio, de hasta 100 caracteres y único sin distinguir mayúsculas.</summary>
    /// <param name="id">El producto que se está editando, que puede conservar su propio nombre.</param>
    private async Task<string> ValidarNombreAsync(Resultado r, string? nombre, int id = 0)
    {
        var n = (nombre ?? "").Trim();
        if (n.Length == 0) r.Error("Nombre", "El nombre del producto es obligatorio.");
        else if (n.Length > 100) r.Error("Nombre", "El nombre no puede pasar de 100 caracteres.");
        else if (await db.Productos.AnyAsync(p => p.Id != id && p.Nombre.ToLower() == n.ToLower())) r.Error("Nombre", MensajeNombreRepetido);
        return n;
    }

    private const string MensajePrecio = "Escriba un precio mayor que cero, de hasta RD$9,999,999.99 y con máximo 2 decimales.";

    private const string MensajeCosto = "Escriba un costo mayor que cero, de hasta RD$9,999,999.99 y con máximo 2 decimales.";

    private static string MensajeCantidad(bool permitirCero) =>
        $"Escriba un número entero {(permitirCero ? "mayor o igual a cero" : "mayor que cero")} y de hasta {MaxCantidad:N0}.";

    private static bool TryCantidad(string? texto, bool permitirCero, out int valor)
    {
        valor = 0;
        return int.TryParse((texto ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out valor)
               && valor <= MaxCantidad && (permitirCero || valor > 0);
    }

    private static string Snapshot(Producto p) =>
        JsonSerializer.Serialize(new { nombre = p.Nombre, precio = Dinero.DosDecimales(p.Precio), costo = p.Costo is { } c ? Dinero.DosDecimales(c) : (decimal?)null, exentoItbis = p.ExentoItbis, existencias = p.Existencias });

    private AuditLog Bitacora(string actor, string accion, string entidadId, string? anterior, string? nuevo) =>
        AuditLog.Nuevo(clock.GetUtcNow().UtcDateTime, actor, accion, accion.Split('.')[0], entidadId, anterior, nuevo);
}
