using System.Text.Json;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CarwashGarcia.Web.Services;

/// <summary>Lo que se pide al facturar a crédito (HU-107). Sin fecha, vence a los días de plazo configurados; el abono es opcional.</summary>
public record CreditoPedido(DateOnly? Vence = null, string? Abono = null);

/// <summary>La deuda de una factura a crédito con su saldo, que siempre se calcula: monto − cobros vigentes (RN-69).</summary>
public record DeudaFactura(int CuentaId, int FacturaId, int FacturaNumero, DateTime FechaUtc, EstadoFactura Estado, int ClienteId, string Cliente,
    decimal Monto, decimal Cobrado, DateOnly Vencimiento, bool PasadaDespues, decimal Incobrable = 0.00m)
{
    public string NumeroFormato => FacturaNumero.ToString("D8");
    /// <summary>Lo que falta por cobrar. Una factura cancelada no debe nada, y lo dado por incobrable ya no se espera cobrar (RN-73).</summary>
    public decimal Saldo => Estado == EstadoFactura.Cancelada ? 0.00m : Monto - Cobrado - Incobrable;
    public bool EsIncobrable => Estado != EstadoFactura.Cancelada && Incobrable > 0;
    public bool Pagada => Estado != EstadoFactura.Cancelada && Saldo == 0 && !EsIncobrable;
    /// <summary>Lo que se lee donde una factura al contado muestra su método de pago.</summary>
    public string Texto => Pagada ? "A crédito · pagada" : EsIncobrable ? "A crédito · incobrable" : "A crédito";
    /// <summary>Con la cancelación solicitada se debe, pero no se cobra hasta que se resuelva (CL-84).</summary>
    public bool Cobrable => Estado == EstadoFactura.Generada && Saldo > 0;
    public bool Vencida(DateOnly hoy) => Atraso(hoy) > 0;
    /// <summary>Días que lleva vencida; el mismo día en que vence todavía está al día (RN-74).</summary>
    public int Atraso(DateOnly hoy) => Saldo > 0 ? Math.Max(0, hoy.DayNumber - Vencimiento.DayNumber) : 0;
}

/// <summary>Un grupo de deudas según sus días de atraso (HU-112).</summary>
public record Tramo(string Clave, string Texto, int Desde, int Hasta)
{
    public static readonly Tramo[] Todos =
    [
        new("al-dia", "Sin vencer", 0, 0), new("1-30", "1 a 30 días de atraso", 1, 30), new("31-60", "31 a 60 días de atraso", 31, 60),
        new("61-90", "61 a 90 días de atraso", 61, 90), new("mas-90", "Más de 90 días de atraso", 91, int.MaxValue),
    ];
    public static Tramo? De(string? clave) => Todos.FirstOrDefault(t => t.Clave == clave);
    public bool Incluye(int atraso) => atraso >= Desde && atraso <= Hasta;
}

/// <summary>Lo que se debe en un tramo. La suma de los tramos es el total por cobrar.</summary>
public record DeudaDeTramo(Tramo Tramo, decimal Monto, int Facturas, int Clientes);

/// <summary>Una línea del estado de cuenta: lo que sube la deuda es positivo y lo que la baja, negativo.</summary>
public record MovimientoCuenta(DateTime FechaUtc, string Concepto, decimal Monto, decimal Saldo);

/// <summary>El estado de cuenta de un cliente (HU-113): sus movimientos hasta una fecha y lo que debe hoy.</summary>
public record EstadoCuenta(Cliente Cliente, DateOnly? Desde, DateOnly Hasta, DateOnly Hoy, decimal SaldoAnterior, List<MovimientoCuenta> Movimientos, CuentaCliente Cuenta)
{
    public decimal SaldoFinal => Movimientos.Count > 0 ? Movimientos[^1].Saldo : SaldoAnterior;
}

/// <summary>Una deuda dada por incobrable, para su lista y su pantalla (HU-114).</summary>
public record IncobrableVista(DeudaIncobrable Datos, int FacturaId, int FacturaNumero, int ClienteId, string Cliente)
{
    public string NumeroFormato => FacturaNumero.ToString("D8");
}

/// <summary>Un cliente que debe, para la lista de cuentas por cobrar.</summary>
public record Deudor(int ClienteId, string Nombre, string Telefono, string? Documento, int Facturas, decimal Debe, decimal Vencido, DateOnly ProximoVencimiento,
    int Atraso = 0, decimal EnTramo = 0.00m);

/// <summary>Todo lo de un cliente: lo que debe, lo que ya pagó y sus cobros, del más reciente al más antiguo.</summary>
public record CuentaCliente(Cliente Cliente, List<DeudaFactura> Deudas, List<CobroVista> Cobros)
{
    /// <summary>Con saldo, de la más antigua a la más reciente: el orden en que se cobran.</summary>
    public List<DeudaFactura> Pendientes => Deudas.Where(d => d.Saldo > 0).ToList();
    public List<DeudaFactura> Pagadas => Deudas.Where(d => d.Pagada).ToList();
    public List<DeudaFactura> Incobrables => Deudas.Where(d => d.EsIncobrable).ToList();
    public decimal Debe => Pendientes.Sum(d => d.Saldo);
    public decimal Vencido(DateOnly hoy) => Pendientes.Where(d => d.Vencida(hoy)).Sum(d => d.Saldo);
}

/// <summary>A qué factura fue una parte de un cobro.</summary>
public record CobroAplicado(int FacturaId, int FacturaNumero, decimal Monto)
{
    public string NumeroFormato => FacturaNumero.ToString("D8");
}

public record CobroVista(Cobro Cobro, List<CobroAplicado> Aplicado);

/// <summary>El recibo de un cobro, con lo que el cliente debe al momento de verlo o imprimirlo.</summary>
public record ReciboCobro(CobroVista Cobro, Turno Turno, bool TurnoAbierto, decimal DebeAhora);

/// <summary>El total que deben los clientes, para el dashboard (HU-111). Lo incobrable va aparte: ya no está en el total.</summary>
public record TotalPorCobrar(decimal Total, decimal Vencido, int Clientes, int Facturas, decimal Incobrable = 0.00m);

/// <summary>Cobros de deudas por método de pago.</summary>
public record TotalesCobros(decimal Efectivo, decimal Tarjeta, decimal Transferencia)
{
    public static readonly TotalesCobros Vacio = new(0.00m, 0.00m, 0.00m);
    public decimal Total => Efectivo + Tarjeta + Transferencia;
}

/// <summary>
/// Crédito y cobros (EP-14). Una factura a crédito es una factura normal con una deuda enlazada; la factura nunca cambia y el saldo se
/// calcula con los cobros. Cobrar, facturar, cancelar y cerrar la caja comparten un mismo bloqueo, así que nadie cobra de más ni deja un
/// cobro fuera del cierre de su turno.
/// </summary>
public class CobroService(AppDbContext db, TimeProvider clock)
{
    public const string SinPermiso = "Los cobros los registra el cajero o el administrador.";
    public const string SoloAdministrador = "Solo el administrador puede revertir un cobro.";
    public const string SinCaja = "No hay una caja abierta: ábrala para poder cobrar.";
    public const string ClienteObligatorio = "Para facturar a crédito elija un cliente registrado: «Cliente general» solo sirve al contado.";
    public const string MontoInvalido = "Escriba el monto que paga el cliente, mayor que cero y con máximo 2 decimales.";
    public const string AbonoInvalido = "El abono debe ser un monto en RD$ con máximo 2 decimales. Déjelo vacío si no abona nada.";
    public const string AbonoCubreTodo = "El abono cubre el total de la factura: quite la marca «A crédito» y cóbrela al contado.";
    public const string DeudaCambio = "La deuda de este cliente cambió mientras registraba el cobro. Revise los saldos y vuelva a intentarlo.";
    public const string NadaQueCobrar = "No hay facturas por cobrar.";
    public const string YaRevertido = "Este cobro ya fue revertido.";
    public const string MotivoObligatorio = "Escriba el motivo de la reversión.";
    public const string FaltaDestino = "El turno de este cobro ya se cerró: indique si el dinero sale de la caja abierta.";
    public const string SinCajaParaDevolver = "No hay una caja abierta de donde sacar el dinero. Ábrala y vuelva a intentarlo.";
    public const string TurnoCerrado = "El turno de caja de esa factura ya se cerró: ya no se puede pasar a crédito.";
    public const string YaEsACredito = "Esa factura ya es a crédito.";
    public const string FacturaNoVigente = "Solo se pasa a crédito una factura vigente, sin cancelación solicitada.";
    public const string SoloAdministradorIncobrable = "Solo el administrador da una deuda por incobrable o la vuelve a poner por cobrar.";
    public const string MotivoIncobrable = "Escriba por qué no se va a cobrar.";
    public const string YaIncobrable = "Esa deuda ya está dada por incobrable.";
    public const string NoEsIncobrable = "Esa deuda no está dada por incobrable.";
    public const string NadaQuePerder = "Esa factura no tiene nada pendiente de cobrar.";
    public const string ConCancelacionSolicitada = "Esa factura tiene una cancelación solicitada: resuélvala primero en la bandeja.";
    public const int MaxDiasPlazo = 365;
    public const int MaxMotivo = 300;
    public const int MaxAvisos = InventarioService.MaxAvisos;
    private const int MaxIntentos = 5;

    public static string ConIncobrable(int numero) => $"La factura {numero:D8} de este cobro está dada por incobrable: vuelva a ponerla por cobrar antes de revertirlo.";

    private static bool PuedeCobrar(Rol rol) => rol is Rol.Administrador or Rol.Cajero;
    private DateOnly Hoy => Periodo.Hoy(clock);

    // ---------- Saldos ----------
    /// <summary>Las deudas que cumplan el filtro, con su saldo, de la más antigua a la más reciente.</summary>
    private static async Task<List<DeudaFactura>> DeudasAsync(AppDbContext db, System.Linq.Expressions.Expression<Func<CuentaPorCobrar, bool>> filtro)
    {
        var cuentas = db.CuentasPorCobrar.AsNoTracking().Where(filtro);
        var filas = await (from c in cuentas
                           join f in db.Facturas.AsNoTracking() on c.FacturaId equals f.Id
                           join k in db.Clientes.AsNoTracking() on c.ClienteId equals k.Id
                           orderby f.Numero
                           select new { c.Id, c.FacturaId, f.Numero, f.FechaUtc, f.Estado, c.ClienteId, Cliente = k.Nombre, c.Monto, c.Vencimiento, c.PasadaDespues }).ToListAsync();
        // Se suma en memoria: SQLite no suma decimales en la base.
        var cobrado = (await (from d in db.CobroDetalles.AsNoTracking()
                              join x in db.Cobros.AsNoTracking() on d.CobroId equals x.Id
                              where x.Estado == EstadoCobro.Vigente && cuentas.Any(c => c.Id == d.CuentaId)
                              select new { d.CuentaId, d.Monto }).ToListAsync()).ToLookup(d => d.CuentaId, d => d.Monto);
        var incobrable = await db.DeudasIncobrables.AsNoTracking().Where(i => i.Vigente && cuentas.Any(c => c.Id == i.CuentaId)).ToDictionaryAsync(i => i.CuentaId, i => i.Monto);
        return filas.Select(f => new DeudaFactura(f.Id, f.FacturaId, f.Numero, f.FechaUtc, f.Estado, f.ClienteId, f.Cliente,
            Dinero.DosDecimales(f.Monto), Dinero.DosDecimales(cobrado[f.Id].Sum()), f.Vencimiento, f.PasadaDespues, Dinero.DosDecimales(incobrable.GetValueOrDefault(f.Id)))).ToList();
    }

    /// <summary>La deuda de cada factura a crédito entre las indicadas; las que son al contado no aparecen.</summary>
    public static async Task<Dictionary<int, DeudaFactura>> DeFacturasAsync(AppDbContext db, IReadOnlyCollection<int> facturaIds) =>
        facturaIds.Count == 0 ? [] : (await DeudasAsync(db, c => facturaIds.Contains(c.FacturaId))).ToDictionary(d => d.FacturaId);

    public Task<Dictionary<int, DeudaFactura>> DeFacturasAsync(IReadOnlyCollection<int> facturaIds) => DeFacturasAsync(db, facturaIds);

    public async Task<DeudaFactura?> DeFacturaAsync(int facturaId) => (await DeFacturasAsync(db, [facturaId])).GetValueOrDefault(facturaId);

    /// <summary>Lo que debe un cliente, para verlo antes de darle más crédito (RF-228).</summary>
    public async Task<TotalPorCobrar> DeClienteAsync(int clienteId) => Sumar(await DeudasAsync(db, c => c.ClienteId == clienteId));

    public async Task<TotalPorCobrar> TotalAsync() => Sumar(await DeudasAsync(db, _ => true));

    private TotalPorCobrar Sumar(List<DeudaFactura> deudas)
    {
        var (hoy, pendientes) = (Hoy, deudas.Where(d => d.Saldo > 0).ToList());
        return new TotalPorCobrar(pendientes.Sum(d => d.Saldo), pendientes.Where(d => d.Vencida(hoy)).Sum(d => d.Saldo),
            pendientes.Select(d => d.ClienteId).Distinct().Count(), pendientes.Count, deudas.Where(d => d.EsIncobrable).Sum(d => d.Incobrable));
    }

    // ---------- Consulta (HU-108) ----------
    /// <summary>Lo que se debe según los días de atraso, siempre los cinco tramos (HU-112).</summary>
    public async Task<List<DeudaDeTramo>> AntiguedadAsync()
    {
        var (hoy, deudas) = (Hoy, (await DeudasAsync(db, _ => true)).Where(d => d.Saldo > 0).ToList());
        return Tramo.Todos.Select(t =>
        {
            var suyas = deudas.Where(d => t.Incluye(d.Atraso(hoy))).ToList();
            return new DeudaDeTramo(t, suyas.Sum(d => d.Saldo), suyas.Count, suyas.Select(d => d.ClienteId).Distinct().Count());
        }).ToList();
    }

    /// <summary>Los clientes que deben, primero los de vencimiento más antiguo. Con un tramo, solo los que deben algo con ese atraso.</summary>
    public async Task<List<Deudor>> DeudoresAsync(Tramo? tramo = null)
    {
        var hoy = Hoy;
        bool EnTramo(DeudaFactura d) => tramo is null || tramo.Incluye(d.Atraso(hoy));
        var porCliente = (await DeudasAsync(db, _ => true)).Where(d => d.Saldo > 0).GroupBy(d => d.ClienteId).Where(g => g.Any(EnTramo)).ToDictionary(g => g.Key, g => g.ToList());
        var ids = porCliente.Keys.ToList();
        var clientes = await db.Clientes.AsNoTracking().Where(c => ids.Contains(c.Id)).ToListAsync();
        return clientes.Select(c => new Deudor(c.Id, c.Nombre, c.Telefono, c.Documento, porCliente[c.Id].Count, porCliente[c.Id].Sum(d => d.Saldo),
                porCliente[c.Id].Where(d => d.Vencida(hoy)).Sum(d => d.Saldo), porCliente[c.Id].Min(d => d.Vencimiento),
                porCliente[c.Id].Max(d => d.Atraso(hoy)), porCliente[c.Id].Where(EnTramo).Sum(d => d.Saldo)))
            .OrderBy(d => d.ProximoVencimiento).ThenBy(d => d.Nombre, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public async Task<CuentaCliente?> CuentaDeAsync(int clienteId)
    {
        if (await db.Clientes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == clienteId) is not { } cliente) return null;
        return new CuentaCliente(cliente, await DeudasAsync(db, c => c.ClienteId == clienteId),
            await VistasAsync(db.Cobros.Where(c => c.ClienteId == clienteId)));
    }

    /// <summary>
    /// El estado de cuenta de un cliente (HU-113). Los cobros revertidos, las facturas canceladas y las deudas que se volvieron a poner por
    /// cobrar no salen: así el saldo final siempre es lo que se debe (RN-75). Sin fechas, va desde el principio hasta hoy.
    /// </summary>
    public async Task<EstadoCuenta?> EstadoDeCuentaAsync(int clienteId, DateOnly? desde, DateOnly? hasta)
    {
        if (await CuentaDeAsync(clienteId) is not { } cuenta) return null;
        var hoy = Hoy;
        var fin = hasta is { } h && h < hoy ? h : hoy;
        var fechas = await db.CuentasPorCobrar.AsNoTracking().Where(c => c.ClienteId == clienteId).ToDictionaryAsync(c => c.Id, c => c.FechaUtc);
        var perdidas = await IncobrablesAsync(clienteId);

        var lineas = cuenta.Deudas.Where(d => d.Estado != EstadoFactura.Cancelada).Select(d => (Fecha: fechas[d.CuentaId], Orden: 0, Id: d.FacturaNumero, Concepto: $"Factura {d.NumeroFormato}", d.Monto))
            .Concat(cuenta.Cobros.Where(c => c.Cobro.Estado == EstadoCobro.Vigente).Select(c => (Fecha: c.Cobro.FechaUtc, Orden: 1, c.Cobro.Id, Concepto: $"{(c.Cobro.AbonoInicial ? "Abono" : "Pago")} n.º {c.Cobro.NumeroFormato}", Monto: -Dinero.DosDecimales(c.Cobro.Monto))))
            .Concat(perdidas.Select(i => (Fecha: i.Datos.FechaUtc, Orden: 2, i.Datos.Id, Concepto: $"Incobrable, factura {i.NumeroFormato}", Monto: -Dinero.DosDecimales(i.Datos.Monto))))
            .OrderBy(l => l.Fecha).ThenBy(l => l.Orden).ThenBy(l => l.Id);

        var (anterior, saldo, movimientos) = (0.00m, 0.00m, new List<MovimientoCuenta>());
        foreach (var l in lineas)
        {
            var dia = VentasService.DiaLocal(l.Fecha);
            if (dia > fin) break;
            saldo += l.Monto;
            if (desde is { } d && dia < d) anterior = saldo;
            else movimientos.Add(new MovimientoCuenta(l.Fecha, l.Concepto, l.Monto, saldo));
        }
        return new EstadoCuenta(cuenta.Cliente, desde, fin, hoy, anterior, movimientos, cuenta);
    }

    /// <summary>Los cobros de una factura, también los revertidos.</summary>
    public Task<List<CobroVista>> DeUnaFacturaAsync(int facturaId) =>
        VistasAsync(db.Cobros.Where(c => c.Detalles.Any(d => db.CuentasPorCobrar.Any(k => k.Id == d.CuentaId && k.FacturaId == facturaId))));

    public async Task<ReciboCobro?> ReciboAsync(int cobroId)
    {
        if ((await VistasAsync(db.Cobros.Where(c => c.Id == cobroId))).FirstOrDefault() is not { } vista) return null;
        var turno = (await Turnos.DeAsync(db, [vista.Cobro.AperturaId]))[vista.Cobro.AperturaId];
        var abierta = await db.Aperturas.AnyAsync(a => a.Id == vista.Cobro.AperturaId && a.Estado == EstadoApertura.Abierta);
        return new ReciboCobro(vista, turno, abierta, (await DeClienteAsync(vista.Cobro.ClienteId)).Total);
    }

    private async Task<List<CobroVista>> VistasAsync(IQueryable<Cobro> cobros)
    {
        var lista = await cobros.AsNoTracking().Include(c => c.Detalles).OrderByDescending(c => c.Id).ToListAsync();
        var cuentas = lista.SelectMany(c => c.Detalles).Select(d => d.CuentaId).Distinct().ToList();
        var facturas = await (from k in db.CuentasPorCobrar.AsNoTracking()
                              where cuentas.Contains(k.Id)
                              join f in db.Facturas.AsNoTracking() on k.FacturaId equals f.Id
                              select new { k.Id, k.FacturaId, f.Numero }).ToDictionaryAsync(x => x.Id);
        return lista.Select(c => new CobroVista(c, c.Detalles.Select(d => new CobroAplicado(facturas[d.CuentaId].FacturaId, facturas[d.CuentaId].Numero, d.Monto))
            .OrderBy(a => a.FacturaNumero).ToList())).ToList();
    }

    // ---------- Cobros de un turno de caja (RF-237) ----------
    /// <summary>
    /// Los cobros que cuentan en el turno en que se recibieron: los vigentes y los que se revirtieron después de cerrarlo, porque un
    /// turno cerrado no cambia (CL-83).
    /// </summary>
    public static async Task<List<Cobro>> DelTurnoAsync(AppDbContext db, int aperturaId)
    {
        var cobros = await db.Cobros.AsNoTracking().Where(c => c.AperturaId == aperturaId).OrderBy(c => c.Id).ToListAsync();
        if (cobros.All(c => c.Estado == EstadoCobro.Vigente)) return cobros;
        var salidas = await db.MovimientosCaja.AsNoTracking().Where(m => m.AperturaId == aperturaId && m.Concepto == ConceptoMovimientoCaja.ReversionCobro)
            .Select(m => m.CobroId).ToListAsync();
        var enviado = await db.Cierres.AsNoTracking().Where(c => c.AperturaId == aperturaId && c.Estado != EstadoCierre.Rechazado)
            .Select(c => (DateTime?)c.FechaEnvioUtc).FirstOrDefaultAsync();
        return cobros.Where(c => c.Estado == EstadoCobro.Vigente
            || (c.Metodo == MetodoPago.Efectivo ? !salidas.Contains(c.Id) : enviado is { } e && c.FechaReversionUtc > e)).ToList();
    }

    /// <summary>
    /// Lo cobrado en un turno. El efectivo sale de los movimientos de caja, así que resta también lo que se devolvió en este turno de un
    /// cobro de otro anterior.
    /// </summary>
    public static async Task<TotalesCobros> DeAperturaAsync(AppDbContext db, int aperturaId, IEnumerable<MovimientoCaja> movimientos) =>
        Totales(await DelTurnoAsync(db, aperturaId)) with { Efectivo = Dinero.DosDecimales(movimientos.Where(EsDeCobro).Sum(m => m.Efecto)) };

    public static TotalesCobros Totales(IReadOnlyCollection<Cobro> cobros)
    {
        decimal Suma(MetodoPago m) => Dinero.DosDecimales(cobros.Where(c => c.Metodo == m).Sum(c => c.Monto));
        return new TotalesCobros(Suma(MetodoPago.Efectivo), Suma(MetodoPago.Tarjeta), Suma(MetodoPago.Transferencia));
    }

    public static bool EsDeCobro(MovimientoCaja m) => m.Concepto is ConceptoMovimientoCaja.Cobro or ConceptoMovimientoCaja.ReversionCobro;

    /// <summary>Lo cobrado de deudas en el periodo, por la fecha del cobro y sin los revertidos (RF-238).</summary>
    public async Task<decimal> CobradoAsync(Periodo periodo)
    {
        var (desde, hasta) = (periodo.DesdeUtc, periodo.HastaExclusivoUtc);
        return Dinero.DosDecimales((await db.Cobros.AsNoTracking().Where(c => c.Estado == EstadoCobro.Vigente && c.FechaUtc >= desde && c.FechaUtc < hasta)
            .Select(c => c.Monto).ToListAsync()).Sum());
    }

    // ---------- Dar crédito ----------
    /// <summary>El vencimiento propuesto: hoy más los días de plazo configurados (RF-226).</summary>
    public async Task<DateOnly> VencimientoPropuestoAsync() => Hoy.AddDays(await new ConfiguracionService(db).ObtenerEnteroAsync(ConfiguracionService.CreditoDias));

    public string? ProblemaDeVencimiento(DateOnly vence) =>
        vence < Hoy ? "El vencimiento no puede ser anterior a hoy." :
        vence > Hoy.AddDays(MaxDiasPlazo) ? $"El vencimiento no puede pasar de {MaxDiasPlazo} días." : null;

    /// <summary>
    /// Deja la factura a crédito y registra su abono inicial, si lo hay. La llama <see cref="FacturaService"/> dentro de su transacción,
    /// con el bloqueo tomado y los datos ya validados.
    /// </summary>
    public async Task<CuentaPorCobrar> DarCreditoAsync(Factura f, Cliente cliente, DateOnly vence, decimal abono, string? referencia, string actor, string nombreActor, Rol rol, DateTime ahora)
    {
        var cuenta = new CuentaPorCobrar { FacturaId = f.Id, ClienteId = cliente.Id, Monto = f.Total, Vencimiento = vence, Usuario = actor, FechaUtc = ahora };
        db.CuentasPorCobrar.Add(cuenta);
        if (rol == Rol.Lavador) // RF-229
            db.AvisosCredito.Add(new AvisoCredito
            {
                FacturaId = f.Id, FacturaNumero = f.Numero, Cliente = cliente.Nombre, Monto = f.Total - abono, Usuario = actor, UsuarioNombre = nombreActor, FechaUtc = ahora,
            });
        await db.SaveChangesAsync();
        if (abono > 0)
            await GuardarCobroAsync(cliente, abono, f.MetodoPago, referencia, f.AperturaId, [(cuenta.Id, f.NumeroFormato, abono)], actor, nombreActor, ahora, abonoInicial: true);
        return cuenta;
    }

    /// <summary>
    /// Pasa a crédito una factura que se marcó al contado por error (HU-110). La factura no cambia: su total deja de contar como dinero
    /// recibido en el turno, que debe seguir abierto (RN-72). Lo que el cliente sí haya pagado se registra después como un cobro.
    /// </summary>
    public Task<Resultado> PasarACreditoAsync(int facturaId, int? clienteId, DateOnly? vence, string actor, Rol rol) => ConReintentosAsync(async tx =>
    {
        var r = new Resultado();
        if (!PuedeCobrar(rol)) return r.Error("General", "Solo el cajero o el administrador pasan una factura a crédito.");
        await FacturaService.EsperarFacturasEnCursoAsync(db);
        var f = await db.Facturas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == facturaId);
        if (f is null) return r.Error("General", "La factura no existe.");
        if (await ImpedimentoCreditoAsync(f) is { } impedimento) return r.Error("General", impedimento);
        var id = f.ClienteId ?? clienteId; // si la factura ya tiene cliente, la deuda es suya
        if (id is null) return r.Error("ClienteId", ClienteObligatorio);
        var cliente = await db.Clientes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
        if (cliente is not { Activo: true }) return r.Error("ClienteId", FacturaService.ClienteNoDisponible);
        var fecha = vence ?? await VencimientoPropuestoAsync();
        if (ProblemaDeVencimiento(fecha) is { } problema) return r.Error("Vence", problema);

        var ahora = clock.GetUtcNow().UtcDateTime;
        db.CuentasPorCobrar.Add(new CuentaPorCobrar { FacturaId = f.Id, ClienteId = cliente.Id, Monto = f.Total, Vencimiento = fecha, PasadaDespues = true, Usuario = actor, FechaUtc = ahora });
        db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Factura.PasarACredito", "Factura", f.Id.ToString(),
            JsonSerializer.Serialize(new { condicion = "Al contado", metodo = f.MetodoPago.ToString() }),
            JsonSerializer.Serialize(new { condicion = "A crédito", numero = f.NumeroFormato, cliente = cliente.Nombre, total = f.Total, vence = fecha.ToString("yyyy-MM-dd") })));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    /// <summary>Por qué una factura no se puede pasar a crédito, o null si se puede.</summary>
    public async Task<string?> ImpedimentoCreditoAsync(Factura f) =>
        f.Estado != EstadoFactura.Generada ? FacturaNoVigente
        : await db.CuentasPorCobrar.AnyAsync(c => c.FacturaId == f.Id) ? YaEsACredito
        : !await db.Aperturas.AnyAsync(a => a.Id == f.AperturaId && a.Estado == EstadoApertura.Abierta) ? TurnoCerrado : null;

    // ---------- Cobrar (HU-108) ----------
    /// <summary>
    /// Registra lo que paga un cliente en el turno abierto. Se aplica a las facturas indicadas o, si no se indica ninguna, a todas las que
    /// debe; siempre de la más antigua a la más reciente (RF-232). No se cobra más de lo que se debe.
    /// </summary>
    /// <param name="debeVisto">Lo que debía el cliente en la pantalla: si cambió, no se registra nada (CL-82).</param>
    public async Task<(Resultado Resultado, int? CobroId)> RegistrarAsync(int clienteId, string? monto, MetodoPago metodo, string? referencia,
        IReadOnlyCollection<int> facturaIds, string actor, string nombreActor, Rol rol, decimal? debeVisto = null)
    {
        int? cobroId = null;
        var resultado = await ConReintentosAsync(async tx =>
        {
            var r = new Resultado();
            if (!PuedeCobrar(rol)) return r.Error("General", SinPermiso);
            var refe = string.IsNullOrWhiteSpace(referencia) || metodo == MetodoPago.Efectivo ? null : referencia.Trim();
            if (refe?.Length > 50) r.Error("Referencia", "La referencia no puede pasar de 50 caracteres.");
            if (!Enum.IsDefined(metodo)) r.Error("Metodo", "Elija un método de pago.");
            if (!Dinero.TryParse(monto, out var paga)) r.Error("Monto", MontoInvalido);
            if (!r.Ok) return r;

            // Primero el bloqueo y después las lecturas: dos cobros a la vez no pueden pasar del saldo.
            await FacturaService.EsperarFacturasEnCursoAsync(db);
            var caja = await db.Aperturas.AsNoTracking().FirstOrDefaultAsync(a => a.Estado == EstadoApertura.Abierta);
            if (caja is null) return r.Error("General", SinCaja);
            var cliente = await db.Clientes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == clienteId);
            if (cliente is null) return r.Error("General", ClienteService.NoExiste);

            var deudas = await DeudasAsync(db, c => c.ClienteId == clienteId);
            if (debeVisto is { } visto && visto != deudas.Sum(d => d.Saldo)) return r.Error("General", DeudaCambio);
            var elegidas = deudas.Where(d => d.Cobrable && (facturaIds.Count == 0 || facturaIds.Contains(d.FacturaId))).ToList();
            if (facturaIds.Count > 0 && elegidas.Count != facturaIds.Distinct().Count()) return r.Error("General", DeudaCambio);
            var debe = elegidas.Sum(d => d.Saldo);
            if (debe == 0) return r.Error("General", NadaQueCobrar);
            if (paga > debe)
                return r.Error("Monto", facturaIds.Count == 0 ? $"El cliente debe {Dinero.Formato(debe)}: no se puede cobrar más que eso." : $"Las facturas elegidas deben {Dinero.Formato(debe)}: no se puede cobrar más que eso.");

            var reparto = new List<(int, string, decimal)>();
            var queda = paga;
            foreach (var d in elegidas)
            {
                if (queda == 0) break;
                var parte = Math.Min(queda, d.Saldo);
                reparto.Add((d.CuentaId, d.NumeroFormato, parte));
                queda -= parte;
            }
            cobroId = (await GuardarCobroAsync(cliente, paga, metodo, refe, caja.Id, reparto, actor, string.IsNullOrWhiteSpace(nombreActor) ? actor : nombreActor, clock.GetUtcNow().UtcDateTime, abonoInicial: false)).Id;
            await tx.CommitAsync();
            return r;
        });
        return (resultado, resultado.Ok ? cobroId : null);
    }

    /// <summary>Guarda el cobro, su reparto, la entrada a la caja si es en efectivo y la bitácora. Debe llamarse dentro de una transacción.</summary>
    private async Task<Cobro> GuardarCobroAsync(Cliente cliente, decimal monto, MetodoPago metodo, string? referencia, int aperturaId,
        List<(int CuentaId, string Factura, decimal Monto)> reparto, string actor, string nombreActor, DateTime ahora, bool abonoInicial)
    {
        var cobro = new Cobro
        {
            ClienteId = cliente.Id, Cliente = cliente.Nombre, Monto = monto, Metodo = metodo, Referencia = referencia, AperturaId = aperturaId,
            AbonoInicial = abonoInicial, Usuario = actor, UsuarioNombre = nombreActor, FechaUtc = ahora,
            Detalles = reparto.Select(p => new CobroDetalle { CuentaId = p.CuentaId, Monto = p.Monto }).ToList(),
        };
        db.Cobros.Add(cobro);
        await db.SaveChangesAsync();
        if (metodo == MetodoPago.Efectivo)
            db.MovimientosCaja.Add(new MovimientoCaja
            {
                AperturaId = aperturaId, Tipo = TipoMovimientoCaja.Entrada, Concepto = ConceptoMovimientoCaja.Cobro, Monto = monto,
                CobroId = cobro.Id, Detalle = cliente.Nombre, Usuario = actor, FechaUtc = ahora,
            });
        db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Cobro.Registrar", "Cobro", cobro.Id.ToString(), null, JsonSerializer.Serialize(new
        {
            cliente = cliente.Nombre, monto, metodo = metodo.ToString(), referencia, apertura = aperturaId, abonoInicial,
            facturas = reparto.Select(p => new { factura = p.Factura, monto = p.Monto }),
        })));
        await db.SaveChangesAsync();
        return cobro;
    }

    // ---------- Revertir (HU-109) ----------
    /// <summary>
    /// Revierte un cobro: sus facturas vuelven a deber esa parte. Si fue en efectivo y su turno sigue abierto, se resta de ese turno. Si su
    /// turno ya se cerró, ese cierre no cambia y hay que decir si el dinero sale de la caja abierta (<paramref name="saleDeLaCaja"/>, CL-83).
    /// </summary>
    public Task<Resultado> RevertirAsync(int cobroId, string? motivo, string actor, Rol rol, bool? saleDeLaCaja = null) => ConReintentosAsync(async tx =>
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return r.Error("General", SoloAdministrador);
        var texto = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        if (texto is null) return r.Error("Motivo", MotivoObligatorio);
        if (texto.Length > MaxMotivo) return r.Error("Motivo", $"El motivo no puede pasar de {MaxMotivo} caracteres.");

        await FacturaService.EsperarFacturasEnCursoAsync(db);
        var cobro = await db.Cobros.FirstOrDefaultAsync(c => c.Id == cobroId);
        if (cobro is null) return r.Error("General", "El cobro no existe.");
        if (cobro.Estado == EstadoCobro.Revertido) return r.Error("General", YaRevertido);
        // Si una de sus facturas ya se dio por incobrable, la deuda quedaría mitad perdida y mitad por cobrar (CL-86).
        var perdida = await (from d in db.CobroDetalles
                             where d.CobroId == cobroId && db.DeudasIncobrables.Any(i => i.Vigente && i.CuentaId == d.CuentaId)
                             join c in db.CuentasPorCobrar on d.CuentaId equals c.Id
                             join f in db.Facturas on c.FacturaId equals f.Id
                             orderby f.Numero
                             select (int?)f.Numero).FirstOrDefaultAsync();
        if (perdida is { } numero) return r.Error("General", ConIncobrable(numero));

        int? salida = null;
        if (cobro.Metodo == MetodoPago.Efectivo)
        {
            var abierta = await db.Aperturas.AsNoTracking().FirstOrDefaultAsync(a => a.Estado == EstadoApertura.Abierta);
            if (abierta?.Id == cobro.AperturaId) salida = abierta.Id;
            else if (saleDeLaCaja is null) return r.Error("SaleDeLaCaja", FaltaDestino);
            else if (saleDeLaCaja == true)
            {
                if (abierta is null) return r.Error("SaleDeLaCaja", SinCajaParaDevolver);
                var hay = (await new CierreService(db, clock).ResumenAsync(abierta.Id))!.EfectivoEsperado;
                if (hay < cobro.Monto) return r.Error("SaleDeLaCaja", $"En la caja debe haber {Dinero.FormatoDiferencia(hay)} en efectivo: no alcanza para devolver {Dinero.Formato(cobro.Monto)}.");
                salida = abierta.Id;
            }
        }

        var ahora = clock.GetUtcNow().UtcDateTime;
        (cobro.Estado, cobro.RevertidoPor, cobro.FechaReversionUtc, cobro.MotivoReversion) = (EstadoCobro.Revertido, actor, ahora, texto);
        if (salida is { } apertura)
            db.MovimientosCaja.Add(new MovimientoCaja
            {
                AperturaId = apertura, Tipo = TipoMovimientoCaja.Salida, Concepto = ConceptoMovimientoCaja.ReversionCobro, Monto = cobro.Monto,
                CobroId = cobro.Id, Detalle = cobro.Cliente, Usuario = actor, FechaUtc = ahora,
            });
        db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Cobro.Revertir", "Cobro", cobro.Id.ToString(),
            JsonSerializer.Serialize(new { estado = nameof(EstadoCobro.Vigente) }),
            JsonSerializer.Serialize(new { estado = nameof(EstadoCobro.Revertido), cliente = cobro.Cliente, monto = cobro.Monto, metodo = cobro.Metodo.ToString(), motivo = texto, saleDeLaApertura = salida })));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    // ---------- Incobrables (HU-114) ----------
    /// <summary>Las deudas dadas por incobrables, de la más reciente a la más antigua; de un cliente o de todos.</summary>
    public async Task<List<IncobrableVista>> IncobrablesAsync(int? clienteId = null)
    {
        var filas = await (from i in db.DeudasIncobrables.AsNoTracking()
                           where i.Vigente
                           join c in db.CuentasPorCobrar.AsNoTracking() on i.CuentaId equals c.Id
                           where clienteId == null || c.ClienteId == clienteId
                           join f in db.Facturas.AsNoTracking() on c.FacturaId equals f.Id
                           where f.Estado != EstadoFactura.Cancelada
                           join k in db.Clientes.AsNoTracking() on c.ClienteId equals k.Id
                           orderby i.Id descending
                           select new { Datos = i, f.Id, f.Numero, c.ClienteId, k.Nombre }).ToListAsync();
        return filas.Select(x => new IncobrableVista(x.Datos, x.Id, x.Numero, x.ClienteId, x.Nombre)).ToList();
    }

    /// <summary>Lo perdido en el periodo, por el día en que se marcó como incobrable (RF-249).</summary>
    public async Task<decimal> PerdidoAsync(Periodo periodo)
    {
        var (desde, hasta) = (periodo.DesdeUtc, periodo.HastaExclusivoUtc);
        return Dinero.DosDecimales((await IncobrablesAsync()).Where(i => i.Datos.FechaUtc >= desde && i.Datos.FechaUtc < hasta).Sum(i => i.Datos.Monto));
    }

    /// <summary>
    /// Da por incobrable lo que falta por pagar de una factura (RN-73). No toca la factura, las ventas ni la caja.
    /// </summary>
    /// <param name="debeVisto">Lo que debía la factura en la pantalla: si entretanto alguien cobró, no se marca nada (CL-87).</param>
    public Task<Resultado> MarcarIncobrableAsync(int facturaId, string? motivo, string actor, string nombreActor, Rol rol, decimal? debeVisto = null) => ConReintentosAsync(async tx =>
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return r.Error("General", SoloAdministradorIncobrable);
        var texto = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        if (texto is null) return r.Error("Motivo", MotivoIncobrable);
        if (texto.Length > MaxMotivo) return r.Error("Motivo", $"El motivo no puede pasar de {MaxMotivo} caracteres.");

        await FacturaService.EsperarFacturasEnCursoAsync(db);
        if (await DeFacturaAsync(facturaId) is not { } deuda) return r.Error("General", NadaQuePerder);
        if (deuda.EsIncobrable) return r.Error("General", YaIncobrable);
        if (deuda.Estado == EstadoFactura.CancelacionSolicitada) return r.Error("General", ConCancelacionSolicitada);
        if (deuda.Saldo <= 0) return r.Error("General", NadaQuePerder);
        if (debeVisto is { } visto && visto != deuda.Saldo) return r.Error("General", DeudaCambio);

        var ahora = clock.GetUtcNow().UtcDateTime;
        db.DeudasIncobrables.Add(new DeudaIncobrable
        {
            CuentaId = deuda.CuentaId, Monto = deuda.Saldo, Motivo = texto, Usuario = actor, UsuarioNombre = string.IsNullOrWhiteSpace(nombreActor) ? actor : nombreActor, FechaUtc = ahora,
        });
        db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Deuda.Incobrable", "Factura", facturaId.ToString(),
            JsonSerializer.Serialize(new { debe = deuda.Saldo }),
            JsonSerializer.Serialize(new { numero = deuda.NumeroFormato, cliente = deuda.Cliente, incobrable = deuda.Saldo, motivo = texto })));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    /// <summary>Vuelve a poner por cobrar una deuda dada por incobrable, por ejemplo porque el cliente vino a pagar (CL-88).</summary>
    public Task<Resultado> VolverACobrarAsync(int facturaId, string actor, Rol rol) => ConReintentosAsync(async tx =>
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return r.Error("General", SoloAdministradorIncobrable);
        await FacturaService.EsperarFacturasEnCursoAsync(db);
        var fila = await db.DeudasIncobrables.FirstOrDefaultAsync(i => i.Vigente && db.CuentasPorCobrar.Any(c => c.Id == i.CuentaId && c.FacturaId == facturaId));
        if (fila is null) return r.Error("General", NoEsIncobrable);
        var ahora = clock.GetUtcNow().UtcDateTime;
        (fila.Vigente, fila.ReactivadaPor, fila.FechaReactivacionUtc) = (false, actor, ahora);
        db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Deuda.VolverACobrar", "Factura", facturaId.ToString(),
            JsonSerializer.Serialize(new { incobrable = fila.Monto, motivo = fila.Motivo }), JsonSerializer.Serialize(new { debe = fila.Monto })));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return r;
    });

    // ---------- Avisos de crédito dado por un lavador (RF-229) ----------
    public Task<int> ContarAvisosAsync() => db.AvisosCredito.CountAsync(a => a.VistoUtc == null);

    /// <summary>Todos los avisos sin ver y, después, los últimos ya vistos, hasta completar <see cref="MaxAvisos"/>.</summary>
    public async Task<List<AvisoCredito>> AvisosAsync(Rol rol)
    {
        if (rol != Rol.Administrador) return [];
        var avisos = await db.AvisosCredito.AsNoTracking().Where(a => a.VistoUtc == null).OrderByDescending(a => a.Id).ToListAsync();
        if (avisos.Count < MaxAvisos)
            avisos.AddRange(await db.AvisosCredito.AsNoTracking().Where(a => a.VistoUtc != null).OrderByDescending(a => a.Id).Take(MaxAvisos - avisos.Count).ToListAsync());
        return avisos;
    }

    /// <summary>Marca como vistos los avisos hasta el más reciente que había en pantalla: uno que llegó después sigue sin ver.</summary>
    public async Task<Resultado> MarcarAvisosVistosAsync(int hastaId, string actor, Rol rol)
    {
        var r = new Resultado();
        if (rol != Rol.Administrador) return r.Error("General", "Solo el administrador ve los avisos de crédito.");
        foreach (var a in await db.AvisosCredito.Where(a => a.VistoUtc == null && a.Id <= hastaId).ToListAsync())
            (a.VistoPor, a.VistoUtc) = (actor, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync();
        return r;
    }

    // ---------- Soporte ----------
    /// <summary>Ejecuta la operación en una transacción y la reintenta si otro usuario tocó lo mismo a la vez.</summary>
    private async Task<Resultado> ConReintentosAsync(Func<IDbContextTransaction, Task<Resultado>> operacion)
    {
        for (var intento = 1; ; intento++)
        {
            db.ChangeTracker.Clear();
            try { return await db.EnTransaccionAsync(operacion); }
            catch (DbUpdateConcurrencyException) when (intento < MaxIntentos) { await BaseDatos.EsperarReintentoAsync(intento); }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                return new Resultado().Error("General", DeudaCambio);
            }
        }
    }
}
