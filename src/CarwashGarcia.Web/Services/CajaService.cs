using System.Text.Json;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

/// <summary>Modelo de la tarjeta de estado de caja de los paneles: la apertura vigente, o null si está cerrada.</summary>
public record EstadoCaja(AperturaCaja? Apertura);

/// <summary>El cierre del turno anterior, como referencia para escribir el fondo del siguiente (RF-180).</summary>
public record TurnoAnterior(Turno Turno, decimal ConteoFisico, string Cajero, DateTime FechaEnvioUtc, EstadoCierre Estado);

/// <summary>El turno que se abriría ahora y el último que se cerró, o null si aún no hay cierres.</summary>
public record TurnoSiguiente(Turno Turno, TurnoAnterior? Anterior);

/// <summary>
/// Apertura de caja (EP-04). El cajero abre la caja con un fondo inicial de efectivo antes de facturar.
/// Solo puede haber una apertura abierta; la siguiente se permite cuando se envía el cierre de la actual (RN-26). Cada apertura
/// es un turno, y puede haber varias el mismo día (HU-90).
/// El administrador tiene los permisos del cajero (RN-41) y factura sobre la misma apertura (RN-21).
/// </summary>
public class CajaService(AppDbContext db, TimeProvider clock)
{
    public const string SinPermiso = "Su rol no puede abrir la caja.";
    /// <summary>Lo que muestra la opción Facturar cuando no hay caja abierta (HU-25 criterio 1, CL-19).</summary>
    public const string CajaCerrada = "No hay una caja abierta. Abra la caja para poder facturar.";
    /// <summary>Para el lavador, que factura pero no abre la caja (RN-52).</summary>
    public const string CajaCerradaLavador = "No hay una caja abierta. Pida al cajero o al administrador que la abra para poder facturar.";
    public const string MensajeFondo = "Escriba el fondo inicial en RD$: 0 o más, de hasta RD$9,999,999.99 y con máximo 2 decimales.";

    private static bool PuedeAbrir(Rol rol) => rol is Rol.Administrador or Rol.Cajero;

    /// <summary>La apertura abierta, o null si la caja está cerrada.</summary>
    public Task<AperturaCaja?> VigenteAsync() =>
        db.Aperturas.AsNoTracking().FirstOrDefaultAsync(a => a.Estado == EstadoApertura.Abierta);

    /// <summary>El turno de una apertura.</summary>
    public async Task<Turno> TurnoAsync(int aperturaId) => (await Turnos.DeAsync(db, [aperturaId]))[aperturaId];

    /// <summary>Qué turno se abriría ahora y cuánto efectivo se contó al cerrar el anterior (RF-180).</summary>
    public async Task<TurnoSiguiente> SiguienteAsync()
    {
        var c = await db.Cierres.AsNoTracking().OrderByDescending(x => x.AperturaId).ThenByDescending(x => x.Id).FirstOrDefaultAsync();
        return new TurnoSiguiente(await Turnos.SiguienteAsync(db, clock.GetUtcNow().UtcDateTime),
            c is null ? null : new TurnoAnterior(await TurnoAsync(c.AperturaId), c.ConteoFisico, c.Cajero, c.FechaEnvioUtc, c.Estado));
    }

    /// <summary>
    /// Punto de enlace para facturación (EP-05, HU-25): la apertura a la que pertenece toda factura nueva,
    /// o null con el aviso que debe mostrar Facturar. Cajero y administrador usan la misma apertura.
    /// </summary>
    public async Task<(AperturaCaja? Apertura, string? Aviso)> AperturaParaFacturarAsync()
    {
        var vigente = await VigenteAsync();
        return (vigente, vigente is null ? CajaCerrada : null);
    }

    /// <summary>Abre la caja con el fondo inicial (HU-24). Rechaza abrir si ya hay una apertura abierta (CL-35).</summary>
    public async Task<Resultado> AbrirAsync(string? fondoInicial, string actor, Rol rol)
    {
        var r = new Resultado();
        if (!PuedeAbrir(rol)) return r.Error("General", SinPermiso);
        if (!Dinero.TryParse(fondoInicial, out var fondo, permitirCero: true)) r.Error("Fondo", MensajeFondo);
        if (!r.Ok) return r;

        var vigente = await VigenteAsync();
        if (vigente is not null) return r.Error("General", YaAbierta(vigente));

        try
        {
            await db.EnTransaccionAsync(async tx =>
            {
                var apertura = new AperturaCaja { FechaUtc = clock.GetUtcNow().UtcDateTime, Usuario = actor, FondoInicial = fondo };
                db.Aperturas.Add(apertura);
                await db.SaveChangesAsync();
                db.AuditLogs.Add(AuditLog.Nuevo(apertura.FechaUtc, actor, "Caja.Abrir", "Caja", apertura.Id.ToString(), null,
                    JsonSerializer.Serialize(new { fondoInicial = fondo, usuario = actor })));
                await db.SaveChangesAsync();
                await tx.CommitAsync();
                return true;
            });
        }
        catch (DbUpdateException)
        {
            // Otro usuario abrió la caja justo antes: el índice único de la base lo impide.
            db.ChangeTracker.Clear();
            var otra = await VigenteAsync();
            return r.Error("General", otra is null ? "No se pudo abrir la caja; intente de nuevo." : YaAbierta(otra));
        }
        return r;
    }

    private static string YaAbierta(AperturaCaja a) =>
        $"Ya hay una caja abierta por {a.Usuario} desde el {a.FechaUtc.ToLocalTime():dd/MM/yyyy HH:mm}. " +
        "No se puede abrir otra hasta que se envíe su cierre.";
}
