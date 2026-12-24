using System.Text.Json;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

public enum EstadoLavada { Pendiente, Pagada, Cancelada }

/// <summary>
/// Una lavada vista desde el historial. <see cref="ValorPago"/> es null cuando quien consulta no puede ver montos;
/// el motivo solo existe para las canceladas (HU-67).
/// </summary>
public record LavadaHistorial(int FacturaLavadaId, int FacturaId, int FacturaNumero, DateTime FechaUtc, string Lavado, string Vehiculo,
    string? Placa, decimal? ValorPago, EstadoLavada Estado, string? MotivoCancelacion)
{
    public string FacturaFormato => FacturaNumero.ToString("D8");
}

/// <summary>
/// Lavadas de un lavador en un periodo (HU-95). <see cref="Lavadas"/> no cuenta las canceladas, igual que DSH-02 y DSH-09, y
/// <see cref="ValorPago"/> es la suma de su valor de pago.
/// </summary>
public record ResumenLavador(int LavadorId, string Nombre, bool Activo, int Pagadas, int Pendientes, int Canceladas, decimal ValorPago)
{
    public int Lavadas => Pagadas + Pendientes;
}

/// <summary>Un pago recibido (HU-65). Los montos son null si los lavadores no pueden verlos.</summary>
public record PagoRecibido(int Id, DateTime FechaUtc, DateOnly Desde, DateOnly Hasta, int Lavadas,
    decimal? MontoBruto, decimal? Descuentos, decimal? Reintegros, decimal? MontoNeto)
{
    public string PeriodoTexto => new Periodo(Desde, Hasta).Texto;
}

/// <summary>
/// Lo que ve el lavador en su portal. Los montos se dejan en null cuando el administrador no los habilitó (RN-39): así la
/// pantalla no puede mostrarlos aunque quisiera. La cantidad de lavadas pendientes se ve siempre (HU-63).
/// </summary>
public record PortalLavador(bool VerMontos, int LavadasPendientes, decimal? BrutoPendiente, decimal? DescuentosPendientes,
    decimal? ReintegrosPendientes, Periodo Periodo, List<LavadaHistorial> Lavadas, List<PagoRecibido> Pagos);

/// <summary>
/// Portal del lavador y consultas (EP-10). El lavador solo ve lo suyo: su identificador sale de la sesión, nunca de la
/// dirección (CL-30). El administrador consulta las lavadas de cualquier lavador, incluidas las canceladas con su motivo
/// (HU-67), y decide si los lavadores ven montos (HU-66).
/// </summary>
public class LavadorService(AppDbContext db, ConfiguracionService config, TimeProvider clock)
{
    public const string SoloLavador = "Esta consulta es del portal del lavador.";
    public const string SoloAdministrador = "Solo el administrador puede consultar las lavadas de un lavador y configurar la visibilidad de montos.";
    public const string LavadorNoExiste = "El lavador no existe.";

    public Task<bool> LavadoresVenMontosAsync() => config.ObtenerBoolAsync(ConfiguracionService.LavadoresVenMontos);

    // ---------- HU-66 ----------
    /// <summary>Activa o desactiva para todos los lavadores la visibilidad de montos. Aplica en la siguiente carga del portal y queda en la bitácora.</summary>
    public async Task<Resultado> CambiarVisibilidadMontosAsync(bool ver, string actor, Rol rol)
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return r.Error("General", SoloAdministrador);
        var clave = ConfiguracionService.LavadoresVenMontos;
        var fila = await db.Configuraciones.FirstOrDefaultAsync(c => c.Clave == clave);
        var anterior = fila?.Valor;
        var nuevo = ver ? "true" : "false";
        if (anterior == nuevo) return r; // nada que cambiar ni registrar
        if (fila is null) db.Configuraciones.Add(new Configuracion { Clave = clave, Valor = nuevo });
        else fila.Valor = nuevo;
        db.AuditLogs.Add(AuditLog.Nuevo(clock.GetUtcNow().UtcDateTime, actor, "Configuracion.Cambiar", "Configuracion", clave,
            anterior is null ? null : JsonSerializer.Serialize(new { valor = anterior }), JsonSerializer.Serialize(new { valor = nuevo })));
        await db.SaveChangesAsync();
        return r;
    }

    // ---------- Portal del lavador (HU-61 a HU-65) ----------
    /// <summary>El portal del lavador de la sesión: resumen, historial del periodo sin canceladas y pagos recibidos vigentes.</summary>
    public async Task<(Resultado Resultado, PortalLavador? Portal)> PortalAsync(int usuarioSesion, Rol rol, Periodo periodo)
    {
        var r = new Resultado();
        if (rol != Rol.Lavador) return (r.Error("General", SoloLavador), null);
        if (!periodo.Valido) return (r.Error("Periodo", Periodo.RangoInvalido), null);
        var ver = await LavadoresVenMontosAsync();

        // Pendientes de pago, sin importar el periodo: no pagadas y de facturas no canceladas (HU-63).
        var pendientes = await Pendientes(usuarioSesion).Select(l => l.ValorPago).ToListAsync();
        var descuentos = await db.DescuentosPendientes.AsNoTracking()
            .Where(d => d.LavadorId == usuarioSesion && d.Estado == EstadoAjuste.Pendiente).Select(d => d.Monto).ToListAsync();
        var reintegros = await db.ReintegrosPendientes.AsNoTracking()
            .Where(x => x.LavadorId == usuarioSesion && x.Estado == EstadoAjuste.Pendiente).Select(x => x.Monto).ToListAsync();

        var lavadas = await LavadasAsync(usuarioSesion, periodo, incluirCanceladas: false, conMontos: ver);
        var pagos = (await db.PagosLavador.AsNoTracking()
                .Where(p => p.LavadorId == usuarioSesion && p.Estado == EstadoPago.Vigente) // los revertidos no se listan (HU-65)
                .OrderByDescending(p => p.FechaUtc).ThenByDescending(p => p.Id)
                .Select(p => new { p.Id, p.FechaUtc, p.Desde, p.Hasta, Lavadas = p.Lavadas.Count, p.MontoBruto, p.DescuentosAplicados, p.ReintegrosAplicados, p.MontoNeto })
                .ToListAsync())
            .Select(p => ver
                ? new PagoRecibido(p.Id, p.FechaUtc, p.Desde, p.Hasta, p.Lavadas, p.MontoBruto, p.DescuentosAplicados, p.ReintegrosAplicados, p.MontoNeto)
                : new PagoRecibido(p.Id, p.FechaUtc, p.Desde, p.Hasta, p.Lavadas, null, null, null, null))
            .ToList();

        return (r, new PortalLavador(ver, pendientes.Count,
            ver ? pendientes.Sum() : null, ver ? descuentos.Sum() : null, ver ? reintegros.Sum() : null,
            periodo, lavadas, pagos));
    }

    // ---------- HU-67 ----------
    /// <summary>Todas las lavadas de un lavador en el periodo, pagadas, pendientes y canceladas (con motivo y factura). Solo el administrador.</summary>
    public async Task<(Resultado Resultado, List<LavadaHistorial> Lavadas)> LavadasDeLavadorAsync(int lavadorId, Periodo periodo, Rol rol)
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return (r.Error("General", SoloAdministrador), []);
        if (!periodo.Valido) return (r.Error("Periodo", Periodo.RangoInvalido), []);
        if (!await db.Usuarios.AnyAsync(u => u.Id == lavadorId && u.Rol == Rol.Lavador)) return (r.Error("LavadorId", LavadorNoExiste), []);
        return (r, await LavadasAsync(lavadorId, periodo, incluirCanceladas: true, conMontos: true));
    }

    // ---------- HU-95 ----------
    /// <summary>Cuántas lavadas hizo cada lavador en el periodo, de más a menos: lo que se ve antes de elegir uno. Solo el administrador.</summary>
    public async Task<(Resultado Resultado, List<ResumenLavador> Lavadores)> ResumenPorLavadorAsync(Periodo periodo, Rol rol)
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return (r.Error("General", SoloAdministrador), []);
        if (!periodo.Valido) return (r.Error("Periodo", Periodo.RangoInvalido), []);
        var (desde, hasta) = (periodo.DesdeUtc, periodo.HastaExclusivoUtc);
        var filas = await (from l in db.FacturaLavadas.AsNoTracking()
                           join f in db.Facturas.AsNoTracking() on l.FacturaId equals f.Id
                           join u in db.Usuarios.AsNoTracking() on l.LavadorId equals u.Id
                           where f.FechaUtc >= desde && f.FechaUtc < hasta
                           select new
                           {
                               u.Id, u.Nombre, u.Activo, l.ValorPago, Cancelada = f.Estado == EstadoFactura.Cancelada,
                               Pagada = db.PagoLavadorLavadas.Any(d => d.FacturaLavadaId == l.Id && d.Vigente),
                           }).ToListAsync();
        return (r, filas.GroupBy(x => new { x.Id, x.Nombre, x.Activo })
            .Select(g => new ResumenLavador(g.Key.Id, g.Key.Nombre, g.Key.Activo,
                g.Count(x => !x.Cancelada && x.Pagada), g.Count(x => !x.Cancelada && !x.Pagada), g.Count(x => x.Cancelada),
                g.Where(x => !x.Cancelada).Sum(x => x.ValorPago)))
            .OrderByDescending(x => x.Lavadas).ThenBy(x => x.Nombre).ToList());
    }

    // ---------- Soporte ----------
    private IQueryable<FacturaLavada> Pendientes(int lavadorId) =>
        from l in db.FacturaLavadas.AsNoTracking()
        where l.LavadorId == lavadorId
              && db.Facturas.Any(f => f.Id == l.FacturaId && f.Estado != EstadoFactura.Cancelada)
              && !db.PagoLavadorLavadas.Any(d => d.FacturaLavadaId == l.Id && d.Vigente)
        select l;

    /// <summary>Lavadas del lavador con factura dentro del periodo (la fecha de la lavada es la de su factura, S-14), de la más reciente a la más antigua.</summary>
    private async Task<List<LavadaHistorial>> LavadasAsync(int lavadorId, Periodo periodo, bool incluirCanceladas, bool conMontos)
    {
        var (desde, hasta) = (periodo.DesdeUtc, periodo.HastaExclusivoUtc);
        var filas = await (from l in db.FacturaLavadas.AsNoTracking()
                           where l.LavadorId == lavadorId
                           join f in db.Facturas.AsNoTracking() on l.FacturaId equals f.Id
                           where f.FechaUtc >= desde && f.FechaUtc < hasta && (incluirCanceladas || f.Estado != EstadoFactura.Cancelada)
                           orderby f.FechaUtc descending, l.Id descending
                           select new
                           {
                               l.Id, FacturaId = f.Id, f.Numero, f.FechaUtc, l.Lavado, l.Vehiculo, l.Placa, l.ValorPago,
                               Cancelada = f.Estado == EstadoFactura.Cancelada,
                               Pagada = db.PagoLavadorLavadas.Any(d => d.FacturaLavadaId == l.Id && d.Vigente),
                               Motivo = db.Cancelaciones.Where(c => c.FacturaId == f.Id).Select(c => c.Motivo).FirstOrDefault(),
                           }).ToListAsync();
        return filas.Select(x => new LavadaHistorial(x.Id, x.FacturaId, x.Numero, x.FechaUtc, x.Lavado, x.Vehiculo, x.Placa,
                conMontos ? x.ValorPago : null,
                x.Cancelada ? EstadoLavada.Cancelada : x.Pagada ? EstadoLavada.Pagada : EstadoLavada.Pendiente,
                x.Cancelada ? x.Motivo : null))
            .ToList();
    }
}
