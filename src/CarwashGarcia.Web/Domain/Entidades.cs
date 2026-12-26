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
    /// <summary>Lavado personalizado: no tiene tarifa ni valor de pago; los dos se escriben en cada factura (RN-57).</summary>
    public bool MontoAlFacturar { get; set; }
    /// <summary>Eliminado del catálogo: no se ofrece ni se cobra, pero las facturas que lo usaron lo conservan (RN-58). Es reversible.</summary>
    public bool Eliminado { get; set; }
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
    /// <summary>Precio de venta (precio base de la factura) en RD$, sin impuestos (RN-15).</summary>
    public decimal Precio { get; set; }
    /// <summary>Costo de compra por unidad en RD$, sin impuestos (RN-54). Null = «Sin costo»: no se conoce, que no es lo mismo que cero.</summary>
    public decimal? Costo { get; set; }
    public int Existencias { get; set; }
    public bool ExentoItbis { get; set; }
    public bool Activo { get; set; } = true;
}

/// <summary>
/// Aviso al administrador de que un cajero cambió un costo ya registrado (RF-186, RN-55). No espera una decisión: solo se marca
/// como visto. Lo demás no cambia y no se borra (ver AppDbContext).
/// </summary>
public class AvisoCosto
{
    public int Id { get; set; }
    public int ProductoId { get; set; }
    /// <summary>Nombre del producto al momento del cambio.</summary>
    public string Producto { get; set; } = "";
    public decimal CostoAnterior { get; set; }
    public decimal CostoNuevo { get; set; }
    public string Usuario { get; set; } = "";
    public string UsuarioNombre { get; set; } = "";
    public DateTime FechaUtc { get; set; }
    public string? VistoPor { get; set; }
    public DateTime? VistoUtc { get; set; }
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
    /// <summary>El cajero ya envió el cierre y espera la decisión del administrador; permite abrir la apertura siguiente.</summary>
    CierreEnviado,
    /// <summary>El administrador aprobó el cierre: es definitivo y sus facturas ya no se pueden cancelar.</summary>
    Cerrada,
    /// <summary>
    /// El administrador rechazó el cierre. Sus facturas quedan libres para cancelarse y el cajero rehace el cierre de esta
    /// misma apertura (CL-18). No admite facturas nuevas: esas van a la apertura siguiente (CL-36).
    /// </summary>
    CierreRechazado
}

public enum EstadoCierre { Pendiente, Aprobado, Rechazado }

/// <summary>
/// Cierre de caja de una apertura (EP-07): corte de todas sus facturas no canceladas, con totales por método de pago,
/// conteo físico de efectivo y diferencia. Lo hace el cajero y lo aprueba el administrador, uno por uno y en orden.
/// Una apertura puede tener varios cierres rechazados y como máximo uno pendiente o aprobado.
/// </summary>
public class CierreCaja
{
    public int Id { get; set; }
    public int AperturaId { get; set; }
    /// <summary>Nombre de usuario de quien envió el cierre.</summary>
    public string Cajero { get; set; } = "";
    public DateTime FechaEnvioUtc { get; set; }
    /// <summary>
    /// Primer envío de esta apertura: de aquí cuenta el atraso aunque el cierre se haya rechazado y reenviado (RN-48).
    /// </summary>
    public DateTime PrimerEnvioUtc { get; set; }
    // Datos que ingresa el cajero (se pueden corregir mientras está pendiente)
    public decimal FondoInicial { get; set; }
    public decimal ConteoFisico { get; set; }
    public string? Comentario { get; set; }
    // Totales que calcula el sistema al enviar; no se editan a mano (S-41)
    /// <summary>Ventas netas del turno: al contado, por los tres métodos, y a crédito.</summary>
    public decimal TotalGeneral { get; set; }
    public decimal TotalEfectivo { get; set; }
    public decimal TotalTarjeta { get; set; }
    public decimal TotalTransferencia { get; set; }
    /// <summary>Vendido a crédito (HU-107): es venta del turno, pero su dinero no entró. 0 en los cierres anteriores.</summary>
    public decimal TotalCredito { get; set; }
    /// <summary>Cobros de deudas en efectivo, menos los revertidos: sí entran en el efectivo esperado (RN-70).</summary>
    public decimal CobrosEfectivo { get; set; }
    public decimal CobrosTarjeta { get; set; }
    public decimal CobrosTransferencia { get; set; }
    /// <summary>Lo pagado a lavadores con dinero de la caja, menos lo que volvió por pagos revertidos (RN-60). 0 en los cierres anteriores a la HU-102.</summary>
    public decimal PagadoLavadores { get; set; }
    /// <summary>Fondo inicial + ventas en efectivo + cobros en efectivo − pagado a lavadores (RF-122, RF-209, RN-70).</summary>
    public decimal EfectivoEsperado { get; set; }
    /// <summary>Conteo físico − efectivo esperado: positiva = sobrante, negativa = faltante.</summary>
    public decimal Diferencia { get; set; }
    public EstadoCierre Estado { get; set; } = EstadoCierre.Pendiente;
    public string? ResueltoPor { get; set; }
    public DateTime? FechaResolucionUtc { get; set; }
    /// <summary>Si el cierre ya estaba atrasado al aprobarlo (CL-40). Es informativo: se muestra en el detalle del cierre.</summary>
    public bool FueAtrasadoAlAprobar { get; set; }
    /// <summary>Observación opcional del administrador al rechazar.</summary>
    public string? MotivoRechazo { get; set; }
}

public enum TipoMovimientoCaja { Salida, Entrada }

public enum ConceptoMovimientoCaja
{
    PagoLavador,
    /// <summary>El dinero de un pago revertido que volvió a la caja.</summary>
    ReversionPago,
    /// <summary>Efectivo que un cliente pagó de una deuda, incluido el abono inicial (HU-108).</summary>
    Cobro,
    /// <summary>El efectivo de un cobro revertido que salió de la caja.</summary>
    ReversionCobro
}

/// <summary>
/// Efectivo que sale o entra de una caja abierta sin ser una venta (HU-102, RF-208): los pagos a lavadores, los cobros de deudas
/// (HU-108) y el dinero que se mueve al revertirlos. Es de solo inserción: no se edita ni se borra, y se guarda en la misma transacción que lo origina.
/// </summary>
public class MovimientoCaja
{
    public int Id { get; set; }
    public int AperturaId { get; set; }
    public TipoMovimientoCaja Tipo { get; set; }
    public ConceptoMovimientoCaja Concepto { get; set; }
    /// <summary>Siempre positivo; el signo lo da <see cref="Tipo"/>.</summary>
    public decimal Monto { get; set; }
    public int? PagoId { get; set; }
    public int? CobroId { get; set; }
    /// <summary>A quién se le pagó o quién pagó, con el nombre de ese momento.</summary>
    public string Detalle { get; set; } = "";
    public string Usuario { get; set; } = "";
    public DateTime FechaUtc { get; set; }
    /// <summary>Lo que suma (entrada) o resta (salida) al efectivo de la caja.</summary>
    public decimal Efecto => Tipo == TipoMovimientoCaja.Entrada ? Monto : -Monto;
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

public enum MetodoPago { Efectivo, Tarjeta, Transferencia }

/// <summary>Estado de una factura. La única transición permitida desde Generada es hacia la cancelación (RNF-05).</summary>
public enum EstadoFactura { Generada, CancelacionSolicitada, Cancelada }

/// <summary>
/// Cliente registrado (HU-104). Se puede elegir al facturar; sin elegirlo la factura es de «Cliente general». No se borra: se da de baja.
/// </summary>
public class Cliente
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    /// <summary>Diez dígitos con guiones (809-555-0100). Distingue a dos clientes con el mismo nombre.</summary>
    public string Telefono { get; set; } = "";
    /// <summary>Cédula (11 dígitos) o RNC (9), solo dígitos; null si no se anotó.</summary>
    public string? Documento { get; set; }
    public bool Activo { get; set; } = true;
    public string RegistradoPor { get; set; } = "";
    public DateTime FechaUtc { get; set; }
}

/// <summary>
/// Factura generada. Es inmutable: precios, ITBIS y valores de pago quedan congelados al generarla (RNF-06) y lo único
/// que puede cambiar es el estado hacia la cancelación (RNF-05). Pertenece a la apertura de caja vigente (HU-25).
/// </summary>
public class Factura
{
    public int Id { get; set; }
    /// <summary>Consecutivo único, sin saltos ni reutilización (RN-16). Se muestra con al menos 8 dígitos.</summary>
    public int Numero { get; set; }
    public int AperturaId { get; set; }
    public DateTime FechaUtc { get; set; }
    /// <summary>Nombre del cliente tal como estaba al facturar, o "Cliente general" si no se identificó (CL-07).</summary>
    public string Cliente { get; set; } = "";
    /// <summary>El cliente registrado que se eligió, o null si es «Cliente general» o la factura es anterior al registro de clientes.</summary>
    public int? ClienteId { get; set; }
    /// <summary>
    /// La factura a la que se le agregaron estos productos, o null si es una factura normal (HU-106). Las dos se cobran por separado y se
    /// pueden imprimir en un recibo único. Siempre apunta a la primera: agregar varias veces no encadena una con otra.
    /// </summary>
    public int? FacturaOrigenId { get; set; }
    public string CajeroUsuario { get; set; } = "";
    public string CajeroNombre { get; set; } = "";
    public bool AplicaItbis { get; set; }
    /// <summary>Cómo se pagó. En una factura a crédito es solo el método propuesto: su dinero está en los cobros (HU-107).</summary>
    public MetodoPago MetodoPago { get; set; }
    /// <summary>Número de aprobación o últimos dígitos, solo con tarjeta o transferencia.</summary>
    public string? ReferenciaPago { get; set; }
    /// <summary>Con cuánto pagó el cliente en efectivo, si se anotó y cubre el total. No interviene en el cierre: a la caja entra el total.</summary>
    public decimal? MontoRecibido { get; set; }
    /// <summary>Lo que se le devolvió, o null si no se anotó el monto recibido.</summary>
    public decimal? Devuelta => MontoRecibido - Total;
    public decimal Subtotal { get; set; }
    public decimal Itbis { get; set; }
    public decimal Total { get; set; }
    public EstadoFactura Estado { get; set; } = EstadoFactura.Generada;
    public List<FacturaLavada> Lavadas { get; set; } = [];
    public List<FacturaProducto> Productos { get; set; } = [];

    public string NumeroFormato => Numero.ToString("D8");
}

/// <summary>Lavada de una factura. Una lavada sin pago asociado está pendiente de pago al lavador (EP-09).</summary>
public class FacturaLavada
{
    public int Id { get; set; }
    public int FacturaId { get; set; }
    public int TipoLavadoId { get; set; }
    public int TipoVehiculoId { get; set; }
    /// <summary>Nombres tal como estaban al facturar, para que la factura no cambie si se renombra un tipo.</summary>
    public string Lavado { get; set; } = "";
    public string Vehiculo { get; set; } = "";
    public string? Placa { get; set; }
    public int LavadorId { get; set; }
    public string LavadorNombre { get; set; } = "";
    /// <summary>Tarifa congelada al generar la factura.</summary>
    public decimal PrecioBase { get; set; }
    public bool ExentoItbis { get; set; }
    public decimal Itbis { get; set; }
    /// <summary>Valor de pago al lavador congelado al generar la factura (CL-26).</summary>
    public decimal ValorPago { get; set; }
}

public class FacturaProducto
{
    public int Id { get; set; }
    public int FacturaId { get; set; }
    public int ProductoId { get; set; }
    public string Producto { get; set; } = "";
    public int Cantidad { get; set; }
    /// <summary>Precio base unitario congelado al generar la factura.</summary>
    public decimal PrecioBase { get; set; }
    /// <summary>Costo de compra unitario congelado al generar la factura (RN-54). Null si no se conocía. No se muestra en la factura.</summary>
    public decimal? Costo { get; set; }
    public bool ExentoItbis { get; set; }
    /// <summary>ITBIS de toda la línea (precio base × cantidad × 18 %).</summary>
    public decimal Itbis { get; set; }
}

public enum EstadoSolicitud { Pendiente, Aprobada, Rechazada }

/// <summary>
/// Solicitud del cajero para cancelar una factura (RF-55). Llega al administrador, que la aprueba o la rechaza (RF-116).
/// Mientras está pendiente la factura figura como Cancelación solicitada; si se rechaza vuelve a Generada (RF-119, CL-14).
/// </summary>
public class SolicitudCancelacion
{
    public int Id { get; set; }
    public int FacturaId { get; set; }
    public string Solicitante { get; set; } = "";
    public DateTime FechaUtc { get; set; }
    public EstadoSolicitud Estado { get; set; } = EstadoSolicitud.Pendiente;
    public string? ResueltaPor { get; set; }
    public DateTime? FechaResolucionUtc { get; set; }
    /// <summary>Motivo de la resolución: obligatorio al aprobar, opcional al rechazar.</summary>
    public string? Motivo { get; set; }
    /// <summary>
    /// El cajero marcó «Cancelar y descontar del pago siguiente» al solicitar (HU-41 criterio 3). Es la elección con que se
    /// precarga la casilla del administrador, que es quien decide al aprobar.
    /// </summary>
    public bool DescontarPagadas { get; set; }
    /// <summary>Se solicitó junto con la de las facturas unidas a esta (HU-106). Precarga la casilla del administrador.</summary>
    public bool IncluirUnidas { get; set; }
}

/// <summary>
/// Cancelación de una factura: quién la solicitó (nulo si la hizo el administrador directamente), quién la autorizó y por qué (RF-61).
/// Es un registro histórico: no se modifica ni se borra. La factura cancelada se conserva y su número no se reutiliza.
/// </summary>
public class Cancelacion
{
    public int Id { get; set; }
    public int FacturaId { get; set; }
    public string Motivo { get; set; } = "";
    public string? SolicitadaPor { get; set; }
    public string AutorizadaPor { get; set; } = "";
    public DateTime FechaUtc { get; set; }
}

// ---------- Crédito y cobros (EP-14) ----------

/// <summary>
/// Lo que un cliente quedó debiendo por una factura a crédito (HU-107). La factura no cambia: que exista este registro es lo que la hace
/// «a crédito». El saldo no se guarda; siempre es el monto menos los cobros vigentes (RN-69). No se modifica ni se borra: si la factura
/// se cancela, la deuda deja de contar.
/// </summary>
public class CuentaPorCobrar
{
    public int Id { get; set; }
    public int FacturaId { get; set; }
    /// <summary>Quien debe. Puede no ser el cliente escrito en la factura si se facturó a «Cliente general» y después se pasó a crédito.</summary>
    public int ClienteId { get; set; }
    /// <summary>El total de la factura; el abono inicial es el primer cobro.</summary>
    public decimal Monto { get; set; }
    public DateOnly Vencimiento { get; set; }
    /// <summary>La factura se generó al contado y se pasó a crédito después (HU-110).</summary>
    public bool PasadaDespues { get; set; }
    public string Usuario { get; set; } = "";
    public DateTime FechaUtc { get; set; }
}

/// <summary>
/// Lo que faltaba por cobrar de una factura a crédito y se dio por perdido (HU-114). La factura, las ventas y la caja no cambian: la deuda
/// deja de contar como por cobrar y se muestra como pérdida del día en que se marcó (RN-73). Si el cliente aparece a pagar, se vuelve a
/// poner por cobrar y esta fila queda como historial.
/// </summary>
public class DeudaIncobrable
{
    public int Id { get; set; }
    public int CuentaId { get; set; }
    /// <summary>El saldo de la factura al marcarla.</summary>
    public decimal Monto { get; set; }
    public string Motivo { get; set; } = "";
    public string Usuario { get; set; } = "";
    public string UsuarioNombre { get; set; } = "";
    public DateTime FechaUtc { get; set; }
    public bool Vigente { get; set; } = true;
    public string? ReactivadaPor { get; set; }
    public DateTime? FechaReactivacionUtc { get; set; }
}

public enum EstadoCobro { Vigente, Revertido }

/// <summary>
/// Dinero que un cliente paga de lo que debe (HU-108). Pertenece al turno de caja en que se recibió. Solo puede pasar de vigente a
/// revertido, y lo hace el administrador (HU-109).
/// </summary>
public class Cobro
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    /// <summary>Nombre del cliente al momento del cobro.</summary>
    public string Cliente { get; set; } = "";
    public decimal Monto { get; set; }
    public MetodoPago Metodo { get; set; }
    public string? Referencia { get; set; }
    public int AperturaId { get; set; }
    /// <summary>Se recibió al generar la factura.</summary>
    public bool AbonoInicial { get; set; }
    public string Usuario { get; set; } = "";
    public string UsuarioNombre { get; set; } = "";
    public DateTime FechaUtc { get; set; }
    public EstadoCobro Estado { get; set; } = EstadoCobro.Vigente;
    public string? RevertidoPor { get; set; }
    public DateTime? FechaReversionUtc { get; set; }
    public string? MotivoReversion { get; set; }
    public List<CobroDetalle> Detalles { get; set; } = [];

    public string NumeroFormato => Id.ToString("D6");
}

/// <summary>Qué parte de un cobro se aplicó a cada deuda.</summary>
public class CobroDetalle
{
    public int Id { get; set; }
    public int CobroId { get; set; }
    public int CuentaId { get; set; }
    public decimal Monto { get; set; }
}

/// <summary>Aviso al administrador de que un lavador facturó a crédito (RF-229). Como <see cref="AvisoCosto"/>, solo se marca como visto.</summary>
public class AvisoCredito
{
    public int Id { get; set; }
    public int FacturaId { get; set; }
    public int FacturaNumero { get; set; }
    public string Cliente { get; set; } = "";
    /// <summary>Lo que quedó debiendo: el total de la factura menos el abono inicial.</summary>
    public decimal Monto { get; set; }
    public string Usuario { get; set; } = "";
    public string UsuarioNombre { get; set; } = "";
    public DateTime FechaUtc { get; set; }
    public string? VistoPor { get; set; }
    public DateTime? VistoUtc { get; set; }
}

/// <summary>Contador que da los números consecutivos de factura. Se incrementa dentro de la transacción de facturar.</summary>
public class Secuencia
{
    public const string NombreFactura = "Factura";
    public string Nombre { get; set; } = "";
    public int Ultimo { get; set; }
}

/// <summary>Datos del negocio para la factura. Existe un único registro (Id = 1).</summary>
public class DatosNegocio
{
    public const int IdUnico = 1;
    public int Id { get; set; } = IdUnico;
    public string? Direccion { get; set; }
    public string? Rnc { get; set; }
    /// <summary>Teléfono de la factura, ya con formato: 809-555-0100 (HU-96).</summary>
    public string? Telefono { get; set; }
    public byte[]? Logo { get; set; }
    public string? LogoContentType { get; set; }
}
