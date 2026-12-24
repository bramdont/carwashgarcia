namespace CarwashGarcia.Web.Domain;

// ---------- EP-09 Pago a lavadores ----------

public enum EstadoPago { Vigente, Revertido }

/// <summary>De dónde salió el dinero de un pago (HU-102, RF-207): el efectivo de la caja abierta, o una transferencia u otro dinero.</summary>
public enum OrigenPago { Caja, Fuera }

/// <summary>Estado de un descuento o un reintegro pendiente del lavador (modelo de datos §8).</summary>
public enum EstadoAjuste { Pendiente, Aplicado, Anulado }

/// <summary>
/// Pago a un lavador por un periodo (RF-81). Incluye 1..n lavadas (M-02); las facturas se obtienen de las lavadas.
/// Neto = bruto − descuentos aplicados + reintegros aplicados (RF-126). Un pago revertido conserva sus datos con estado
/// Revertido y se copia a <see cref="PagoRevertido"/>, que es la tabla aparte del historial (RF-86).
/// </summary>
public class PagoLavador
{
    public int Id { get; set; }
    public int LavadorId { get; set; }
    /// <summary>Nombre del lavador al pagar, para que el historial no cambie si se renombra la cuenta.</summary>
    public string LavadorNombre { get; set; } = "";
    public DateTime FechaUtc { get; set; }
    /// <summary>Periodo del pago en días locales, ambos incluidos.</summary>
    public DateOnly Desde { get; set; }
    public DateOnly Hasta { get; set; }
    public decimal MontoBruto { get; set; }
    public decimal DescuentosAplicados { get; set; }
    public decimal ReintegrosAplicados { get; set; }
    public decimal MontoNeto { get; set; }
    public string RegistradoPor { get; set; } = "";
    /// <summary>Vacío en los pagos anteriores a la HU-102 («Sin registrar») y en los de neto RD$0.00, que no mueven dinero.</summary>
    public OrigenPago? Origen { get; set; }
    public EstadoPago Estado { get; set; } = EstadoPago.Vigente;
    public List<PagoLavadorLavada> Lavadas { get; set; } = [];
}

/// <summary>
/// Una lavada incluida en un pago, con su factura y el valor de pago congelado. Mientras <see cref="Vigente"/> es verdadero la
/// lavada está pagada; al revertir el pago deja de estarlo. Un índice único sobre las vigentes impide pagar una lavada dos veces
/// (RN-34, HU-57 criterio 3), también si dos administradores pagan a la vez.
/// </summary>
public class PagoLavadorLavada
{
    public int Id { get; set; }
    public int PagoId { get; set; }
    public int FacturaLavadaId { get; set; }
    public int FacturaId { get; set; }
    public decimal ValorPago { get; set; }
    public bool Vigente { get; set; } = true;
}

/// <summary>Pago revertido (RF-86): copia de los datos del pago original con la fecha de la reversión y el administrador.</summary>
public class PagoRevertido
{
    public int Id { get; set; }
    public int PagoId { get; set; }
    public int LavadorId { get; set; }
    public string LavadorNombre { get; set; } = "";
    public DateTime FechaPagoUtc { get; set; }
    public DateOnly Desde { get; set; }
    public DateOnly Hasta { get; set; }
    public decimal MontoBruto { get; set; }
    public decimal DescuentosAplicados { get; set; }
    public decimal ReintegrosAplicados { get; set; }
    public decimal MontoNeto { get; set; }
    public string RegistradoPor { get; set; } = "";
    public DateTime FechaReversionUtc { get; set; }
    public string RevertidoPor { get; set; } = "";
    /// <summary>Si el dinero volvió a la caja (RF-211). Vacío cuando el pago no salió de la caja.</summary>
    public bool? VolvioALaCaja { get; set; }
}

/// <summary>
/// Monto que se resta del siguiente pago del lavador. Nace de una de dos causas:
/// la cancelación de una factura con una lavada ya pagada (P-04, HU-41: <see cref="OrigenFacturaLavadaId"/>), o
/// una reversión que deja sin razón un reintegro que ya se le había sumado (RN-49, CL-43: <see cref="OrigenReintegroId"/>).
/// La anulación es lógica (RF-142): nunca se borra.
/// </summary>
public class DescuentoPendiente
{
    public int Id { get; set; }
    public int LavadorId { get; set; }
    public decimal Monto { get; set; }
    public EstadoAjuste Estado { get; set; } = EstadoAjuste.Pendiente;
    public DateTime FechaUtc { get; set; }
    /// <summary>Lavada de la factura cancelada que lo originó.</summary>
    public int? OrigenFacturaLavadaId { get; set; }
    /// <summary>Reintegro ya sumado que una reversión dejó sin razón.</summary>
    public int? OrigenReintegroId { get; set; }
    /// <summary>Pago cuya reversión lo creó (solo los que nacen de un reintegro).</summary>
    public int? PagoRevertidoOrigenId { get; set; }
    /// <summary>Pago en que se restó; nulo mientras está pendiente o si se anuló.</summary>
    public int? PagoAplicadoId { get; set; }
    /// <summary>Pago cuya reversión lo anuló.</summary>
    public int? PagoRevertidoAnuloId { get; set; }

    /// <summary>Descuento por la cancelación de una factura con una lavada ya pagada (HU-41): el valor de pago congelado de la lavada.</summary>
    public static DescuentoPendiente PorCancelacion(FacturaLavada lavada, DateTime fechaUtc) => new()
    {
        LavadorId = lavada.LavadorId, Monto = lavada.ValorPago, FechaUtc = fechaUtc, OrigenFacturaLavadaId = lavada.Id,
    };
}

/// <summary>
/// Monto que se suma al siguiente pago del lavador para devolverle un descuento que ya se le restó y que una reversión dejó
/// sin razón (P-41, RF-143, CL-42). Nace de un descuento (<see cref="OrigenDescuentoId"/>) y de la reversión que lo originó.
/// </summary>
public class ReintegroPendiente
{
    public int Id { get; set; }
    public int LavadorId { get; set; }
    public decimal Monto { get; set; }
    public EstadoAjuste Estado { get; set; } = EstadoAjuste.Pendiente;
    public DateTime FechaUtc { get; set; }
    public int OrigenDescuentoId { get; set; }
    public int PagoRevertidoOrigenId { get; set; }
    public int? PagoAplicadoId { get; set; }
    public int? PagoRevertidoAnuloId { get; set; }
}
