using System.Globalization;
using System.Text.Json;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

/// <summary>Teléfono y cédula o RNC: las mismas reglas para los clientes y para los datos del negocio.</summary>
public static class Contacto
{
    public const string MensajeTelefono = "El teléfono debe tener 10 dígitos, por ejemplo 809-555-0100.";
    public const string MensajeDocumento = "La cédula debe tener 11 dígitos y el RNC 9; pueden llevar guiones.";

    /// <summary>Deja el teléfono como 809-555-0100, o null si está vacío. False si no tiene 10 dígitos (se admite el 1 del país).</summary>
    public static bool TryTelefono(string? texto, out string? telefono)
    {
        telefono = null;
        if (string.IsNullOrWhiteSpace(texto)) return true;
        var d = new string(texto.Where(char.IsAsciiDigit).ToArray());
        if (d.Length == 11 && d[0] == '1') d = d[1..];
        if (d.Length != 10 || texto.Any(ch => !char.IsAsciiDigit(ch) && !"-+(). ".Contains(ch))) return false;
        telefono = $"{d[..3]}-{d[3..6]}-{d[6..]}";
        return true;
    }

    /// <summary>Deja solo los dígitos de la cédula (11) o el RNC (9), o null si está vacío.</summary>
    public static bool TryDocumento(string? texto, out string? documento)
    {
        documento = null;
        if (string.IsNullOrWhiteSpace(texto)) return true;
        var d = new string(texto.Where(char.IsAsciiDigit).ToArray());
        if (d.Length is not (9 or 11) || texto.Any(ch => !char.IsAsciiDigit(ch) && ch is not ('-' or ' '))) return false;
        documento = d;
        return true;
    }

    /// <summary>La cédula como 001-0000000-0 y el RNC como 1-01-00000-0.</summary>
    public static string Documento(string? d) => d switch
    {
        { Length: 11 } => $"{d[..3]}-{d[3..10]}-{d[10..]}",
        { Length: 9 } => $"{d[..1]}-{d[1..3]}-{d[3..8]}-{d[8..]}",
        _ => d ?? "",
    };
}

/// <summary>Lo que resultó de registrar o editar un cliente. <paramref name="Repetido"/> es quien ya tiene ese teléfono o ese documento.</summary>
public record ClienteGuardado(Resultado Resultado, int? Id = null, Cliente? Repetido = null);

/// <summary>Un cliente en la lista de Facturar.</summary>
public record ClienteOpcion(int Id, string Nombre, string Telefono);

/// <summary>
/// Clientes (HU-104). Los registra cualquiera que facture (RN-62); los editan el cajero y el administrador, y solo el administrador
/// los da de baja o los reactiva. Un cliente no se borra, y cambiar su nombre no cambia las facturas ya emitidas.
/// </summary>
public class ClienteService(AppDbContext db, TimeProvider clock)
{
    public const string SoloAdministrador = "Solo el administrador puede dar de baja o reactivar clientes.";
    public const string SinPermiso = "Su rol no puede administrar clientes.";
    public const string NoExiste = "El cliente no existe.";
    /// <summary>Clave del error que se resuelve confirmando que es otra persona (CL-75).</summary>
    public const string TelefonoRepetido = "TelefonoRepetido";

    private static bool PuedeRegistrar(Rol rol) => rol is Rol.Administrador or Rol.Cajero or Rol.Lavador;
    private static bool PuedeEditar(Rol rol) => rol is Rol.Administrador or Rol.Cajero;

    public async Task<List<Cliente>> ListarAsync(bool conBajas = false) =>
        Ordenar(await db.Clientes.AsNoTracking().Where(c => conBajas || c.Activo).ToListAsync(), c => c.Nombre, c => c.Id);

    /// <summary>
    /// Los clientes que se pueden elegir al facturar. Al lavador le basta el final del teléfono para distinguir a dos con el mismo
    /// nombre: no recibe el número completo (RN-62).
    /// </summary>
    public async Task<List<ClienteOpcion>> OpcionesAsync(Rol rol)
    {
        var filas = await db.Clientes.AsNoTracking().Where(c => c.Activo).Select(c => new { c.Id, c.Nombre, c.Telefono }).ToListAsync();
        return Ordenar(filas.Select(c => new ClienteOpcion(c.Id, c.Nombre, rol == Rol.Lavador ? "termina en " + c.Telefono[^4..] : c.Telefono)), c => c.Nombre, c => c.Id);
    }

    public Task<Cliente?> ObtenerAsync(int id) => db.Clientes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);

    /// <param name="otraPersona">Confirma que, aunque el teléfono ya esté registrado, se trata de otra persona.</param>
    public async Task<ClienteGuardado> RegistrarAsync(string? nombre, string? telefono, string? documento, string actor, Rol rol, bool otraPersona = false)
    {
        var r = new Resultado();
        if (!PuedeRegistrar(rol)) return new(r.Error("General", SinPermiso));
        var (n, tel, doc, repetido) = await ValidarAsync(r, nombre, telefono, documento, otraPersona);
        if (!r.Ok) return new(r, Repetido: repetido);

        var cliente = new Cliente { Nombre = n, Telefono = tel!, Documento = doc, RegistradoPor = actor, FechaUtc = clock.GetUtcNow().UtcDateTime };
        try
        {
            await db.EnTransaccionAsync(async tx =>
            {
                db.ChangeTracker.Clear();
                cliente.Id = 0; // el bloque puede repetirse
                db.Clientes.Add(cliente);
                await db.SaveChangesAsync();
                db.AuditLogs.Add(Bitacora(actor, "Cliente.Registrar", cliente.Id, null, Snapshot(cliente)));
                await db.SaveChangesAsync();
                await tx.CommitAsync();
                return true;
            });
        }
        catch (DbUpdateException) { return new(r.Error("Documento", MensajeDocumentoRepetido(null))); } // otro usuario lo registró a la vez
        return new(r, cliente.Id);
    }

    public async Task<ClienteGuardado> EditarAsync(int id, string? nombre, string? telefono, string? documento, string actor, Rol rol, bool otraPersona = false)
    {
        var r = new Resultado();
        if (!PuedeEditar(rol)) return new(r.Error("General", SinPermiso));
        var cliente = await db.Clientes.FirstOrDefaultAsync(c => c.Id == id);
        if (cliente is null) return new(r.Error("General", NoExiste));
        var (n, tel, doc, repetido) = await ValidarAsync(r, nombre, telefono, documento, otraPersona, cliente);
        if (!r.Ok) return new(r, id, repetido);
        if (cliente.Nombre == n && cliente.Telefono == tel && cliente.Documento == doc) return new(r, id); // sin cambios no hay registro

        var anterior = Snapshot(cliente);
        (cliente.Nombre, cliente.Telefono, cliente.Documento) = (n, tel!, doc);
        db.AuditLogs.Add(Bitacora(actor, "Cliente.Modificar", id, anterior, Snapshot(cliente)));
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return new(r.Error("Documento", MensajeDocumentoRepetido(null)), id); }
        return new(r, id);
    }

    public async Task<Resultado> CambiarEstadoAsync(int id, bool activo, string actor, Rol rol)
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return r.Error("General", SoloAdministrador);
        var cliente = await db.Clientes.FirstOrDefaultAsync(c => c.Id == id);
        if (cliente is null) return r.Error("General", NoExiste);
        if (cliente.Activo == activo) return r;
        var anterior = Snapshot(cliente);
        cliente.Activo = activo;
        db.AuditLogs.Add(Bitacora(actor, activo ? "Cliente.Reactivar" : "Cliente.DarDeBaja", id, anterior, Snapshot(cliente)));
        await db.SaveChangesAsync();
        return r;
    }

    private async Task<(string Nombre, string? Telefono, string? Documento, Cliente? Repetido)> ValidarAsync(
        Resultado r, string? nombre, string? telefono, string? documento, bool otraPersona, Cliente? actual = null)
    {
        var n = string.Join(' ', (nombre ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (n.Length == 0) r.Error("Nombre", "El nombre del cliente es obligatorio.");
        else if (n.Length > 100) r.Error("Nombre", "El nombre no puede pasar de 100 caracteres.");
        else if (Igual(n, FacturaService.ClienteGeneral)) r.Error("Nombre", "«Cliente general» es para las facturas sin cliente. Escriba el nombre de la persona o del negocio.");
        if (!Contacto.TryTelefono(telefono, out var tel)) r.Error("Telefono", Contacto.MensajeTelefono);
        else if (tel is null) r.Error("Telefono", "El teléfono del cliente es obligatorio.");
        if (!Contacto.TryDocumento(documento, out var doc)) r.Error("Documento", Contacto.MensajeDocumento);
        if (!r.Ok) return (n, tel, doc, null);

        var id = actual?.Id ?? 0;
        if (doc is not null && await db.Clientes.AsNoTracking().FirstOrDefaultAsync(c => c.Id != id && c.Documento == doc) is { } mismo)
        {
            r.Error("Documento", MensajeDocumentoRepetido(mismo));
            return (n, tel, doc, mismo);
        }
        // El teléfono repetido avisa: dos fichas de la misma persona repartirían lo que debe (CL-75).
        if (actual?.Telefono == tel && Igual(actual?.Nombre ?? "", n)) return (n, tel, doc, null);
        var conTelefono = await db.Clientes.AsNoTracking().Where(c => c.Id != id && c.Telefono == tel).OrderByDescending(c => c.Activo).ThenBy(c => c.Id).ToListAsync();
        if (conTelefono.FirstOrDefault(c => Igual(c.Nombre, n)) is { } repetido)
        {
            r.Error("Telefono", $"«{repetido.Nombre}» ya está registrado con ese teléfono{(repetido.Activo ? "." : " y está dado de baja: el administrador puede reactivarlo.")}");
            return (n, tel, doc, repetido);
        }
        if (conTelefono.Count > 0 && !otraPersona)
        {
            r.Error(TelefonoRepetido, $"Ese teléfono ya es de «{conTelefono[0].Nombre}». Si es otra persona que lo comparte, márquelo abajo para continuar.");
            return (n, tel, doc, conTelefono[0]);
        }
        return (n, tel, doc, null);
    }

    private static string MensajeDocumentoRepetido(Cliente? c) =>
        c is null ? "Esa cédula o RNC ya está registrada con otro cliente." : $"Esa cédula o RNC ya es de «{c.Nombre}»{(c.Activo ? "." : ", que está dado de baja.")}";

    /// <summary>Sin distinguir mayúsculas ni acentos: «Juan Pérez» y «juan perez» son el mismo nombre.</summary>
    private static bool Igual(string a, string b) =>
        CultureInfo.InvariantCulture.CompareInfo.Compare(a, b, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) == 0;

    private static List<T> Ordenar<T>(IEnumerable<T> filas, Func<T, string> nombre, Func<T, int> id) =>
        filas.OrderBy(nombre, StringComparer.CurrentCultureIgnoreCase).ThenBy(id).ToList();

    private static string Snapshot(Cliente c) => JsonSerializer.Serialize(new { nombre = c.Nombre, telefono = c.Telefono, documento = c.Documento, activo = c.Activo });

    private AuditLog Bitacora(string actor, string accion, int id, string? anterior, string? nuevo) =>
        AuditLog.Nuevo(clock.GetUtcNow().UtcDateTime, actor, accion, "Cliente", id.ToString(), anterior, nuevo);
}

/// <summary>Lo escrito en el formulario de un cliente (Pages/Clientes/_Campos.cshtml).</summary>
public record CamposCliente(string? Nombre, string? Telefono, string? Documento, bool OtraPersona, bool PreguntarOtraPersona);
