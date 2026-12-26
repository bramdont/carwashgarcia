using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Services;

/// <summary>Lee los parámetros de la tabla Configuracion; nada de esto vive en el código (RNF-19).</summary>
public class ConfiguracionService(AppDbContext db)
{
    public const string MaxIntentos = "Login.MaxIntentos";
    public const string BloqueoMinutos = "Login.BloqueoMinutos";
    public const string SesionAdministradorMinutos = "Sesion.Administrador.Minutos";
    public const string SesionLavadorMinutos = "Sesion.Lavador.Minutos";
    /// <summary>Si los lavadores ven montos en su portal (RF-95, HU-66). Global; por omisión, no.</summary>
    public const string LavadoresVenMontos = "Lavador.VerMontos";
    /// <summary>Días de plazo que se proponen al facturar a crédito (RF-226).</summary>
    public const string CreditoDias = "Credito.Dias";

    /// <summary>Valores iniciales; solo los usa el seeder cuando la clave no existe.</summary>
    public static readonly IReadOnlyDictionary<string, string> ValoresIniciales = new Dictionary<string, string>
    {
        [MaxIntentos] = "10",
        [BloqueoMinutos] = "60",
        [SesionAdministradorMinutos] = "30",
        [SesionLavadorMinutos] = "15",
        [LavadoresVenMontos] = "false",
        [CreditoDias] = "30",
    };

    public async Task<int> ObtenerEnteroAsync(string clave)
    {
        var valor = await db.Configuraciones.AsNoTracking()
            .Where(c => c.Clave == clave).Select(c => c.Valor).FirstOrDefaultAsync();
        if (valor is null || !int.TryParse(valor, out var n) || n <= 0)
            throw new InvalidOperationException($"Falta el parámetro de configuración válido '{clave}'.");
        return n;
    }

    /// <summary>Parámetro sí/no; si falta o no es válido vale <paramref name="porOmision"/>.</summary>
    public async Task<bool> ObtenerBoolAsync(string clave, bool porOmision = false)
    {
        var valor = await db.Configuraciones.AsNoTracking().Where(c => c.Clave == clave).Select(c => c.Valor).FirstOrDefaultAsync();
        return bool.TryParse(valor, out var b) ? b : porOmision;
    }

    /// <summary>Minutos de inactividad permitidos para el rol; null = la sesión no expira (cajero, CL-37).</summary>
    public async Task<int?> MinutosInactividadAsync(Rol rol) => rol switch
    {
        Rol.Administrador => await ObtenerEnteroAsync(SesionAdministradorMinutos),
        Rol.Lavador => await ObtenerEnteroAsync(SesionLavadorMinutos),
        _ => null,
    };
}
