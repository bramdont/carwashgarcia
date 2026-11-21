namespace CarwashGarcia.Web.Domain;

public enum Rol
{
    Administrador,
    Cajero,
    Lavador
}

/// <summary>Cuenta de usuario. Un único rol por cuenta; el borrado es lógico (Activo = false).</summary>
public class Usuario
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    /// <summary>Nombre de usuario único, almacenado en minúsculas.</summary>
    public string NombreUsuario { get; set; } = "";
    /// <summary>Hash con sal (ASP.NET Core Identity PasswordHasher). Nunca texto plano.</summary>
    public string PasswordHash { get; set; } = "";
    public Rol Rol { get; set; }
    public bool Activo { get; set; } = true;
    public int IntentosFallidos { get; set; }
    public DateTime? BloqueadoHasta { get; set; }
}

/// <summary>Parámetros del sistema que se cambian directamente en base de datos (RNF-19).</summary>
public class Configuracion
{
    public string Clave { get; set; } = "";
    public string Valor { get; set; } = "";
}

/// <summary>Registro de bitácora de solo inserción (RNF-16). La consulta pertenece a EP-11.</summary>
public class AuditLog
{
    public long Id { get; set; }
    public DateTime FechaUtc { get; set; }
    public string Usuario { get; set; } = "";
    public string Accion { get; set; } = "";
    public string Entidad { get; set; } = "";
    public string EntidadId { get; set; } = "";
    public string? ValorAnterior { get; set; }
    public string? ValorNuevo { get; set; }

    public static AuditLog Nuevo(DateTime fechaUtc, string actor, string accion, string entidad, string entidadId, string? anterior, string? nuevo) =>
        new() { FechaUtc = fechaUtc, Usuario = actor, Accion = accion, Entidad = entidad, EntidadId = entidadId, ValorAnterior = anterior, ValorNuevo = nuevo };
}

/// <summary>Tipo de lavado (Sencillo, Profundo, Especial...). Se puede marcar como exento de ITBIS.</summary>
public class TipoLavado
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public bool ExentoItbis { get; set; }
    /// <summary>El tipo que se propone por defecto al facturar (Sencillo).</summary>
    public bool PorDefecto { get; set; }
}

public class TipoVehiculo
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
}

/// <summary>
/// Una combinación tipo de lavado × tipo de vehículo. Tiene a lo sumo una tarifa y un valor de pago (RN-02, RN-33).
/// Una combinación está completa cuando tiene ambos. Cualquier vehículo puede recibir cualquier lavado (RN-03).
/// </summary>
public class Combinacion
{
    public int Id { get; set; }
    public int TipoLavadoId { get; set; }
    public int TipoVehiculoId { get; set; }
    /// <summary>Precio fijo en RD$, sin impuestos ni descuentos.</summary>
    public decimal? Tarifa { get; set; }
    /// <summary>Lo que gana el lavador por esta lavada, en RD$; igual para todos los lavadores.</summary>
    public decimal? ValorPago { get; set; }
}

/// <summary>
/// Producto del almacén que se vende en las facturas. Las existencias se mantienen al día con cada movimiento (RN-44)
/// y pueden quedar negativas por ventas (CL-01). La baja es lógica y reversible (RN-43).
/// </summary>
public class Producto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    /// <summary>Precio base en RD$, sin impuestos (RN-15).</summary>
    public decimal Precio { get; set; }
    public int Existencias { get; set; }
    public bool ExentoItbis { get; set; }
    public bool Activo { get; set; } = true;
}

public enum TipoMovimiento { Entrada, Salida }

/// <summary>De dónde viene un movimiento. Venta y Cancelacion los generará la facturación (EP-05 y EP-06).</summary>
public enum OrigenMovimiento { Manual, Inicial, Venta, Cancelacion }

/// <summary>Entrada o salida de existencias de un producto. Solo se inserta; nunca se modifica ni se borra.</summary>
public class MovimientoInventario
{
    public long Id { get; set; }
    public int ProductoId { get; set; }
    public TipoMovimiento Tipo { get; set; }
    public int Cantidad { get; set; }
    public string? Motivo { get; set; }
    public OrigenMovimiento Origen { get; set; }
    /// <summary>Factura vinculada en los movimientos automáticos de ventas y cancelaciones (HU-22 criterio 2).</summary>
    public int? FacturaId { get; set; }
    public string Usuario { get; set; } = "";
    public DateTime FechaUtc { get; set; }
}

/// <summary>Estado de una apertura de caja. Solo una apertura puede estar Abierta a la vez (RN-26).</summary>
public enum EstadoApertura
{
    Abierta,
    /// <summary>El cajero ya envió el cierre; permite abrir la apertura siguiente. Lo pone EP-07.</summary>
    CierreEnviado,
    /// <summary>El administrador aprobó el cierre. Lo pone EP-07.</summary>
    Cerrada
}

/// <summary>
/// Apertura de caja con el fondo inicial de efectivo. Agrupa las facturas hasta su cierre aprobado (S-23)
/// y puede abarcar varios días.
/// </summary>
public class AperturaCaja
{
    public int Id { get; set; }
    public DateTime FechaUtc { get; set; }
    /// <summary>Nombre de usuario de quien abrió la caja.</summary>
    public string Usuario { get; set; } = "";
    /// <summary>Efectivo con el que empieza la caja, en RD$.</summary>
    public decimal FondoInicial { get; set; }
    public EstadoApertura Estado { get; set; } = EstadoApertura.Abierta;
}

/// <summary>Datos del negocio para la factura. Existe un único registro (Id = 1).</summary>
public class DatosNegocio
{
    public const int IdUnico = 1;
    public int Id { get; set; } = IdUnico;
    public string? Direccion { get; set; }
    public string? Rnc { get; set; }
    public byte[]? Logo { get; set; }
    public string? LogoContentType { get; set; }
}
