namespace CarwashGarcia.Web.Services;

/// <summary>
/// Atajo de periodo: los días cuentan el de hoy (RN-40); los meses van desde el mismo día de hace N meses (S-35). Con
/// <paramref name="MesCalendario"/> es un mes del calendario: 0 = el mes actual hasta hoy, 1 = el mes anterior completo (RF-162).
/// </summary>
public record AtajoPeriodo(string Clave, string Texto, int Dias = 0, int Meses = 0, int? MesCalendario = null)
{
    public Periodo Aplicar(DateOnly hoy)
    {
        if (MesCalendario is { } atras)
        {
            var inicio = new DateOnly(hoy.Year, hoy.Month, 1).AddMonths(-atras);
            return new(inicio, atras == 0 ? hoy : inicio.AddMonths(1).AddDays(-1));
        }
        return new(Meses > 0 ? hoy.AddMonths(-Meses) : hoy.AddDays(-(Dias - 1)), hoy);
    }
}

/// <summary>
/// Rango de fechas en días locales, ambos incluidos. Es el componente común del pago a lavadores (HU-54) y del historial del
/// lavador (HU-62): mismas reglas, mismos atajos y el mismo selector (Pages/Shared/_SelectorPeriodo.cshtml).
/// </summary>
public record Periodo(DateOnly Desde, DateOnly Hasta)
{
    public const string RangoInvalido = "La fecha de inicio no puede ser posterior a la final.";

    public static readonly AtajoPeriodo Dias7 = new("7d", "7 días", Dias: 7);
    public static readonly AtajoPeriodo Dias15 = new("15d", "15 días", Dias: 15);
    public static readonly AtajoPeriodo Dias30 = new("30d", "30 días", Dias: 30);
    public static readonly AtajoPeriodo Meses3 = new("3m", "3 meses", Meses: 3);
    public static readonly AtajoPeriodo Meses6 = new("6m", "6 meses", Meses: 6);

    /// <summary>Atajos del pago a lavadores (RF-78).</summary>
    public static readonly AtajoPeriodo[] AtajosPago = [Dias7, Dias15, Dias30];
    /// <summary>Atajos del historial del lavador (RF-91).</summary>
    public static readonly AtajoPeriodo[] AtajosHistorial = [Dias7, Dias15, Dias30, Meses3, Meses6];

    public static readonly AtajoPeriodo MesActual = new("mes", "Mes actual", MesCalendario: 0);
    public static readonly AtajoPeriodo MesAnterior = new("mesant", "Mes anterior", MesCalendario: 1);
    /// <summary>Atajos del módulo de reportes (RF-162); el periodo por defecto es <see cref="Dias7"/>.</summary>
    public static readonly AtajoPeriodo[] AtajosReportes = [Dias7, Dias15, Dias30, MesActual, MesAnterior];

    public static DateOnly Hoy(TimeProvider clock) => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime.ToLocalTime());

    public bool Valido => Desde <= Hasta; // CL-22

    /// <summary>Inicio del primer día, en UTC.</summary>
    public DateTime DesdeUtc => DateTime.SpecifyKind(Desde.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime();
    /// <summary>Inicio del día siguiente al último, en UTC (límite exclusivo).</summary>
    public DateTime HastaExclusivoUtc => DateTime.SpecifyKind(Hasta.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime();

    public string Texto => Desde == Hasta ? Desde.ToString("dd/MM/yyyy") : $"{Desde:dd/MM/yyyy} – {Hasta:dd/MM/yyyy}";

    /// <summary>
    /// El periodo que pidió el usuario: un atajo tiene prioridad sobre las fechas; si falta una fecha se usa
    /// <paramref name="porDefecto"/> sobre hoy. Un atajo que no está entre los permitidos se ignora.
    /// </summary>
    public static Periodo Resolver(DateOnly? desde, DateOnly? hasta, string? atajo, AtajoPeriodo[] permitidos, AtajoPeriodo porDefecto, DateOnly hoy)
    {
        if (!string.IsNullOrWhiteSpace(atajo) && permitidos.FirstOrDefault(a => a.Clave == atajo) is { } elegido) return elegido.Aplicar(hoy);
        var omision = porDefecto.Aplicar(hoy);
        return new Periodo(desde ?? omision.Desde, hasta ?? omision.Hasta);
    }

    /// <summary>El atajo que corresponde exactamente a este periodo, para resaltarlo en el selector.</summary>
    public string? AtajoActivo(AtajoPeriodo[] atajos, DateOnly hoy) => atajos.FirstOrDefault(a => a.Aplicar(hoy) == this)?.Clave;
}

/// <summary>Modelo del selector de periodo compartido.</summary>
public record SelectorPeriodo(Periodo Periodo, AtajoPeriodo[] Atajos, string? AtajoActivo, string? Error = null);
