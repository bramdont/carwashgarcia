using System.Text.Json;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CarwashGarcia.Web.Services;

/// <summary>
/// Línea de lavada del borrador. Los precios no viajan con el borrador: siempre se leen del catálogo. La única excepción es
/// el lavado personalizado: lo que se cobra y lo que gana el lavador se escriben al facturar y no pasan al catálogo (RN-57).
/// </summary>
public class LavadaFila
{
    public int LavadoId { get; set; }
    public int VehiculoId { get; set; }
    public string? Placa { get; set; }
    public int? LavadorId { get; set; }
    /// <summary>Lo escrito como monto del lavado personalizado; en los demás tipos se ignora y manda la tarifa.</summary>
    public string? Monto { get; set; }
    /// <summary>Lo escrito como pago al lavador del lavado personalizado; en los demás tipos se ignora y manda el valor de pago.</summary>
    public string? Pago { get; set; }
}

public class ProductoFila
{
    public int ProductoId { get; set; }
    public int Cantidad { get; set; } = 1;
}

public record BorradorFactura(int? ClienteId, bool AplicaItbis, MetodoPago Metodo, string? Referencia,
    IReadOnlyList<LavadaFila> Lavadas, IReadOnlyList<ProductoFila> Productos, string? PagaCon = null, decimal? TotalVisto = null,
    int? FacturaOrigenId = null, CreditoPedido? Credito = null);

/// <summary>Lo que necesita la pantalla de Facturar para armar una lavada sin consultar al servidor (HU-101).</summary>
public record CombinacionFacturable(int LavadoId, int VehiculoId, decimal Precio, bool Exento, bool Libre, string? Problema);

public record LineaLavadaVista(int Indice, string Lavado, string Vehiculo, string? Placa, int? LavadorId, string? Lavador,
    decimal Precio, bool Exento, decimal Itbis, string? Problema, decimal? PagoEscrito = null);

public record LineaProductoVista(int Indice, string Producto, int Cantidad, decimal Precio, bool Exento, decimal Itbis,
    decimal Importe, int Existencias, string? Advertencia, string? Problema);

/// <summary>Lo que ve el cajero mientras arma la factura: líneas con su precio, problemas, avisos y totales.</summary>
public record VistaFactura(List<LineaLavadaVista> Lavadas, List<LineaProductoVista> Productos,
    decimal Subtotal, decimal Itbis, decimal Total, List<string> Advertencias);

/// <summary>Otra factura del mismo grupo: la primera o una con los productos que se le agregaron (HU-106).</summary>
public record FacturaUnida(int Id, int Numero, decimal Total, MetodoPago Metodo, EstadoFactura Estado, bool EsPrimera)
{
    public string NumeroFormato => Numero.ToString("D8");
}

/// <param name="Unidas">Las demás facturas de su grupo; vacía si no tiene o si quien consulta no puede verlas.</param>
public record FacturaResumen(int Id, int Numero, DateTime FechaUtc, string Cliente, decimal Total, MetodoPago Metodo, EstadoFactura Estado,
    List<FacturaUnida> Unidas)
{
    /// <summary>Su deuda si es a crédito, o null si es al contado (HU-107).</summary>
    public DeudaFactura? Credito { get; init; }
    /// <summary>Se le pueden agregar productos ahora: lo mismo que decide el detalle (RN-64).</summary>
    public bool AdmiteProductos { get; init; }
    public string NumeroFormato => Numero.ToString("D8");
}

public static class ItbisCalculo
{
    /// <summary>ITBIS del 18 % (RN-12).</summary>
    public const decimal Tasa = 0.18m;

    /// <summary>ITBIS de una línea: 18 % del precio base × cantidad si no es exenta, redondeado a 2 decimales por línea (RN-13, S-19).</summary>
    public static decimal Linea(decimal precioBase, int cantidad, bool exento, bool aplica) =>
        aplica && !exento ? decimal.Round(precioBase * cantidad * Tasa, 2, MidpointRounding.AwayFromZero) : 0m;
}

/// <summary>
/// Lo que se devuelve al cliente que paga en efectivo. No cambia el cierre: a la caja entra el total de la factura.
/// La pantalla de Facturar hace la misma cuenta mientras se escribe.
/// </summary>
public static class Devuelta
{
    /// <summary>Lee el monto recibido, con las mismas reglas que los demás montos.</summary>
    public static bool TryLeer(string? texto, out decimal recibido) => Dinero.TryParse(texto, out recibido);

    /// <summary>El monto que se guarda e imprime en la factura: solo en efectivo y si cubre el total. Si no, null; nunca impide facturar.</summary>
    public static decimal? MontoAGuardar(string? pagaCon, MetodoPago metodo, decimal total) =>
        metodo == MetodoPago.Efectivo && TryLeer(pagaCon, out var recibido) && recibido >= total ? recibido : null;

    /// <summary>El texto para el aviso de factura generada, o null si no se paga en efectivo o no hay un monto válido.</summary>
    public static string? Aviso(string? pagaCon, MetodoPago metodo, decimal total)
    {
        if (metodo != MetodoPago.Efectivo || !TryLeer(pagaCon, out var recibido)) return null;
        var d = recibido - total;
        return $"Recibido {Dinero.Formato(recibido)} · " +
               (d > 0 ? $"Devuelva {Dinero.Formato(d)}." : d < 0 ? $"Faltan {Dinero.Formato(-d)}." : "Sin devuelta.");
    }
}

/// <summary>
/// Facturación (EP-05). Cajero, administrador y lavadores facturan sobre la misma apertura de caja y pueden hacerlo a la vez (RN-21, RN-41).
/// El lavador solo factura lavadas y solo consulta las facturas que hizo él (HU-89, RN-52).
/// Una factura generada es inmutable: precios, ITBIS y valores de pago quedan congelados (RNF-05, RNF-06).
/// </summary>
public class FacturaService(AppDbContext db, TimeProvider clock)
{
    public const string SinPermiso = "Su rol no puede facturar.";
    public const string SoloLavadas = "Los productos los factura el cajero o el administrador.";
    public const string ReferenciaObligatoria = "Escriba la referencia del pago con tarjeta o transferencia.";
    public const string ClienteGeneral = "Cliente general";
    public const string ClienteNoDisponible = "El cliente elegido ya no está disponible. Elija otro.";
    public const string SoloCajaAgrega = "Solo el cajero o el administrador agregan productos a una factura.";
    public const string SoloProductosAlAgregar = "A una factura ya generada solo se le agregan productos.";
    public const string SinProductosQueAgregar = "Agregue al menos un producto.";
    public const string TurnoCerradoAlAgregar = "El turno de caja de esa factura ya se cerró: cobre los productos en una factura nueva.";
    public const string CanceladaAlAgregar = "Esa factura está cancelada: cobre los productos en una factura nueva.";
    public const string SolicitadaAlAgregar = "Esa factura tiene una cancelación solicitada: espere a que se resuelva o cobre los productos en una factura nueva.";
    public const string CreditoSinCliente = "Esa factura es de «Cliente general»: los productos que se le agregan solo se cobran al contado.";
    public const int MaxCantidad = 10_000;
    public const int MaxFacturasListadas = 500;
    private const int MaxIntentos = 5;
    private readonly CobroService _cobros = new(db, clock);

    private static bool PuedeFacturar(Rol rol) => rol is Rol.Administrador or Rol.Cajero or Rol.Lavador;

    // ---------- Vista previa mientras se arma la factura (HU-26 a HU-30) ----------
    public async Task<VistaFactura> PrepararAsync(BorradorFactura b) => (await EvaluarAsync(b)).Vista;

    /// <summary>Por qué una combinación no se puede facturar, o null si está completa (HU-15 criterio 3, CL-05).</summary>
    public async Task<string?> ProblemaDeCombinacionAsync(int lavadoId, int vehiculoId, string? monto = null, string? pago = null)
    {
        var lavado = await db.TiposLavado.AsNoTracking().FirstOrDefaultAsync(t => t.Id == lavadoId);
        var vehiculo = await db.TiposVehiculo.AsNoTracking().FirstOrDefaultAsync(t => t.Id == vehiculoId);
        if (lavado is null || vehiculo is null) return "La combinación no existe.";
        var c = await db.Combinaciones.AsNoTracking().FirstOrDefaultAsync(x => x.TipoLavadoId == lavadoId && x.TipoVehiculoId == vehiculoId);
        return FaltaDe(c, lavado, vehiculo.Nombre) ?? ProblemaDeMontos(lavado, monto, pago);
    }

    public static readonly string MontoInvalido = $"escriba el monto de la lavada, mayor que cero, de hasta {Dinero.Formato(Dinero.Maximo)} y con máximo 2 decimales";

    public static readonly string PagoInvalido = $"escriba el pago al lavador, mayor que cero, de hasta {Dinero.Formato(Dinero.Maximo)} y con máximo 2 decimales";
    public const string PagoMayorQueMonto = "el pago al lavador no puede ser mayor que el monto de la lavada";

    private static string? ProblemaDeMontos(TipoLavado lavado, string? monto, string? pago) // CL-68
    {
        if (!lavado.MontoAlFacturar) return null;
        if (!Dinero.TryParse(monto, out var m)) return MontoInvalido;
        if (!Dinero.TryParse(pago, out var p)) return PagoInvalido;
        return p > m ? PagoMayorQueMonto : null;
    }

    /// <summary>El precio de cada lavado × vehículo, o por qué no se puede facturar. No incluye el valor de pago al lavador.</summary>
    public async Task<List<CombinacionFacturable>> CombinacionesAsync()
    {
        var lavados = await db.TiposLavado.AsNoTracking().Where(t => !t.Eliminado).ToListAsync();
        var vehiculos = await db.TiposVehiculo.AsNoTracking().ToListAsync();
        var registradas = (await db.Combinaciones.AsNoTracking().ToListAsync()).ToDictionary(c => (c.TipoLavadoId, c.TipoVehiculoId));
        return (from l in lavados
                from v in vehiculos
                let c = registradas.GetValueOrDefault((l.Id, v.Id))
                select new CombinacionFacturable(l.Id, v.Id, l.MontoAlFacturar ? 0m : c?.Tarifa ?? 0m, l.ExentoItbis, l.MontoAlFacturar, FaltaDe(c, l, v.Nombre))).ToList();
    }

    // ---------- Generar la factura (HU-31, HU-32) ----------
    /// <summary>
    /// Valida todo y registra la factura en una sola transacción: numeración consecutiva, factura con sus líneas congeladas,
    /// descuento de existencias y movimientos de salida. Si algo falla no queda nada registrado (RNF-22).
    /// </summary>
    public async Task<(Resultado Resultado, int? FacturaId)> GenerarAsync(BorradorFactura b, string actor, string nombreActor, Rol rol)
    {
        var r = new Resultado();
        if (!PuedeFacturar(rol)) return (r.Error("General", SinPermiso), null);

        var referencia = string.IsNullOrWhiteSpace(b.Referencia) ? null : b.Referencia.Trim();
        if (referencia?.Length > 50) r.Error("Referencia", "La referencia no puede pasar de 50 caracteres.");
        if (!Enum.IsDefined(b.Metodo)) r.Error("Metodo", "Elija un método de pago.");
        var abono = 0m;
        if (b.Credito is { } pedido)
        {
            if (b.ClienteId is null && b.FacturaOrigenId is null) r.Error("ClienteId", CobroService.ClienteObligatorio); // RN-67
            if (!string.IsNullOrWhiteSpace(pedido.Abono) && !Dinero.TryParse(pedido.Abono, out abono, permitirCero: true)) r.Error("Abono", CobroService.AbonoInvalido);
            var vence = pedido.Vence ?? await _cobros.VencimientoPropuestoAsync();
            if (_cobros.ProblemaDeVencimiento(vence) is { } problema) r.Error("Vence", problema);
            b = b with { Credito = pedido with { Vence = vence }, Metodo = abono > 0 ? b.Metodo : MetodoPago.Efectivo };
        }
        if (rol == Rol.Lavador)
        {
            if (b.FacturaOrigenId is not null) return (r.Error("General", SoloCajaAgrega), null); // RF-220
            if (b.Productos.Count > 0) return (r.Error("General", SoloLavadas), null); // RF-174
            // RF-175: sin efectivo de por medio el cuadre no detecta un cobro que no se hizo; la referencia permite comprobarlo.
            if (b.Metodo != MetodoPago.Efectivo && referencia is null && (b.Credito is null || abono > 0)) r.Error("Referencia", ReferenciaObligatoria);
        }
        if (b.FacturaOrigenId is not null && b.Lavadas.Count > 0) r.Error("General", SoloProductosAlAgregar); // RN-64
        else if (b.Lavadas.Count == 0 && b.Productos.Count == 0) // CL-06
            r.Error("General", b.FacturaOrigenId is null ? "Agregue al menos una lavada o un producto para generar la factura." : SinProductosQueAgregar);
        if (!r.Ok) return (r, null);

        for (var intento = 1; ; intento++)
        {
            db.ChangeTracker.Clear();
            try
            {
                return await IntentarAsync(b, abono, referencia, actor, string.IsNullOrWhiteSpace(nombreActor) ? actor : nombreActor, rol, r);
            }
            catch (DbUpdateConcurrencyException) when (intento < MaxIntentos)
            {
                // Otro usuario movió las existencias del mismo producto entre nuestra lectura y el guardado: se reintenta con los datos nuevos.
                await BaseDatos.EsperarReintentoAsync(intento);
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();
                return (r.Error("General", "Las existencias cambiaron mientras se generaba la factura. Intente de nuevo."), null);
            }
        }
    }

    // Si se sale sin confirmar, la transacción se revierte completa (también el incremento del contador: sin saltos de número).
    private Task<(Resultado, int?)> IntentarAsync(BorradorFactura b, decimal abono, string? referencia, string actor, string nombreActor, Rol rol, Resultado r) =>
        db.EnTransaccionAsync(tx => GenerarEnTransaccionAsync(tx, b, abono, referencia, actor, nombreActor, rol, r));

    private async Task<(Resultado, int?)> GenerarEnTransaccionAsync(IDbContextTransaction tx, BorradorFactura b, decimal abono, string? referencia, string actor, string nombreActor, Rol rol, Resultado r)
    {

        // La primera escritura toma el bloqueo: las demás facturas esperan aquí y leen el estado ya actualizado (RNF-22).
        var numero = await SiguienteNumeroAsync();

        var apertura = await db.Aperturas.AsNoTracking().FirstOrDefaultAsync(a => a.Estado == EstadoApertura.Abierta);
        if (apertura is null) return (r.Error("General", rol == Rol.Lavador ? CajaService.CajaCerradaLavador : CajaService.CajaCerrada), null); // HU-25, CL-19

        // Productos que se agregan a otra factura: heredan su cliente y su ITBIS, no lo que envíe la pantalla (RN-65). Se lee con el
        // bloqueo tomado, así que una cancelación simultánea ya terminó o va a encontrar esta factura.
        Factura? origen = null;
        if (b.FacturaOrigenId is { } origenId)
        {
            origen = await PrimeraAsync(origenId);
            if (origen is null) return (r.Error("General", "La factura no existe."), null);
            if (NoAdmiteProductos(origen.Estado, origen.AperturaId, apertura.Id) is { } motivo) return (r.Error("General", motivo), null);
            b = b with { ClienteId = null, AplicaItbis = origen.AplicaItbis };
        }

        // «Cliente general» es no elegir ninguno (CL-07). El nombre queda escrito en la factura: renombrar al cliente no la cambia.
        var cliente = b.ClienteId is { } clienteId ? await db.Clientes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == clienteId) : null;
        if (b.ClienteId is not null && cliente is not { Activo: true }) return (r.Error("ClienteId", ClienteNoDisponible), null); // CL-76

        // Al agregar productos, el crédito es para el cliente de la primera factura o, si esa se pasó a crédito, para quien la debe.
        var deudor = cliente;
        if (b.Credito is not null && origen is not null)
        {
            var deudorId = origen.ClienteId ?? await db.CuentasPorCobrar.Where(c => c.FacturaId == origen.Id).Select(c => (int?)c.ClienteId).FirstOrDefaultAsync();
            if (deudorId is null) return (r.Error("General", CreditoSinCliente), null);
            deudor = await db.Clientes.AsNoTracking().FirstAsync(c => c.Id == deudorId);
            if (!deudor.Activo) return (r.Error("General", ClienteNoDisponible), null);
        }

        var ev = await EvaluarAsync(b);
        if (ev.Errores.Count > 0)
        {
            foreach (var (clave, mensaje) in ev.Errores) r.Error(clave, mensaje);
            return (r, null);
        }

        var v = ev.Vista;
        // Se factura con los precios vigentes (S-13), pero no con un total distinto del que vio quien cobra (RN-59, CL-69).
        if (b.TotalVisto is { } visto && visto != v.Total)
            return (r.Error("General", $"Los precios cambiaron mientras armaba la factura: el total era {Dinero.Formato(visto)} y ahora es {Dinero.Formato(v.Total)}. Revíselo y vuelva a generarla."), null);

        if (b.Credito is not null && abono >= v.Total) return (r.Error("Abono", CobroService.AbonoCubreTodo), null); // CL-81

        var ahora = clock.GetUtcNow().UtcDateTime;
        var factura = new Factura
        {
            Numero = numero, AperturaId = apertura.Id, FechaUtc = ahora, Cliente = origen?.Cliente ?? cliente?.Nombre ?? ClienteGeneral, ClienteId = origen?.ClienteId ?? cliente?.Id, FacturaOrigenId = origen?.Id,
            CajeroUsuario = actor, CajeroNombre = nombreActor, AplicaItbis = b.AplicaItbis,
            MetodoPago = b.Metodo, ReferenciaPago = b.Metodo == MetodoPago.Efectivo || b.Credito is not null ? null : referencia, // la del abono va en su cobro
            MontoRecibido = b.Credito is null ? Devuelta.MontoAGuardar(b.PagaCon, b.Metodo, v.Total) : null,
            Subtotal = v.Subtotal, Itbis = v.Itbis, Total = v.Total, Estado = EstadoFactura.Generada,
            Lavadas = ev.Lavadas.Select(l => new FacturaLavada
            {
                TipoLavadoId = l.Lavado.Id, TipoVehiculoId = l.Vehiculo.Id, Lavado = l.Lavado.Nombre, Vehiculo = l.Vehiculo.Nombre,
                Placa = l.Fila.Placa, LavadorId = l.Lavador.Id, LavadorNombre = l.Lavador.Nombre,
                PrecioBase = l.Tarifa, ExentoItbis = l.Exento, Itbis = l.Itbis, ValorPago = l.ValorPago, // congelados (CL-26)
            }).ToList(),
            Productos = ev.Productos.Select(p => new FacturaProducto
            {
                ProductoId = p.Producto.Id, Producto = p.Producto.Nombre, Cantidad = p.Fila.Cantidad,
                PrecioBase = p.Producto.Precio, Costo = p.Producto.Costo, ExentoItbis = p.Producto.ExentoItbis, Itbis = p.Itbis,
            }).ToList(),
        };
        db.Facturas.Add(factura);
        await db.SaveChangesAsync();

        // Por cada producto: salida vinculada a la factura y descuento de existencias, aunque queden negativas (CL-01).
        foreach (var p in ev.Productos)
        {
            p.Producto.Existencias -= p.Fila.Cantidad;
            db.Movimientos.Add(new MovimientoInventario
            {
                ProductoId = p.Producto.Id, Tipo = TipoMovimiento.Salida, Cantidad = p.Fila.Cantidad,
                Motivo = $"Venta factura {factura.NumeroFormato}", Origen = OrigenMovimiento.Venta, FacturaId = factura.Id,
                Usuario = actor, FechaUtc = ahora,
            });
        }
        var registro = new Dictionary<string, object?>
        {
            ["numero"] = factura.NumeroFormato, ["apertura"] = apertura.Id, ["total"] = factura.Total,
            ["metodo"] = b.Credito is null ? factura.MetodoPago.ToString() : "A crédito",
        };
        if (origen is not null) registro["unidaA"] = origen.NumeroFormato;
        if (b.Credito is { Vence: { } vence })
        {
            var cuenta = await _cobros.DarCreditoAsync(factura, deudor!, vence, abono, b.Metodo == MetodoPago.Efectivo ? null : referencia, actor, nombreActor, rol, ahora);
            (registro["cliente"], registro["abono"], registro["vence"]) = (deudor!.Nombre, abono, cuenta.Vencimiento.ToString("yyyy-MM-dd"));
        }
        db.AuditLogs.Add(AuditLog.Nuevo(ahora, actor, "Factura.Generar", "Factura", factura.Id.ToString(), null, JsonSerializer.Serialize(registro)));
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        r.Avisos.AddRange(v.Advertencias);
        return (r, factura.Id);
    }

    // ---------- Productos agregados a una factura (HU-106) ----------
    /// <summary>La primera factura del grupo: la indicada o, si esta ya es de productos agregados, aquella a la que se agregaron.</summary>
    private async Task<Factura?> PrimeraAsync(int id)
    {
        var f = await db.Facturas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return f?.FacturaOrigenId is { } primera ? await db.Facturas.AsNoTracking().FirstAsync(x => x.Id == primera) : f;
    }

    private static string? NoAdmiteProductos(EstadoFactura primera, int aperturaId, int? aperturaAbiertaId) => primera switch
    {
        EstadoFactura.Cancelada => CanceladaAlAgregar,
        EstadoFactura.CancelacionSolicitada => SolicitadaAlAgregar,
        _ => aperturaId == aperturaAbiertaId ? null : TurnoCerradoAlAgregar,
    };

    /// <summary>
    /// La factura a la que se le agregan productos y, si no se puede, por qué. Se puede mientras siga abierto su turno de caja y no
    /// esté cancelada ni en proceso de cancelación (RN-64).
    /// </summary>
    public async Task<(Factura? Primera, string? Problema)> ParaAgregarProductosAsync(int id, Rol rol)
    {
        if (rol is not (Rol.Administrador or Rol.Cajero)) return (null, SoloCajaAgrega);
        if (await PrimeraAsync(id) is not { } f) return (null, "La factura no existe.");
        return (f, NoAdmiteProductos(f.Estado, f.AperturaId, await AperturaAbiertaAsync()));
    }

    private Task<int?> AperturaAbiertaAsync() =>
        db.Aperturas.AsNoTracking().Where(a => a.Estado == EstadoApertura.Abierta).Select(a => (int?)a.Id).FirstOrDefaultAsync();

    /// <summary>
    /// Todas las facturas del grupo con sus líneas, de la primera a la última, incluida la indicada y las canceladas; vacía si no está
    /// unida a otra. El lavador no las ve: solo consulta las que hizo él (RF-176).
    /// </summary>
    public async Task<List<Factura>> GrupoAsync(Factura f, Rol rol)
    {
        if (rol is not (Rol.Administrador or Rol.Cajero)) return [];
        var primera = f.FacturaOrigenId ?? f.Id;
        var grupo = await db.Facturas.AsNoTracking().Include(x => x.Lavadas).Include(x => x.Productos).AsSplitQuery()
            .Where(x => x.Id == primera || x.FacturaOrigenId == primera).OrderBy(x => x.Numero).ToListAsync();
        return grupo.Count > 1 ? grupo : [];
    }

    /// <summary>Siguiente número de factura (RN-16). Debe llamarse dentro de la transacción: es lo primero que se escribe.</summary>
    private async Task<int> SiguienteNumeroAsync()
    {
        var filas = await db.Secuencias.Where(s => s.Nombre == Secuencia.NombreFactura)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Ultimo, x => x.Ultimo + 1));
        if (filas == 0)
        {
            db.Secuencias.Add(new Secuencia { Nombre = Secuencia.NombreFactura, Ultimo = 1 });
            await db.SaveChangesAsync();
            return 1;
        }
        return await db.Secuencias.AsNoTracking().Where(s => s.Nombre == Secuencia.NombreFactura).Select(s => s.Ultimo).SingleAsync();
    }

    /// <summary>
    /// Toma el bloqueo de la numeración sin gastar un número: espera a que terminen las facturas en curso y las siguientes esperan
    /// a esta transacción. Lo usan el cierre de caja y la cancelación para que ninguna factura quede en una apertura sin sumarse a
    /// su cierre (HU-90). Debe llamarse dentro de la transacción, antes de leer. Sin ninguna factura aún no hay nada que bloquear.
    /// </summary>
    public static Task EsperarFacturasEnCursoAsync(AppDbContext db) =>
        db.Secuencias.Where(s => s.Nombre == Secuencia.NombreFactura).ExecuteUpdateAsync(s => s.SetProperty(x => x.Ultimo, x => x.Ultimo));

    // ---------- Evaluación del borrador contra el catálogo ----------
    private sealed record LavadaEval(LavadaFila Fila, TipoLavado Lavado, TipoVehiculo Vehiculo, Usuario Lavador, decimal Tarifa, decimal ValorPago, bool Exento, decimal Itbis);
    private sealed record ProductoEval(ProductoFila Fila, Producto Producto, decimal Itbis);
    private sealed record Evaluacion(VistaFactura Vista, Dictionary<string, string> Errores, List<LavadaEval> Lavadas, List<ProductoEval> Productos);

    private async Task<Evaluacion> EvaluarAsync(BorradorFactura b)
    {
        var lavadoIds = b.Lavadas.Select(l => l.LavadoId).Distinct().ToList();
        var vehiculoIds = b.Lavadas.Select(l => l.VehiculoId).Distinct().ToList();
        var lavadorIds = b.Lavadas.Where(l => l.LavadorId is not null).Select(l => l.LavadorId!.Value).Distinct().ToList();
        var productoIds = b.Productos.Select(p => p.ProductoId).Distinct().ToList();

        var lavados = await db.TiposLavado.AsNoTracking().Where(t => lavadoIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id);
        var vehiculos = await db.TiposVehiculo.AsNoTracking().Where(t => vehiculoIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id);
        var combinaciones = (await db.Combinaciones.AsNoTracking().Where(c => lavadoIds.Contains(c.TipoLavadoId)).ToListAsync())
            .ToDictionary(c => (c.TipoLavadoId, c.TipoVehiculoId));
        var lavadores = await db.Usuarios.AsNoTracking().Where(u => lavadorIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id);
        var productos = await db.Productos.Where(p => productoIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id); // con seguimiento: se les descuenta la existencia

        var errores = new Dictionary<string, string>();
        var lineasLavada = new List<LineaLavadaVista>();
        var evalLavadas = new List<LavadaEval>();
        for (var i = 0; i < b.Lavadas.Count; i++)
        {
            var f = b.Lavadas[i];
            var n = i + 1;
            lavados.TryGetValue(f.LavadoId, out var lavado);
            vehiculos.TryGetValue(f.VehiculoId, out var vehiculo);
            combinaciones.TryGetValue((f.LavadoId, f.VehiculoId), out var combo);
            Usuario? lavador = f.LavadorId is { } id && lavadores.TryGetValue(id, out var u) ? u : null;

            string? problema = null;
            if (lavado is null || vehiculo is null) problema = "el tipo de lavado o de vehículo ya no existe";
            else if ((FaltaDe(combo, lavado, vehiculo.Nombre) ?? ProblemaDeMontos(lavado, f.Monto, f.Pago)) is { } falta) problema = falta; // CL-05
            else if (f.LavadorId is null) problema = "no tiene lavador asignado"; // CL-04
            else if (lavador is null || lavador.Rol != Rol.Lavador || !lavador.Activo) problema = "el lavador seleccionado no está activo";

            var libre = lavado is { MontoAlFacturar: true };
            var tarifa = libre ? (Dinero.TryParse(f.Monto, out var monto) ? monto : 0m) : combo?.Tarifa ?? 0m;
            var pago = libre ? (Dinero.TryParse(f.Pago, out var escrito) ? escrito : 0m) : combo?.ValorPago ?? 0m;
            var exento = lavado?.ExentoItbis ?? false;
            var itbis = ItbisCalculo.Linea(tarifa, 1, exento, b.AplicaItbis);
            lineasLavada.Add(new LineaLavadaVista(n, lavado?.Nombre ?? "(desconocido)", vehiculo?.Nombre ?? "(desconocido)", f.Placa,
                f.LavadorId, lavador?.Nombre, tarifa, exento, itbis, problema, libre && problema is null ? pago : null));
            if (problema is not null) errores[$"Lavada_{n}"] = $"Lavada {n} ({lavado?.Nombre} × {vehiculo?.Nombre}): {problema}.";
            else evalLavadas.Add(new LavadaEval(f, lavado!, vehiculo!, lavador!, tarifa, pago, exento, itbis));
        }

        // Existencias pedidas por producto en toda la factura, para advertir si no alcanzan (CL-01, CL-02).
        var pedidas = b.Productos.Where(p => p.Cantidad > 0).GroupBy(p => p.ProductoId).ToDictionary(g => g.Key, g => g.Sum(p => p.Cantidad));
        var advertencias = new List<string>();
        var lineasProducto = new List<LineaProductoVista>();
        var evalProductos = new List<ProductoEval>();
        for (var i = 0; i < b.Productos.Count; i++)
        {
            var f = b.Productos[i];
            var n = i + 1;
            productos.TryGetValue(f.ProductoId, out var p);
            string? problema = null;
            if (p is null) problema = "el producto ya no existe";
            else if (!p.Activo) problema = $"«{p.Nombre}» está dado de baja y no se puede facturar"; // CL-03
            else if (f.Cantidad < 1 || f.Cantidad > MaxCantidad) problema = $"la cantidad debe ser un entero entre 1 y {MaxCantidad:N0}";

            var precio = p?.Precio ?? 0m;
            var cantidad = Math.Max(f.Cantidad, 0);
            var exento = p?.ExentoItbis ?? false;
            var itbis = ItbisCalculo.Linea(precio, cantidad, exento, b.AplicaItbis);
            string? advertencia = null;
            if (p is { Activo: true } && problema is null && pedidas.GetValueOrDefault(p.Id) > p.Existencias)
            {
                advertencia = $"«{p.Nombre}»: se facturan {pedidas[p.Id]} y hay {p.Existencias} en existencias. Actualice la existencia en el almacén; puede continuar.";
                if (!advertencias.Contains(advertencia)) advertencias.Add(advertencia);
            }
            lineasProducto.Add(new LineaProductoVista(n, p?.Nombre ?? "(desconocido)", f.Cantidad, precio, exento, itbis, precio * cantidad, p?.Existencias ?? 0, advertencia, problema));
            if (problema is not null) errores[$"Producto_{n}"] = $"Producto {n}: {problema}.";
            else evalProductos.Add(new ProductoEval(f, p!, itbis));
        }

        var subtotal = lineasLavada.Sum(l => l.Precio) + lineasProducto.Sum(p => p.Importe);
        var totalItbis = lineasLavada.Sum(l => l.Itbis) + lineasProducto.Sum(p => p.Itbis);
        var vista = new VistaFactura(lineasLavada, lineasProducto, subtotal, totalItbis, subtotal + totalItbis, advertencias);
        return new Evaluacion(vista, errores, evalLavadas, evalProductos);
    }

    private static string? FaltaDe(Combinacion? c, TipoLavado lavado, string vehiculo) => lavado.Eliminado
        ? $"el tipo de lavado {lavado.Nombre} fue eliminado y ya no se factura" // CL-67
        : (c?.Tarifa is null && !lavado.MontoAlFacturar, c?.ValorPago is null && !lavado.MontoAlFacturar) switch
        {
            (true, true) => $"la combinación {lavado.Nombre} × {vehiculo} no tiene tarifa ni valor de pago",
            (true, _) => $"la combinación {lavado.Nombre} × {vehiculo} no tiene tarifa",
            (_, true) => $"la combinación {lavado.Nombre} × {vehiculo} no tiene valor de pago",
            _ => null,
        };

    // ---------- Consulta (HU-33, HU-36) ----------
    /// <summary>Las facturas que puede ver quien consulta: el lavador, solo las que hizo él; el cajero y el administrador, todas (RF-176).</summary>
    private static IQueryable<Factura> VisiblesPara(IQueryable<Factura> q, string actor, Rol rol) =>
        rol is Rol.Administrador or Rol.Cajero ? q : q.Where(f => f.CajeroUsuario == actor);

    /// <summary>Lo mismo que <see cref="ListarAsync"/>, pero solo con las facturas que puede ver quien consulta. Es la que usan las páginas.</summary>
    public Task<List<FacturaResumen>> ListarVisiblesAsync(string actor, Rol rol, int? numero = null, DateOnly? desde = null, DateOnly? hasta = null, MetodoPago? metodo = null, bool aCredito = false) =>
        ListarAsync(VisiblesPara(db.Facturas.AsNoTracking(), actor, rol), numero, desde, hasta, metodo, aCredito, conUnidas: rol is Rol.Administrador or Rol.Cajero);

    /// <summary>La factura, o null si no existe o si quien consulta no puede verla (CL-54). Es la que usan las páginas.</summary>
    public Task<Factura?> ObtenerVisibleAsync(int id, string actor, Rol rol) =>
        VisiblesPara(db.Facturas.AsNoTracking(), actor, rol).Include(f => f.Lavadas).Include(f => f.Productos).FirstOrDefaultAsync(f => f.Id == id);

    /// <summary>Facturas de la más reciente a la más antigua, con búsqueda por número y por rango de fechas (en hora local).</summary>
    public Task<List<FacturaResumen>> ListarAsync(int? numero = null, DateOnly? desde = null, DateOnly? hasta = null) =>
        ListarAsync(db.Facturas.AsNoTracking(), numero, desde, hasta, null, false, conUnidas: true);

    private async Task<List<FacturaResumen>> ListarAsync(IQueryable<Factura> q, int? numero, DateOnly? desde, DateOnly? hasta, MetodoPago? metodo, bool aCredito, bool conUnidas)
    {
        if (numero is { } n) q = q.Where(f => f.Numero == n);
        if (desde is { } d) { var u = ALocalUtc(d); q = q.Where(f => f.FechaUtc >= u); }
        if (hasta is { } h) { var u = ALocalUtc(h.AddDays(1)); q = q.Where(f => f.FechaUtc < u); }
        // Una factura a crédito no se pagó con un método: su filtro es «A crédito» (RF-239).
        if (aCredito) q = q.Where(f => db.CuentasPorCobrar.Any(c => c.FacturaId == f.Id));
        else if (metodo is { } m) q = q.Where(f => f.MetodoPago == m && !db.CuentasPorCobrar.Any(c => c.FacturaId == f.Id));
        var filas = await q.OrderByDescending(f => f.Numero).Take(MaxFacturasListadas + 1)
            .Select(f => new { f.Id, f.Numero, f.FechaUtc, f.Cliente, f.Total, f.MetodoPago, f.Estado, f.FacturaOrigenId, f.AperturaId }).ToListAsync();

        // Las facturas unidas (HU-106) son pocas: se leen aparte y se reparten por grupo, sin complicar la consulta de la lista.
        var grupos = Enumerable.Empty<(int Primera, FacturaUnida Factura)>().ToLookup(x => x.Primera, x => x.Factura);
        // A cuáles se les pueden agregar productos: lo decide la primera factura de cada grupo.
        var admiten = new HashSet<int>();
        if (conUnidas && filas.Count > 0)
        {
            var primeras = filas.Select(f => f.FacturaOrigenId ?? f.Id).Distinct().ToList();
            var agregadas = await db.Facturas.AsNoTracking().Where(f => f.FacturaOrigenId != null && primeras.Contains(f.FacturaOrigenId.Value))
                .Select(f => new { Primera = f.FacturaOrigenId!.Value, f.Id, f.Numero, f.Total, f.MetodoPago, f.Estado }).ToListAsync();
            var conAgregadas = agregadas.Select(f => f.Primera).Distinct().ToList();
            var originales = conAgregadas.Count == 0 ? [] : await db.Facturas.AsNoTracking().Where(f => conAgregadas.Contains(f.Id))
                .Select(f => new { Primera = f.Id, f.Id, f.Numero, f.Total, f.MetodoPago, f.Estado, f.AperturaId }).ToListAsync();
            var abierta = await AperturaAbiertaAsync();
            admiten = filas.Where(f => f.FacturaOrigenId is null).Select(f => (f.Id, f.Estado, f.AperturaId))
                .Concat(originales.Select(f => (f.Id, f.Estado, f.AperturaId)))
                .Where(f => NoAdmiteProductos(f.Estado, f.AperturaId, abierta) is null).Select(f => f.Id).ToHashSet();
            grupos = originales.Select(f => new { f.Primera, f.Id, f.Numero, f.Total, f.MetodoPago, f.Estado }).Concat(agregadas).OrderBy(f => f.Numero)
                .ToLookup(f => f.Primera, f => new FacturaUnida(f.Id, f.Numero, f.Total, f.MetodoPago, f.Estado, f.Id == f.Primera));
        }
        var creditos = await CobroService.DeFacturasAsync(db, filas.Select(f => f.Id).ToList());
        return filas.Select(f => new FacturaResumen(f.Id, f.Numero, f.FechaUtc, f.Cliente, f.Total, f.MetodoPago, f.Estado,
            grupos[f.FacturaOrigenId ?? f.Id].Where(u => u.Id != f.Id).ToList())
            { Credito = creditos.GetValueOrDefault(f.Id), AdmiteProductos = admiten.Contains(f.FacturaOrigenId ?? f.Id) }).ToList();
    }

    /// <summary>
    /// Lavadas de facturas que no están canceladas. Es la base de los pendientes de pago (EP-09, RF-59) y del historial
    /// del lavador (EP-10, que oculta las canceladas; el administrador las sigue viendo con la consulta sin este filtro).
    /// </summary>
    public IQueryable<FacturaLavada> LavadasVigentes() =>
        db.FacturaLavadas.Where(l => db.Facturas.Any(f => f.Id == l.FacturaId && f.Estado != EstadoFactura.Cancelada));

    /// <summary>Facturas que entran en el cierre de una apertura: las canceladas quedan excluidas (EP-07, RF-60).</summary>
    public IQueryable<Factura> FacturasDelCierre(int aperturaId) =>
        db.Facturas.Where(f => f.AperturaId == aperturaId && f.Estado != EstadoFactura.Cancelada);

    public Task<Factura?> ObtenerAsync(int id) =>
        db.Facturas.AsNoTracking().Include(f => f.Lavadas).Include(f => f.Productos).FirstOrDefaultAsync(f => f.Id == id);

    private static DateTime ALocalUtc(DateOnly dia) =>
        DateTime.SpecifyKind(dia.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime();
}
