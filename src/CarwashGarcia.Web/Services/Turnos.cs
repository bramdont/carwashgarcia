using CarwashGarcia.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

/// <summary>El turno de caja que corresponde a una apertura: su orden entre las aperturas del mismo día (RF-178).</summary>
public record Turno(int Numero, DateOnly Dia)
{
    public string Etiqueta => $"Turno {Numero} · {Dia:dd/MM/yyyy}";
}

/// <summary>
/// Cada apertura de caja es un turno (HU-90). El número no se guarda: es el orden de la apertura dentro de su día local, así que
/// también vale para las aperturas anteriores a esta función. Un turno que pasa de medianoche es del día en que abrió (CL-55).
/// </summary>
public static class Turnos
{
    /// <summary>
    /// Los turnos de las aperturas indicadas, por número de apertura. Incluye también las demás aperturas de esos mismos días,
    /// que hacen falta para numerarlos.
    /// </summary>
    public static async Task<Dictionary<int, Turno>> DeAsync(AppDbContext db, IReadOnlyCollection<int> aperturas)
    {
        if (aperturas.Count == 0) return [];
        var fechas = await db.Aperturas.AsNoTracking().Where(a => aperturas.Contains(a.Id)).Select(a => a.FechaUtc).ToListAsync();
        if (fechas.Count == 0) return [];

        var dias = fechas.Select(VentasService.DiaLocal).ToHashSet();
        var (desde, hasta) = (new Periodo(dias.Min(), dias.Max()).DesdeUtc, new Periodo(dias.Min(), dias.Max()).HastaExclusivoUtc);
        var todas = await db.Aperturas.AsNoTracking().Where(a => a.FechaUtc >= desde && a.FechaUtc < hasta)
            .OrderBy(a => a.Id).Select(a => new { a.Id, a.FechaUtc }).ToListAsync();
        return todas.GroupBy(a => VentasService.DiaLocal(a.FechaUtc)).Where(g => dias.Contains(g.Key))
            .SelectMany(g => g.Select((a, i) => (a.Id, Turno: new Turno(i + 1, g.Key))))
            .ToDictionary(x => x.Id, x => x.Turno);
    }

    /// <summary>El turno que tendría una apertura hecha ahora.</summary>
    public static async Task<Turno> SiguienteAsync(AppDbContext db, DateTime ahoraUtc)
    {
        var hoy = VentasService.DiaLocal(ahoraUtc);
        var periodo = new Periodo(hoy, hoy);
        var (desde, hasta) = (periodo.DesdeUtc, periodo.HastaExclusivoUtc);
        return new Turno(await db.Aperturas.CountAsync(a => a.FechaUtc >= desde && a.FechaUtc < hasta) + 1, hoy);
    }
}
