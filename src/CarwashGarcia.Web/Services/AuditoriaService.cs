using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

/// <summary>Filtros de la consulta de la bitácora (HU-70 criterio 2). Las fechas son días en hora local, ambos incluidos.</summary>
public record FiltroBitacora(DateOnly? Desde = null, DateOnly? Hasta = null, string? Usuario = null, string? Accion = null, string? Entidad = null);

/// <summary>Una página de registros de la bitácora, del más reciente al más antiguo.</summary>
public record PaginaBitacora(List<AuditLog> Registros, int Pagina, int TotalRegistros)
{
    public int TotalPaginas => Math.Max(1, (int)Math.Ceiling(TotalRegistros / (double)AuditoriaService.TamanoPagina));
    public bool HayAnterior => Pagina > 1;
    public bool HaySiguiente => Pagina < TotalPaginas;
}

/// <summary>
/// Consulta de la bitácora de auditoría (EP-11, HU-70). Es exclusiva del administrador (criterio 1) y de solo lectura:
/// este servicio no ofrece ninguna forma de modificar ni borrar registros (criterio 3, RNF-16). Los registros los escribe
/// cada servicio en la misma transacción de su operación (HU-68, HU-69).
/// </summary>
public class AuditoriaService(AppDbContext db)
{
    public const string SoloAdministrador = "Solo el administrador puede consultar la bitácora.";
    public const string RangoInvalido = "La fecha inicial no puede ser posterior a la final.";
    public const int TamanoPagina = 50;

    private static readonly JsonSerializerOptions SinEscapes = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// Valor anterior o nuevo tal como se lee en pantalla: los servicios guardan JSON con los acentos escapados
    /// («Auditor\u00EDa»); aquí se muestran como texto normal («Auditoría»). El registro guardado no cambia. Si el valor no
    /// es JSON se devuelve igual. Razor codifica el resultado al mostrarlo, así que quitar los escapes no abre inyección de HTML.
    /// </summary>
    public static string? Legible(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor)) return valor;
        try
        {
            using var doc = JsonDocument.Parse(valor);
            return JsonSerializer.Serialize(doc.RootElement, SinEscapes);
        }
        catch (JsonException) { return valor; }
    }

    /// <summary>
    /// Registros que cumplen los filtros, paginados. Usuario se busca por coincidencia parcial y sin distinguir mayúsculas;
    /// acción y entidad deben coincidir exactamente (se eligen de las listas de <see cref="OpcionesAsync"/>).
    /// </summary>
    public async Task<(Resultado Resultado, PaginaBitacora Pagina)> ConsultarAsync(FiltroBitacora filtro, int pagina, Rol rol)
    {
        var r = new Resultado();
        var vacia = new PaginaBitacora([], 1, 0);
        // El servicio verifica el rol por su cuenta, además de la autorización por URL.
        if (rol != Rol.Administrador) return (r.Error("General", SoloAdministrador), vacia);
        if (filtro.Desde is { } d && filtro.Hasta is { } h && d > h) return (r.Error("General", RangoInvalido), vacia);

        var q = db.AuditLogs.AsNoTracking().AsQueryable();
        if (filtro.Desde is { } desde) { var u = ALocalUtc(desde); q = q.Where(a => a.FechaUtc >= u); }
        if (filtro.Hasta is { } hasta) { var u = ALocalUtc(hasta.AddDays(1)); q = q.Where(a => a.FechaUtc < u); }
        if (Limpiar(filtro.Usuario) is { } usuario)
        {
            var t = usuario.ToLowerInvariant();
            q = q.Where(a => a.Usuario.ToLower().Contains(t));
        }
        if (Limpiar(filtro.Accion) is { } accion) q = q.Where(a => a.Accion == accion);
        if (Limpiar(filtro.Entidad) is { } entidad) q = q.Where(a => a.Entidad == entidad);

        var total = await q.CountAsync();
        var paginas = Math.Max(1, (int)Math.Ceiling(total / (double)TamanoPagina));
        var actual = Math.Clamp(pagina, 1, paginas);
        var registros = await q.OrderByDescending(a => a.FechaUtc).ThenByDescending(a => a.Id)
            .Skip((actual - 1) * TamanoPagina).Take(TamanoPagina).ToListAsync();
        return (r, new PaginaBitacora(registros, actual, total));
    }

    /// <summary>Acciones y entidades registradas hasta ahora, para las listas de los filtros.</summary>
    public async Task<(List<string> Acciones, List<string> Entidades)> OpcionesAsync()
    {
        var acciones = await db.AuditLogs.AsNoTracking().Select(a => a.Accion).Distinct().OrderBy(a => a).ToListAsync();
        var entidades = await db.AuditLogs.AsNoTracking().Select(a => a.Entidad).Distinct().OrderBy(e => e).ToListAsync();
        return (acciones, entidades);
    }

    private static string? Limpiar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private static DateTime ALocalUtc(DateOnly dia) =>
        DateTime.SpecifyKind(dia.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime();
}
