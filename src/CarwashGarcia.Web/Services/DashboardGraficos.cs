using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

/// <summary>Un método de pago en DSH-08, o «A crédito» si <paramref name="Metodo"/> es null: su monto en el periodo y su porcentaje con 1 decimal (HU-83, HU-111).</summary>
public record VentaPorMetodo(MetodoPago? Metodo, string Nombre, decimal Monto, decimal Porcentaje);

/// <summary>Un lavador en DSH-09: lavadas del periodo y valor de pago generado con ellas (HU-84).</summary>
public record LavadasDeLavador(int LavadorId, string Nombre, bool Activo, int Lavadas, decimal ValorPago);

/// <summary>Un cierre en DSH-10: fecha de su apertura, cajero, total, diferencia y estado (HU-85).</summary>
public record CierreReciente(int CierreId, int AperturaId, Turno Turno, DateTime AperturaUtc, string Cajero, decimal TotalGeneral,
    decimal Diferencia, EstadoCierre Estado, bool Atrasado);

/// <summary>DSH-11: la ganancia bruta del periodo elegido y la de cada barra; con el periodo Hoy, las barras son 7 días (HU-92).</summary>
public record MargenDeGanancia(Ganancia Periodo, List<GananciaDia> Dias);

/// <summary>
/// Lo que dibujan DSH-07 a DSH-11. <see cref="VentasDiarias"/> son 7 días con el periodo Hoy (el último es hoy) y los días del
/// periodo con 7 o 30 días (HU-82 CA-2).
/// </summary>
public record GraficosDashboard(List<VentasDia> VentasDiarias, List<VentaPorMetodo> PorMetodo, List<LavadasDeLavador> PorLavador,
    List<CierreReciente> Cierres, MargenDeGanancia Margen);

/// <summary>
/// Datos de los gráficos y de la tabla de cierres del dashboard (EP-13, HU-82 a HU-85 y HU-92). Solo consulta y se calcula al momento
/// (S-57). Las ventas salen del servicio único <see cref="VentasService"/> (RNF-33), así que la suma de las barras de DSH-07 y la
/// de los métodos de DSH-08 dan lo mismo que DSH-01; las lavadas de DSH-09 suman lo mismo que DSH-02.
/// </summary>
public static class DashboardGraficos
{
    public const int DiasConPeriodoHoy = 7;
    public const int CierresRecientes = 5;

    public static readonly (MetodoPago Metodo, string Nombre)[] Metodos =
        [(MetodoPago.Efectivo, "Efectivo"), (MetodoPago.Tarjeta, "Tarjeta"), (MetodoPago.Transferencia, "Transferencia")];

    public static async Task<GraficosDashboard> CalcularAsync(AppDbContext db, TimeProvider clock, PeriodoDashboard opcion,
        Periodo rango, DateOnly hoy, ResumenVentas resumen)
    {
        var ventas = new VentasService(db);
        var barras = opcion.Dias == 1 ? new Periodo(hoy.AddDays(-(DiasConPeriodoHoy - 1)), hoy) : rango;
        var diarias = opcion.Dias == 1 ? await ventas.PorDiaAsync(barras) : resumen.Dias;
        var ganancias = await ventas.GananciaPorDiaAsync(barras);
        var delPeriodo = Ganancia.Sumar(ganancias.Where(g => g.Dia >= rango.Desde && g.Dia <= rango.Hasta).Select(g => g.Ganancia).ToList());
        var t = resumen.Totales;
        return new GraficosDashboard(diarias, PorMetodo(t.Efectivo, t.Tarjeta, t.Transferencia, t.Credito),
            await PorLavadorAsync(db, ventas, rango), await CierresAsync(db, clock),
            new MargenDeGanancia(delPeriodo, ganancias));
    }

    /// <summary>
    /// DSH-08: los tres métodos, siempre en el orden Efectivo, Tarjeta, Transferencia, con su porcentaje por el método del resto
    /// mayor a 1 decimal (HU-83 CA-3, v15): cada porcentaje se trunca a 1 decimal y las décimas que faltan para 100.0% van, de una
    /// en una, a los de mayor resto; si empatan, al de mayor monto y luego en el orden de los métodos. Sin ventas, todos en 0.0%.
    /// «A crédito» aparece al final solo si hubo ventas a crédito en el periodo (RF-238).
    /// </summary>
    public static List<VentaPorMetodo> PorMetodo(decimal efectivo, decimal tarjeta, decimal transferencia, decimal credito = 0m)
    {
        List<(MetodoPago? Metodo, string Nombre, decimal Monto)> partes = [.. Metodos.Zip([efectivo, tarjeta, transferencia], (m, monto) => ((MetodoPago?)m.Metodo, m.Nombre, monto))];
        if (credito > 0) partes.Add((null, "A crédito", credito));
        var porcentajes = PorcentajesRestoMayor(partes.Select(p => p.Monto).ToList());
        return partes.Select((p, i) => new VentaPorMetodo(p.Metodo, p.Nombre, Dinero.DosDecimales(p.Monto), porcentajes[i])).ToList();
    }

    /// <summary>Porcentajes con 1 decimal que suman exactamente 100.0 (o todos 0.0 si el total es 0), por el resto mayor.</summary>
    public static decimal[] PorcentajesRestoMayor(IReadOnlyList<decimal> montos)
    {
        var total = montos.Sum();
        if (total <= 0) return montos.Select(_ => 0.0m).ToArray();

        // Se trabaja en décimas de punto porcentual: 100.0% = 1000 décimas.
        var exactas = montos.Select(m => m * 1000m / total).ToArray();
        var decimas = exactas.Select(e => (int)Math.Floor(e)).ToArray();
        var faltan = 1000 - decimas.Sum();
        var orden = Enumerable.Range(0, montos.Count)
            .OrderByDescending(i => exactas[i] - decimas[i])
            .ThenByDescending(i => montos[i])
            .ThenBy(i => i)
            .ToList();
        for (var k = 0; k < faltan; k++) decimas[orden[k % orden.Count]]++;
        return decimas.Select(d => d / 10.0m).ToArray();
    }

    /// <summary>
    /// DSH-09: lavadas de facturas no canceladas del periodo por lavador, de mayor a menor (empate por nombre), con el valor de
    /// pago congelado de esas lavadas (HU-84). Incluye a los inactivos, marcados; los que no tienen lavadas no aparecen.
    /// </summary>
    public static async Task<List<LavadasDeLavador>> PorLavadorAsync(AppDbContext db, VentasService ventas, Periodo rango)
    {
        // Se suma en memoria: SQLite no suma decimales en la base.
        var filas = await (from l in db.FacturaLavadas.AsNoTracking()
                           join f in ventas.DelPeriodo(rango) on l.FacturaId equals f.Id
                           select new { l.LavadorId, l.ValorPago }).ToListAsync();
        var ids = filas.Select(f => f.LavadorId).Distinct().ToList();
        var lavadores = await db.Usuarios.AsNoTracking().Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.Nombre, u.Activo }).ToDictionaryAsync(u => u.Id);
        return filas.GroupBy(f => f.LavadorId)
            .Select(g =>
            {
                var u = lavadores.GetValueOrDefault(g.Key);
                return new LavadasDeLavador(g.Key, u?.Nombre ?? $"Lavador {g.Key}", u?.Activo ?? false, g.Count(),
                    Dinero.DosDecimales(g.Sum(x => x.ValorPago)));
            })
            .OrderByDescending(x => x.Lavadas).ThenBy(x => x.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// DSH-10: los 5 cierres más recientes, con la fecha de su apertura y el nombre del cajero. Un cierre rechazado y su cierre
    /// rehecho son filas distintas (CL-53); «atrasado» es el de RF-141 (pendiente con más de 24 h desde su primer envío).
    /// </summary>
    public static async Task<List<CierreReciente>> CierresAsync(AppDbContext db, TimeProvider clock)
    {
        var filas = await new CierreService(db, clock).RecientesAsync(CierresRecientes);
        var aperturas = filas.Select(f => f.AperturaId).Distinct().ToList();
        var fechas = await db.Aperturas.AsNoTracking().Where(a => aperturas.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => a.FechaUtc);
        var usuarios = filas.Select(f => f.Cajero).Distinct().ToList();
        var nombres = await db.Usuarios.AsNoTracking().Where(u => usuarios.Contains(u.NombreUsuario))
            .ToDictionaryAsync(u => u.NombreUsuario, u => u.Nombre);
        return filas.Select(f => new CierreReciente(f.CierreId, f.AperturaId, f.Turno, fechas.GetValueOrDefault(f.AperturaId, f.FechaEnvioUtc),
                nombres.GetValueOrDefault(f.Cajero) is { Length: > 0 } n ? n : f.Cajero,
                f.TotalGeneral, f.Diferencia, f.Estado, f.Atrasado))
            .ToList();
    }
}
