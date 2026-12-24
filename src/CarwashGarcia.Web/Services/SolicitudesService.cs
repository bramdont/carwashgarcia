using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

public enum TipoSolicitud { Cancelacion, Cierre }

/// <summary>Estado de una solicitud o un cierre, igual para los dos tipos (HU-53 criterio 1).</summary>
public enum EstadoMiSolicitud { Pendiente, Aprobada, Rechazada }

/// <summary>
/// Una solicitud de cancelación o un cierre de caja enviado por el usuario de la sesión. <see cref="Id"/> es el de la factura
/// (cancelación) o el de la apertura (cierre), para enlazar al detalle. Fecha de resolución y quién resolvió son nulos mientras
/// está pendiente; el motivo es el que escribió el administrador al resolver, si lo hay.
/// </summary>
public record MiSolicitud(TipoSolicitud Tipo, int Id, string Referencia, DateTime FechaEnvioUtc, EstadoMiSolicitud Estado,
    DateTime? FechaResolucionUtc, string? ResueltoPor, string? Motivo);

/// <summary>Cuántas cancelaciones y cuántos cierres esperan la decisión del administrador (HU-52).</summary>
public record PendientesAdministrador(int Cancelaciones, int Cierres)
{
    public int Total => Cancelaciones + Cierres;
}

/// <summary>
/// EP-08: lo que el usuario envió al administrador y en qué quedó (HU-53), y los pendientes que el administrador debe atender
/// (HU-52). Solo consulta: aprobar y rechazar siguen en <see cref="CancelacionService"/> y <see cref="CierreService"/>.
/// </summary>
public class SolicitudesService(AppDbContext db)
{
    /// <summary>
    /// Las solicitudes de cancelación y los cierres que envió <paramref name="usuario"/>, del más reciente al más antiguo.
    /// Cada usuario ve solo lo suyo, también el administrador (CP-HU53-03); para ver los de todos está la bandeja.
    /// </summary>
    public async Task<List<MiSolicitud>> MiasAsync(string usuario)
    {
        var cancelaciones = (await (from s in db.SolicitudesCancelacion.AsNoTracking()
                                    where s.Solicitante == usuario
                                    join f in db.Facturas.AsNoTracking() on s.FacturaId equals f.Id
                                    select new { s.FacturaId, f.Numero, s.FechaUtc, s.Estado, s.FechaResolucionUtc, s.ResueltaPor, s.Motivo })
                .ToListAsync())
            .Select(x => new MiSolicitud(TipoSolicitud.Cancelacion, x.FacturaId, "Factura " + x.Numero.ToString("D8"), x.FechaUtc,
                x.Estado switch
                {
                    EstadoSolicitud.Aprobada => EstadoMiSolicitud.Aprobada,
                    EstadoSolicitud.Rechazada => EstadoMiSolicitud.Rechazada,
                    _ => EstadoMiSolicitud.Pendiente,
                },
                x.FechaResolucionUtc, x.ResueltaPor, Limpio(x.Motivo)));

        var enviados = await db.Cierres.AsNoTracking().Where(c => c.Cajero == usuario).ToListAsync();
        var turnos = await Turnos.DeAsync(db, enviados.Select(c => c.AperturaId).ToHashSet());
        var cierres = enviados
            .Select(c => new MiSolicitud(TipoSolicitud.Cierre, c.AperturaId, $"{turnos[c.AperturaId].Etiqueta} (apertura n.º {c.AperturaId})", c.FechaEnvioUtc,
                c.Estado switch
                {
                    EstadoCierre.Aprobado => EstadoMiSolicitud.Aprobada,
                    EstadoCierre.Rechazado => EstadoMiSolicitud.Rechazada,
                    _ => EstadoMiSolicitud.Pendiente,
                },
                c.FechaResolucionUtc, c.ResueltoPor, Limpio(c.MotivoRechazo)));

        return cancelaciones.Concat(cierres)
            .OrderByDescending(s => s.FechaEnvioUtc).ThenBy(s => s.Tipo).ThenByDescending(s => s.Id)
            .ToList();
    }

    /// <summary>Pendientes del administrador: solicitudes de cancelación y cierres de caja por aprobar (HU-52).</summary>
    public async Task<PendientesAdministrador> PendientesAsync() => new(
        await db.SolicitudesCancelacion.CountAsync(s => s.Estado == EstadoSolicitud.Pendiente),
        await db.Cierres.CountAsync(c => c.Estado == EstadoCierre.Pendiente));

    /// <summary>Texto del indicador para cada tipo, o null si no hay pendientes de ese tipo (HU-52, CP-HU52-01).</summary>
    public static string? TextoCancelaciones(int n) => n switch
    {
        <= 0 => null,
        1 => "1 solicitud de cancelación espera su decisión.",
        _ => $"{n} solicitudes de cancelación esperan su decisión.",
    };

    public static string? TextoCierres(int n) => n switch
    {
        <= 0 => null,
        1 => "1 cierre de caja espera su decisión.",
        _ => $"{n} cierres de caja esperan su decisión.",
    };

    private static string? Limpio(string? motivo) => string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
}
