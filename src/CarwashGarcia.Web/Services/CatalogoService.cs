using System.Globalization;
using System.Text.Json;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

public enum CampoDinero { Tarifa, ValorPago }

public record CombinacionVista(int LavadoId, string Lavado, int VehiculoId, string Vehiculo, decimal? Tarifa, decimal? ValorPago, bool MontoAlFacturar = false)
{
    /// <summary>El lavado personalizado está siempre completo: su monto y su pago se escriben al facturar (RN-57).</summary>
    public bool Completa => MontoAlFacturar || (Tarifa is not null && ValorPago is not null);

    /// <summary>Qué le falta a la combinación (HU-15 criterio 1); vacío si está completa.</summary>
    public string Falta => (Tarifa is null && !MontoAlFacturar, ValorPago is null && !MontoAlFacturar) switch
    {
        (true, true) => "Tarifa y valor de pago",
        (true, _) => "Tarifa",
        (_, true) => "Valor de pago",
        _ => "",
    };
}

/// <summary>Datos de una celda de tarifa o valor de pago en la pantalla de tarifas.</summary>
public record CeldaDinero(string Campo, CombinacionVista Fila, decimal? Valor, bool Modificable, bool Incompletas);

public static partial class Dinero
{
    public const decimal Maximo = 9_999_999.99m;

    [System.Text.RegularExpressions.GeneratedRegex(@"^\d{1,3}(,\d{3})+$")]
    private static partial System.Text.RegularExpressions.Regex ConMiles();

    /// <summary>
    /// Acepta "150", "150.50", "150,50" y la coma de miles ("1,000" es mil, no uno). Devuelve false si no es un monto positivo (o cero, si se permite)
    /// con a lo sumo 2 decimales.
    /// </summary>
    public static bool TryParse(string? texto, out decimal valor, bool permitirCero = false)
    {
        valor = 0;
        var t = (texto ?? "").Trim().Replace(" ", "");
        if (t.Length == 0) return false;
        if (t.Contains(',') && !t.Contains('.') && !ConMiles().IsMatch(t)) t = t.Replace(',', '.');
        else t = t.Replace(",", ""); // coma como separador de miles
        return decimal.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out valor)
               && (permitirCero ? valor >= 0 : valor > 0) && valor <= Maximo && decimal.Round(valor, 2) == valor;
    }

    /// <summary>
    /// El monto con exactamente 2 decimales (50 → 50.00, 50.0 → 50.00). SQLite devuelve los montos con la escala con que
    /// los guarda y SQL Server con la de la columna; al normalizar, la bitácora los muestra igual en los dos motores.
    /// </summary>
    public static decimal DosDecimales(decimal v) => decimal.Round(v, 2) + 0.00m;

    public static string Formato(decimal v) => "RD$" + v.ToString("N2", CultureInfo.InvariantCulture);

    /// <summary>Una diferencia de caja con el signo antes de la moneda: "RD$100.00" (sobrante) o "-RD$20.00" (faltante).</summary>
    public static string FormatoDiferencia(decimal v) => (v < 0 ? "-" : "") + Formato(Math.Abs(v));
}

/// <summary>
/// Catálogos de EP-02: tipos de lavado y de vehículo, tarifas, valores de pago y datos del negocio.
/// Regla común RN-05: registrar lo hace el cajero o el administrador; modificar es exclusivo del administrador.
/// </summary>
public class CatalogoService(AppDbContext db, TimeProvider clock)
{
    public const string SoloAdministrador = "Solo el administrador puede realizar esta operación.";
    public const int MaxLogoBytes = 2 * 1024 * 1024;
    public const string MensajeLogo = "El logo debe ser una imagen PNG o JPG de hasta 2 MB.";

    private static bool EsAdmin(Rol rol) => rol == Rol.Administrador;
    private static bool PuedeRegistrar(Rol rol) => rol is Rol.Administrador or Rol.Cajero;

    // ---------- Tipos de lavado (HU-09) ----------
    /// <summary>Los tipos en uso; los eliminados no aparecen en ninguna pantalla salvo en su propia lista (RF-202).</summary>
    public Task<List<TipoLavado>> ListarLavadosAsync() => db.TiposLavado.AsNoTracking().Where(t => !t.Eliminado).OrderBy(t => t.Id).ToListAsync();

    public Task<List<TipoLavado>> ListarLavadosEliminadosAsync() => db.TiposLavado.AsNoTracking().Where(t => t.Eliminado).OrderBy(t => t.Id).ToListAsync();

    public const string LavadoPorDefecto = "No se puede eliminar el tipo de lavado por defecto: es el que se propone al facturar.";

    /// <summary>
    /// Elimina un tipo de lavado del catálogo o lo restaura. La fila se conserva porque las facturas emitidas apuntan a ella;
    /// al restaurarlo recupera sus tarifas y valores de pago (RF-202, RN-58).
    /// </summary>
    public async Task<Resultado> EliminarTipoLavadoAsync(int id, bool eliminar, string actor, Rol rol)
    {
        var r = new Resultado();
        if (!EsAdmin(rol)) return r.Error("General", SoloAdministrador);
        var tipo = await db.TiposLavado.FirstOrDefaultAsync(t => t.Id == id);
        if (tipo is null) return r.Error("General", "El tipo de lavado no existe.");
        if (eliminar && tipo.PorDefecto) return r.Error("General", LavadoPorDefecto);
        if (tipo.Eliminado == eliminar) return r;

        var anterior = SnapshotLavado(tipo);
        tipo.Eliminado = eliminar;
        return await GuardarCambioAsync(r, eliminar ? "TipoLavado.Eliminar" : "TipoLavado.Restaurar", id.ToString(), actor, anterior, SnapshotLavado(tipo));
    }

    /// <summary>El nombre no se repite, tampoco con uno eliminado: para volver a usarlo se restaura.</summary>
    private async Task ValidarLavadoUnicoAsync(Resultado r, string? n, int id)
    {
        if (n is null) return;
        var otro = await db.TiposLavado.AsNoTracking().FirstOrDefaultAsync(t => t.Id != id && t.Nombre.ToLower() == n.ToLower());
        if (otro is not null)
            r.Error("Nombre", otro.Eliminado ? "Ya existe un tipo de lavado eliminado con ese nombre. Restáurelo en la lista de eliminados." : "Ya existe un tipo de lavado con ese nombre.");
    }

    public async Task<Resultado> CrearTipoLavadoAsync(string? nombre, bool exento, string actor, Rol rol, bool montoAlFacturar = false)
    {
        var r = new Resultado();
        if (!EsAdmin(rol)) return r.Error("General", SoloAdministrador);
        var n = ValidarNombre(r, nombre, "tipo de lavado");
        await ValidarLavadoUnicoAsync(r, n, 0);
        if (!r.Ok) return r;

        var tipo = await GuardarNuevoAsync(r, () => new TipoLavado { Nombre = n!, ExentoItbis = exento, MontoAlFacturar = montoAlFacturar }, "TipoLavado.Crear", t => t.Id.ToString(), actor, SnapshotLavado);
        if (tipo is null) return r;
        r.Avisos.AddRange((await ListarCombinacionesAsync()).Where(c => c.LavadoId == tipo.Id && !c.Completa).Select(Aviso)); // HU-09 criterio 4
        return r;
    }

    public async Task<Resultado> EditarTipoLavadoAsync(int id, string? nombre, bool exento, string actor, Rol rol, bool? montoAlFacturar = null)
    {
        var r = new Resultado();
        if (!EsAdmin(rol)) return r.Error("General", SoloAdministrador);
        var tipo = await db.TiposLavado.FirstOrDefaultAsync(t => t.Id == id && !t.Eliminado);
        if (tipo is null) return r.Error("General", "El tipo de lavado no existe.");
        var n = ValidarNombre(r, nombre, "tipo de lavado");
        await ValidarLavadoUnicoAsync(r, n, id);
        if (!r.Ok) return r;

        var anterior = SnapshotLavado(tipo);
        tipo.Nombre = n!;
        tipo.ExentoItbis = exento;
        tipo.MontoAlFacturar = montoAlFacturar ?? tipo.MontoAlFacturar;
        return await GuardarCambioAsync(r, "TipoLavado.Editar", id.ToString(), actor, anterior, SnapshotLavado(tipo));
    }

    // ---------- Tipos de vehículo (HU-10) ----------
    public Task<List<TipoVehiculo>> ListarVehiculosAsync() => db.TiposVehiculo.AsNoTracking().OrderBy(t => t.Id).ToListAsync();

    public async Task<Resultado> CrearTipoVehiculoAsync(string? nombre, string actor, Rol rol)
    {
        var r = new Resultado();
        if (!EsAdmin(rol)) return r.Error("General", SoloAdministrador);
        var n = ValidarNombre(r, nombre, "tipo de vehículo");
        if (n is not null && await db.TiposVehiculo.AnyAsync(t => t.Nombre.ToLower() == n.ToLower()))
            r.Error("Nombre", "Ya existe un tipo de vehículo con ese nombre.");
        if (!r.Ok) return r;

        var tipo = await GuardarNuevoAsync(r, () => new TipoVehiculo { Nombre = n! }, "TipoVehiculo.Crear", t => t.Id.ToString(), actor, SnapshotVehiculo);
        if (tipo is null) return r;
        r.Avisos.AddRange((await ListarCombinacionesAsync()).Where(c => c.VehiculoId == tipo.Id && !c.Completa).Select(Aviso)); // HU-10 criterio 3
        return r;
    }

    public async Task<Resultado> EditarTipoVehiculoAsync(int id, string? nombre, string actor, Rol rol)
    {
        var r = new Resultado();
        if (!EsAdmin(rol)) return r.Error("General", SoloAdministrador);
        var tipo = await db.TiposVehiculo.FirstOrDefaultAsync(t => t.Id == id);
        if (tipo is null) return r.Error("General", "El tipo de vehículo no existe.");
        var n = ValidarNombre(r, nombre, "tipo de vehículo");
        if (n is not null && await db.TiposVehiculo.AnyAsync(t => t.Id != id && t.Nombre.ToLower() == n.ToLower()))
            r.Error("Nombre", "Ya existe un tipo de vehículo con ese nombre.");
        if (!r.Ok) return r;

        var anterior = SnapshotVehiculo(tipo);
        tipo.Nombre = n!;
        return await GuardarCambioAsync(r, "TipoVehiculo.Editar", id.ToString(), actor, anterior, SnapshotVehiculo(tipo));
    }

    // ---------- Combinaciones, tarifas y valores de pago (HU-11 a HU-15) ----------
    /// <summary>Todas las combinaciones lavado × vehículo (RN-03), con lo que tengan registrado.</summary>
    public async Task<List<CombinacionVista>> ListarCombinacionesAsync(bool soloIncompletas = false)
    {
        var lavados = await ListarLavadosAsync();
        var vehiculos = await db.TiposVehiculo.AsNoTracking().OrderBy(t => t.Id).ToListAsync();
        var registradas = (await db.Combinaciones.AsNoTracking().ToListAsync()).ToDictionary(c => (c.TipoLavadoId, c.TipoVehiculoId));

        var lista = from l in lavados
                    from v in vehiculos
                    let c = registradas.GetValueOrDefault((l.Id, v.Id))
                    select new CombinacionVista(l.Id, l.Nombre, v.Id, v.Nombre, l.MontoAlFacturar ? null : c?.Tarifa, l.MontoAlFacturar ? null : c?.ValorPago, l.MontoAlFacturar);
        return lista.Where(c => !soloIncompletas || !c.Completa).ToList();
    }

    /// <summary>Facturación solo puede agregar lavadas de combinaciones completas (HU-15 criterio 3, CL-05).</summary>
    public async Task<bool> CombinacionCompletaAsync(int lavadoId, int vehiculoId) =>
        (await ListarCombinacionesAsync()).Any(c => c.LavadoId == lavadoId && c.VehiculoId == vehiculoId && c.Completa);

    /// <summary>Registra la tarifa o el valor de pago de una combinación que todavía no lo tiene (HU-11, HU-13).</summary>
    public async Task<Resultado> RegistrarAsync(CampoDinero campo, int lavadoId, int vehiculoId, string? texto, string actor, Rol rol)
    {
        var r = new Resultado();
        if (!PuedeRegistrar(rol)) return r.Error("General", "Su rol no puede registrar tarifas ni valores de pago.");
        var (monto, lavado, vehiculo) = await ValidarCombinacionAsync(r, lavadoId, vehiculoId, texto);
        if (!r.Ok) return r;

        var fila = await db.Combinaciones.FirstOrDefaultAsync(c => c.TipoLavadoId == lavadoId && c.TipoVehiculoId == vehiculoId);
        if (fila is not null && Leer(fila, campo) is not null)
            return r.Error("Valor", $"Esta combinación ya tiene {Nombre(campo)}; solo el administrador puede modificarla.");
        if (fila is null) db.Combinaciones.Add(fila = new Combinacion { TipoLavadoId = lavadoId, TipoVehiculoId = vehiculoId });

        Escribir(fila, campo, monto);
        db.AuditLogs.Add(Bitacora(actor, $"{campo}.Registrar", Clave(lavadoId, vehiculoId), null, SnapshotCombinacion(lavado, vehiculo, campo, monto)));
        return await GuardarAsync(r, "Valor", $"Esta combinación ya tiene {Nombre(campo)}.");
    }

    /// <summary>Modifica una tarifa o un valor de pago ya registrado. Exclusivo del administrador (CL-28).</summary>
    public async Task<Resultado> ModificarAsync(CampoDinero campo, int lavadoId, int vehiculoId, string? texto, string actor, Rol rol)
    {
        var r = new Resultado();
        if (!EsAdmin(rol)) return r.Error("General", SoloAdministrador);
        var (monto, lavado, vehiculo) = await ValidarCombinacionAsync(r, lavadoId, vehiculoId, texto);
        if (!r.Ok) return r;

        var fila = await db.Combinaciones.FirstOrDefaultAsync(c => c.TipoLavadoId == lavadoId && c.TipoVehiculoId == vehiculoId);
        var actual = fila is null ? null : Leer(fila, campo);
        if (actual is null) return r.Error("Valor", $"Esta combinación aún no tiene {Nombre(campo)}; regístrela primero.");
        if (actual == monto) return r;

        Escribir(fila!, campo, monto);
        db.AuditLogs.Add(Bitacora(actor, $"{campo}.Modificar", Clave(lavadoId, vehiculoId),
            SnapshotCombinacion(lavado, vehiculo, campo, actual.Value), SnapshotCombinacion(lavado, vehiculo, campo, monto)));
        await db.SaveChangesAsync();
        return r;
    }

    // ---------- Datos del negocio (HU-16) ----------
    public async Task<DatosNegocio> ObtenerNegocioAsync() =>
        await db.DatosNegocio.AsNoTracking().FirstOrDefaultAsync() ?? new DatosNegocio();

    public async Task<(byte[] Bytes, string ContentType)?> ObtenerLogoAsync()
    {
        var n = await ObtenerNegocioAsync();
        return n.Logo is { Length: > 0 } && n.LogoContentType is not null ? (n.Logo, n.LogoContentType) : null;
    }

    public const string MensajeTelefono = "El teléfono debe tener 10 dígitos, por ejemplo 809-555-0100.";

    public async Task<Resultado> GuardarNegocioAsync(string? direccion, string? rnc, byte[]? logo, string actor, Rol rol, string? telefono = null)
    {
        var r = new Resultado();
        if (!EsAdmin(rol)) return r.Error("General", SoloAdministrador);

        var dir = string.IsNullOrWhiteSpace(direccion) ? null : direccion.Trim();
        if (dir?.Length > 300) r.Error("Direccion", "La dirección no puede pasar de 300 caracteres.");
        var rncLimpio = new string((rnc ?? "").Where(char.IsDigit).ToArray());
        if (!string.IsNullOrWhiteSpace(rnc) && (rncLimpio.Length is not (9 or 11) || rnc.Any(ch => !char.IsDigit(ch) && ch is not ('-' or ' '))))
            r.Error("Rnc", "El RNC debe tener 9 dígitos (o 11 si es cédula); puede llevar guiones.");
        var tel = new string((telefono ?? "").Where(char.IsAsciiDigit).ToArray());
        if (tel.Length == 11 && tel[0] == '1') tel = tel[1..]; // código de país
        if (!string.IsNullOrWhiteSpace(telefono) && (tel.Length != 10 || telefono.Any(ch => !char.IsAsciiDigit(ch) && !"-+(). ".Contains(ch))))
            r.Error("Telefono", MensajeTelefono);
        string? tipoLogo = null;
        if (logo is { Length: > 0 })
        {
            tipoLogo = logo.Length <= MaxLogoBytes ? TipoImagen(logo) : null;
            if (tipoLogo is null) r.Error("Logo", MensajeLogo);
        }
        if (!r.Ok) return r;

        var negocio = await db.DatosNegocio.FirstOrDefaultAsync();
        if (negocio is null) db.DatosNegocio.Add(negocio = new DatosNegocio());

        var anterior = SnapshotNegocio(negocio.Direccion, negocio.Rnc, negocio.Telefono, negocio.Logo is not null);
        negocio.Direccion = dir;
        negocio.Telefono = tel.Length == 0 ? null : $"{tel[..3]}-{tel[3..6]}-{tel[6..]}";
        negocio.Rnc = rncLimpio.Length == 0 ? null : rncLimpio;
        var logoCambia = tipoLogo is not null;
        if (logoCambia) { negocio.Logo = logo; negocio.LogoContentType = tipoLogo; }
        var nuevo = SnapshotNegocio(negocio.Direccion, negocio.Rnc, negocio.Telefono, negocio.Logo is not null);
        if (anterior == nuevo && !logoCambia) return r;

        db.AuditLogs.Add(Bitacora(actor, "Negocio.Editar", DatosNegocio.IdUnico.ToString(), anterior, nuevo + (logoCambia ? " (logo actualizado)" : "")));
        await db.SaveChangesAsync();
        return r;
    }

    /// <summary>Tipo real según los primeros bytes (no se confía en lo que declare el navegador); null si no es PNG o JPG.</summary>
    public static string? TipoImagen(byte[] b) =>
        b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47 ? "image/png"
        : b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF ? "image/jpeg"
        : null;

    // ---------- Soporte ----------
    private static string? ValidarNombre(Resultado r, string? nombre, string que)
    {
        var n = (nombre ?? "").Trim();
        if (n.Length == 0) { r.Error("Nombre", $"El nombre del {que} es obligatorio."); return null; }
        if (n.Length > 50) { r.Error("Nombre", "El nombre no puede pasar de 50 caracteres."); return null; }
        return n;
    }

    private async Task<(decimal Monto, string Lavado, string Vehiculo)> ValidarCombinacionAsync(Resultado r, int lavadoId, int vehiculoId, string? texto)
    {
        var tipo = await db.TiposLavado.AsNoTracking().FirstOrDefaultAsync(t => t.Id == lavadoId && !t.Eliminado);
        var lavado = tipo?.Nombre;
        var vehiculo = await db.TiposVehiculo.Where(t => t.Id == vehiculoId).Select(t => t.Nombre).FirstOrDefaultAsync();
        if (lavado is null || vehiculo is null) r.Error("General", "La combinación no existe.");
        else if (tipo!.MontoAlFacturar) r.Error("Valor", $"El lavado {lavado} no lleva tarifa ni valor de pago: se escriben al facturar.");
        if (!Dinero.TryParse(texto, out var monto))
            r.Error("Valor", $"Escriba un monto mayor que cero, de hasta {Dinero.Formato(Dinero.Maximo)} y con máximo 2 decimales.");
        return (monto, lavado ?? "", vehiculo ?? "");
    }

    private static string Aviso(CombinacionVista c) => $"{c.Lavado} × {c.Vehiculo}: falta {c.Falta.ToLowerInvariant()}";
    private static string Nombre(CampoDinero c) => c == CampoDinero.Tarifa ? "tarifa" : "valor de pago";
    private static decimal? Leer(Combinacion c, CampoDinero campo) => campo == CampoDinero.Tarifa ? c.Tarifa : c.ValorPago;
    private static void Escribir(Combinacion c, CampoDinero campo, decimal v) { if (campo == CampoDinero.Tarifa) c.Tarifa = v; else c.ValorPago = v; }
    private static string Clave(int lavadoId, int vehiculoId) => $"{lavadoId}-{vehiculoId}";

    private static string SnapshotLavado(TipoLavado t) => JsonSerializer.Serialize(new { nombre = t.Nombre, exentoItbis = t.ExentoItbis, montoAlFacturar = t.MontoAlFacturar, eliminado = t.Eliminado });
    private static string SnapshotVehiculo(TipoVehiculo t) => JsonSerializer.Serialize(new { nombre = t.Nombre });
    private static string SnapshotNegocio(string? dir, string? rnc, string? telefono, bool logo) => JsonSerializer.Serialize(new { direccion = dir, rnc, telefono, logo });
    private static string SnapshotCombinacion(string lavado, string vehiculo, CampoDinero campo, decimal v) =>
        JsonSerializer.Serialize(new Dictionary<string, object> { ["lavado"] = lavado, ["vehiculo"] = vehiculo, [campo == CampoDinero.Tarifa ? "tarifa" : "valorPago"] = Dinero.DosDecimales(v) });

    private AuditLog Bitacora(string actor, string accion, string entidadId, string? anterior, string? nuevo) =>
        AuditLog.Nuevo(clock.GetUtcNow().UtcDateTime, actor, accion, accion.Split('.')[0], entidadId, anterior, nuevo);

    /// <summary>
    /// Inserta la entidad y su registro de bitácora en una sola transacción (el Id se conoce tras el primer guardado).
    /// La entidad se crea dentro de la transacción para que un reintento por fallo transitorio empiece de cero.
    /// </summary>
    private async Task<T?> GuardarNuevoAsync<T>(Resultado r, Func<T> crear, string accion, Func<T, string> id, string actor, Func<T, string> snapshot) where T : class
    {
        try
        {
            return await db.EnTransaccionAsync(async tx =>
            {
                var entidad = crear();
                db.Add(entidad);
                await db.SaveChangesAsync();
                db.AuditLogs.Add(Bitacora(actor, accion, id(entidad), null, snapshot(entidad)));
                await db.SaveChangesAsync();
                await tx.CommitAsync();
                return entidad;
            });
        }
        catch (DbUpdateException)
        {
            r.Error("Nombre", "Ya existe un tipo con ese nombre.");
            return null;
        }
    }

    private async Task<Resultado> GuardarCambioAsync(Resultado r, string accion, string id, string actor, string anterior, string nuevo)
    {
        if (anterior == nuevo) return r;
        db.AuditLogs.Add(Bitacora(actor, accion, id, anterior, nuevo));
        return await GuardarAsync(r, "Nombre", "Ya existe un tipo con ese nombre.");
    }

    private async Task<Resultado> GuardarAsync(Resultado r, string campoError, string mensajeDuplicado)
    {
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { r.Error(campoError, mensajeDuplicado); }
        return r;
    }
}
