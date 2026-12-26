using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Tests;

/// <summary>
/// HU-32 / RNF-23: varios usuarios generan facturas al mismo tiempo con el mismo producto y se verifica que no haya
/// números duplicados ni saltos, ni movimientos perdidos. Los escenarios se ejecutan sobre cada motor: SQLite (siempre)
/// y SQL Server (cuando hay uno disponible, ver <see cref="SqlServerPrueba"/>). Cada usuario usa su propia conexión.
/// </summary>
public abstract class EscenariosConcurrencia : IDisposable
{
    protected const int ExistenciasIniciales = 1000;
    private readonly Func<AppDbContext> _crearContexto;
    private readonly RelojPrueba _reloj = new();
    private readonly int _productoId, _lavadorId;

    protected EscenariosConcurrencia(Func<AppDbContext> crearContexto, Action<AppDbContext> crearEsquema)
    {
        _crearContexto = crearContexto;
        using var db = Contexto();
        crearEsquema(db);
        DbSeeder.SembrarCatalogosAsync(db).GetAwaiter().GetResult();
        db.Configuraciones.Add(new Configuracion { Clave = ConfiguracionService.CreditoDias, Valor = "30" });

        var lavador = new Usuario { Nombre = "Luis Lavador", NombreUsuario = "lavador1", Rol = Rol.Lavador };
        lavador.PasswordHash = new PasswordHasher<Usuario>().HashPassword(lavador, "Secreta123");
        db.Usuarios.Add(lavador);
        db.Productos.Add(new Producto { Nombre = "Cera", Precio = 100m, Existencias = ExistenciasIniciales });
        db.Combinaciones.Add(new Combinacion { TipoLavadoId = 1, TipoVehiculoId = 2, Tarifa = 250m, ValorPago = 100m });
        db.SaveChanges();
        _productoId = db.Productos.Single().Id;
        _lavadorId = lavador.Id;
        Assert.True(new CajaService(db, _reloj).AbrirAsync("0", "cajero1", Rol.Cajero).GetAwaiter().GetResult().Ok);
    }

    private AppDbContext Contexto() => _crearContexto();

    public abstract void Dispose();

    protected async Task FacturasSimultaneasAsync(int usuarios, int facturasPorUsuario)
    {
        const int cantidadPorFactura = 3;
        var arranque = new TaskCompletionSource();

        // Cada usuario trabaja con su propia conexión, como dos sesiones del portal; el administrador factura en paralelo con el cajero.
        var tareas = Enumerable.Range(0, usuarios).Select(u => Task.Run(async () =>
        {
            await arranque.Task;
            var rol = u % 2 == 0 ? Rol.Cajero : Rol.Administrador;
            var numeros = new List<int>();
            for (var i = 0; i < facturasPorUsuario; i++)
            {
                await using var db = Contexto(); // una petición = un contexto nuevo
                var borrador = new BorradorFactura(null, true, MetodoPago.Efectivo, null,
                    [new LavadaFila { LavadoId = 1, VehiculoId = 2, LavadorId = _lavadorId }],
                    [new ProductoFila { ProductoId = _productoId, Cantidad = cantidadPorFactura }]);
                var (r, id) = await new FacturaService(db, _reloj).GenerarAsync(borrador, $"usuario{u}", $"Usuario {u}", rol);
                Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
                numeros.Add(await db.Facturas.Where(f => f.Id == id).Select(f => f.Numero).SingleAsync());
            }
            return numeros;
        })).ToList();

        arranque.SetResult(); // todos arrancan a la vez
        var recibidos = (await Task.WhenAll(tareas)).SelectMany(n => n).ToList();

        var total = usuarios * facturasPorUsuario;
        await using var verif = Contexto();

        // Números: ni duplicados ni saltos (RN-16, CL-20).
        Assert.Equal(total, recibidos.Count);
        Assert.Equal(Enumerable.Range(1, total), recibidos.OrderBy(n => n));
        Assert.Equal(Enumerable.Range(1, total), await verif.Facturas.OrderBy(f => f.Numero).Select(f => f.Numero).ToListAsync());
        Assert.Equal(total, await verif.Secuencias.Where(s => s.Nombre == Secuencia.NombreFactura).Select(s => s.Ultimo).SingleAsync());

        // Existencias y movimientos: no se pierde ninguna salida.
        var producto = await verif.Productos.AsNoTracking().SingleAsync();
        Assert.Equal(ExistenciasIniciales - total * cantidadPorFactura, producto.Existencias);
        var ventas = await verif.Movimientos.AsNoTracking().Where(m => m.Origen == OrigenMovimiento.Venta).ToListAsync();
        Assert.Equal(total, ventas.Count);
        Assert.Equal(total * cantidadPorFactura, ventas.Sum(m => m.Cantidad));
        Assert.Equal(total, ventas.Select(m => m.FacturaId).Distinct().Count()); // cada salida vinculada a su propia factura

        // Cada factura quedó completa, con su lavada y su producto.
        Assert.Equal(total, await verif.FacturaLavadas.CountAsync());
        Assert.Equal(total, await verif.FacturaProductos.CountAsync());
        Assert.All(await verif.Facturas.AsNoTracking().ToListAsync(), f => Assert.Equal(1, f.AperturaId));
    }

    /// <summary>Dos administradores resuelven lo mismo a la vez: solo uno gana y las existencias vuelven una sola vez.</summary>
    protected async Task DosAdministradoresCancelanAsync(bool conSolicitud)
    {
        int facturaId, solicitudId = 0;
        await using (var db = Contexto())
        {
            var b = new BorradorFactura(null, false, MetodoPago.Efectivo, null, [], [new ProductoFila { ProductoId = _productoId, Cantidad = 4 }]);
            var (r, id) = await new FacturaService(db, _reloj).GenerarAsync(b, "cajero1", "Cajero", Rol.Cajero);
            Assert.True(r.Ok);
            facturaId = id!.Value;
            if (conSolicitud)
            {
                Assert.True((await new CancelacionService(db, _reloj).SolicitarAsync(facturaId, "cajero1", Rol.Cajero)).Ok);
                solicitudId = await db.SolicitudesCancelacion.Select(s => s.Id).SingleAsync();
            }
        }

        var arranque = new TaskCompletionSource();
        var resultados = Enumerable.Range(0, 2).Select(i => Task.Run(async () =>
        {
            await arranque.Task;
            await using var db = Contexto();
            var svc = new CancelacionService(db, _reloj);
            return conSolicitud
                ? await svc.ResolverAsync(solicitudId, aprobar: true, "Motivo", $"admin{i}", Rol.Administrador)
                : await svc.CancelarDirectamenteAsync(facturaId, "Motivo", $"admin{i}", Rol.Administrador);
        })).ToList();
        arranque.SetResult();
        var rs = await Task.WhenAll(resultados);

        Assert.Single(rs, r => r.Ok); // exactamente uno gana; el otro recibe un error claro
        Assert.All(rs.Where(r => !r.Ok), r => Assert.NotEmpty(r.Errores));

        await using var verif = Contexto();
        Assert.Equal(1, await verif.Cancelaciones.CountAsync());
        Assert.Equal(EstadoFactura.Cancelada, (await verif.Facturas.AsNoTracking().SingleAsync(f => f.Id == facturaId)).Estado);
        Assert.Equal(1, await verif.Movimientos.CountAsync(m => m.Origen == OrigenMovimiento.Cancelacion)); // una sola devolución
        Assert.Equal(ExistenciasIniciales, (await verif.Productos.AsNoTracking().SingleAsync()).Existencias); // 1000 - 4 + 4
    }

    /// <summary>El movimiento manual de un cajero a la vez que se factura tampoco pierde existencias.</summary>
    /// <summary>Deja la apertura con una factura de RD$100 en efectivo y su cierre enviado (fondo 0, conteo 100: sin diferencia).</summary>
    private async Task<(int AperturaId, int CierreId)> CierreEnviadoAsync()
    {
        await using var db = Contexto();
        var b = new BorradorFactura(null, false, MetodoPago.Efectivo, null, [], [new ProductoFila { ProductoId = _productoId, Cantidad = 1 }]);
        Assert.True((await new FacturaService(db, _reloj).GenerarAsync(b, "cajero1", "Cajero", Rol.Cajero)).Resultado.Ok);
        var aperturaId = await db.Aperturas.Select(a => a.Id).SingleAsync();
        Assert.True((await new CierreService(db, _reloj).EnviarAsync(aperturaId, "100", null, "cajero1", Rol.Cajero)).Ok);
        return (aperturaId, await db.Cierres.Select(c => c.Id).SingleAsync());
    }

    /// <summary>Dos administradores aprueban el mismo cierre a la vez: solo uno gana y la bitácora registra una sola aprobación.</summary>
    protected async Task DosAdministradoresApruebanElMismoCierreAsync()
    {
        var (aperturaId, cierreId) = await CierreEnviadoAsync();
        var arranque = new TaskCompletionSource();
        var tareas = Enumerable.Range(0, 2).Select(i => Task.Run(async () =>
        {
            await arranque.Task;
            await using var db = Contexto();
            return await new CierreService(db, _reloj).AprobarAsync(cierreId, $"admin{i}", Rol.Administrador);
        })).ToList();
        arranque.SetResult();
        var rs = await Task.WhenAll(tareas);

        Assert.Single(rs, r => r.Ok);
        Assert.All(rs.Where(r => !r.Ok), r => Assert.NotEmpty(r.Errores));
        await using var verif = Contexto();
        Assert.Equal(EstadoCierre.Aprobado, (await verif.Cierres.AsNoTracking().SingleAsync()).Estado);
        Assert.Equal(EstadoApertura.Cerrada, (await verif.Aperturas.AsNoTracking().SingleAsync(a => a.Id == aperturaId)).Estado);
        Assert.Equal(1, await verif.AuditLogs.CountAsync(a => a.Accion == "Cierre.Aprobar"));
    }

    /// <summary>
    /// El cajero corrige el cierre mientras el administrador lo aprueba. Pase lo que pase, el cierre no queda a medias:
    /// o se corrigió antes de aprobarse, o la corrección se rechaza; y la diferencia siempre cuadra con sus datos.
    /// </summary>
    protected async Task CorreccionMientrasSeApruebaAsync()
    {
        var (aperturaId, cierreId) = await CierreEnviadoAsync();
        var arranque = new TaskCompletionSource();
        var aprobar = Task.Run(async () =>
        {
            await arranque.Task;
            await using var db = Contexto();
            return await new CierreService(db, _reloj).AprobarAsync(cierreId, "admin1", Rol.Administrador);
        });
        var corregir = Task.Run(async () =>
        {
            await arranque.Task;
            await using var db = Contexto();
            return await new CierreService(db, _reloj).CorregirAsync(cierreId, "0", "90", "Faltan 10", "cajero1", Rol.Cajero);
        });
        arranque.SetResult();
        var (ra, rc) = (await aprobar, await corregir);
        Assert.True(ra.Ok || rc.Ok); // al menos una de las dos operaciones se aplicó

        await using var verif = Contexto();
        var c = await verif.Cierres.AsNoTracking().SingleAsync();
        Assert.Equal(c.ConteoFisico - c.EfectivoEsperado, c.Diferencia);                  // la diferencia siempre cuadra
        Assert.Equal(c.ConteoFisico == 90m, rc.Ok);                                        // la corrección figura si y solo si se aplicó
        if (ra.Ok) Assert.Equal(EstadoCierre.Aprobado, c.Estado);
        var apertura = await verif.Aperturas.AsNoTracking().SingleAsync(a => a.Id == aperturaId);
        Assert.Equal(c.Estado == EstadoCierre.Aprobado ? EstadoApertura.Cerrada : EstadoApertura.CierreEnviado, apertura.Estado);
    }

    /// <summary>
    /// Varios usuarios facturan mientras el cajero envía el cierre del turno (HU-90). Toda factura que quedó en la apertura está
    /// sumada en su cierre, y las que llegan después se rechazan porque no hay caja abierta.
    /// </summary>
    protected async Task FacturarMientrasSeCierraAsync()
    {
        const int usuarios = 6;
        for (var turno = 1; turno <= 8; turno++)
        {
            int aperturaId;
            await using (var db = Contexto()) aperturaId = (await new CajaService(db, _reloj).VigenteAsync())!.Id;
            var arranque = new TaskCompletionSource();
            var enviado = false;
            var facturan = Enumerable.Range(0, usuarios).Select(u => Task.Run(async () =>
            {
                await arranque.Task;
                for (var i = 0; i < 40; i++)
                {
                    await using var db = Contexto();
                    var b = new BorradorFactura(null, false, MetodoPago.Efectivo, null, [], [new ProductoFila { ProductoId = _productoId, Cantidad = 1 }]);
                    var (r, _) = await new FacturaService(db, _reloj).GenerarAsync(b, $"usuario{u}", $"Usuario {u}", Rol.Cajero);
                    if (r.Ok) continue;
                    if (r.Errores.Values.Contains(CajaService.CajaCerrada)) { Assert.True(Volatile.Read(ref enviado)); return; }
                }
            })).ToList();
            var cierra = Task.Run(async () =>
            {
                await arranque.Task;
                await Task.Delay(30 + turno * 7);
                Volatile.Write(ref enviado, true);
                await using var db = Contexto();
                return await new CierreService(db, _reloj).EnviarAsync(aperturaId, "0", "Prueba", "cajero1", Rol.Cajero);
            });
            arranque.SetResult();
            await Task.WhenAll(facturan);
            var r = await cierra;
            Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));

            await using var verif = Contexto();
            var cierre = await verif.Cierres.AsNoTracking().SingleAsync(c => c.AperturaId == aperturaId);
            var facturado = (await verif.Facturas.AsNoTracking().Where(f => f.AperturaId == aperturaId).Select(f => f.Total).ToListAsync()).Sum();
            Assert.Equal(facturado, cierre.TotalEfectivo);
            Assert.True((await new CajaService(verif, _reloj).AbrirAsync("0", "cajero1", Rol.Cajero)).Ok);
        }
    }

    /// <summary>
    /// El cajero agrega productos mientras el administrador cancela la factura junto con sus unidas (HU-106). O los productos llegan
    /// antes y se cancelan con ella, o llegan después y se rechazan: nunca quedan cobrados aparte ni se pierden existencias.
    /// </summary>
    protected async Task AgregarMientrasSeCancelanJuntasAsync()
    {
        for (var vuelta = 0; vuelta < 12; vuelta++)
        {
            var primera = await FacturaConLavadaAsync(_reloj.Ahora);
            var arranque = new TaskCompletionSource();
            var agregan = Enumerable.Range(0, 3).Select(u => Task.Run(async () =>
            {
                await arranque.Task;
                await using var db = Contexto();
                var b = new BorradorFactura(null, false, MetodoPago.Efectivo, null, [], [new ProductoFila { ProductoId = _productoId, Cantidad = 1 }], FacturaOrigenId: primera);
                var (r, _) = await new FacturaService(db, _reloj).GenerarAsync(b, $"usuario{u}", $"Usuario {u}", Rol.Cajero);
                if (!r.Ok) Assert.Equal(FacturaService.CanceladaAlAgregar, Assert.Single(r.Errores.Values));
            })).ToList();
            var cancela = Task.Run(async () =>
            {
                await arranque.Task;
                await Task.Delay(vuelta * 2);
                await using var db = Contexto();
                return await new CancelacionService(db, _reloj).CancelarDirectamenteAsync(primera, "Prueba", "admin1", Rol.Administrador, incluirUnidas: true);
            });
            arranque.SetResult();
            await Task.WhenAll(agregan);
            var r = await cancela;
            Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));

            await using var verif = Contexto();
            Assert.False(await verif.Facturas.AnyAsync(f => (f.Id == primera || f.FacturaOrigenId == primera) && f.Estado != EstadoFactura.Cancelada));
            Assert.Equal(ExistenciasIniciales, (await verif.Productos.AsNoTracking().SingleAsync()).Existencias);
        }
    }

    // ---------- EP-09 Pago a lavadores ----------
    private async Task<int> FacturaConLavadaAsync(DateTimeOffset cuando)
    {
        _reloj.Ahora = cuando;
        await using var db = Contexto();
        var b = new BorradorFactura(null, false, MetodoPago.Efectivo, null, [new LavadaFila { LavadoId = 1, VehiculoId = 2, LavadorId = _lavadorId }], []);
        var (r, id) = await new FacturaService(db, _reloj).GenerarAsync(b, "cajero1", "Cajero", Rol.Cajero);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return id!.Value;
    }

    private async Task<CalculoPago> CalcularAsync(Periodo periodo)
    {
        await using var db = Contexto();
        var (r, c) = await new PagoService(db, _reloj).CalcularAsync(_lavadorId, periodo, Rol.Administrador);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return c!;
    }

    private static Periodo Dia(DateTimeOffset cuando) { var d = DateOnly.FromDateTime(cuando.UtcDateTime.ToLocalTime()); return new Periodo(d, d); }

    /// <summary>Dos administradores confirman a la vez el mismo pago: se registra una sola vez y ninguna lavada queda pagada dos veces (HU-57 criterio 3).</summary>
    protected async Task DosAdministradoresPaganLoMismoAsync()
    {
        var cuando = _reloj.Ahora;
        await FacturaConLavadaAsync(cuando);
        await FacturaConLavadaAsync(cuando);
        var c = await CalcularAsync(Dia(cuando));
        var arranque = new TaskCompletionSource();
        var tareas = Enumerable.Range(0, 2).Select(i => Task.Run(async () =>
        {
            await arranque.Task;
            await using var db = Contexto();
            return (await new PagoService(db, _reloj).RegistrarAsync(_lavadorId, c.Periodo, c.Firma, $"admin{i}", Rol.Administrador, OrigenPago.Fuera)).Resultado;
        })).ToList();
        arranque.SetResult();
        var rs = await Task.WhenAll(tareas);

        Assert.Single(rs, r => r.Ok);
        Assert.All(rs.Where(r => !r.Ok), r => Assert.NotEmpty(r.Errores));
        await using var verif = Contexto();
        Assert.Equal(1, await verif.PagosLavador.CountAsync());
        Assert.Equal(2, await verif.PagoLavadorLavadas.CountAsync());
        Assert.Equal(1, await verif.AuditLogs.CountAsync(a => a.Accion == "Pago.Registrar"));
    }

    /// <summary>Dos pagos de periodos distintos se registran a la vez y los dos quieren restar el mismo descuento: solo uno lo resta.</summary>
    protected async Task DosPagosRestanElMismoDescuentoAsync()
    {
        var hoy = _reloj.Ahora;
        var ayer = hoy.AddDays(-1);
        await FacturaConLavadaAsync(ayer);
        await FacturaConLavadaAsync(hoy);
        await using (var db = Contexto())
        {
            db.DescuentosPendientes.Add(new DescuentoPendiente { LavadorId = _lavadorId, Monto = 30m, FechaUtc = hoy.UtcDateTime });
            await db.SaveChangesAsync();
        }
        var calculos = new[] { await CalcularAsync(Dia(ayer)), await CalcularAsync(Dia(hoy)) };
        Assert.All(calculos, c => Assert.Single(c.Descuentos));

        var arranque = new TaskCompletionSource();
        var tareas = calculos.Select((c, i) => Task.Run(async () =>
        {
            await arranque.Task;
            await using var db = Contexto();
            return (await new PagoService(db, _reloj).RegistrarAsync(_lavadorId, c.Periodo, c.Firma, $"admin{i}", Rol.Administrador, OrigenPago.Fuera)).Resultado;
        })).ToList();
        arranque.SetResult();
        var rs = await Task.WhenAll(tareas);

        Assert.Single(rs, r => r.Ok); // el otro ve que el cálculo cambió y no registra nada
        await using var verif = Contexto();
        var pago = await verif.PagosLavador.AsNoTracking().SingleAsync();
        Assert.Equal((30m, 70m), (pago.DescuentosAplicados, pago.MontoNeto));
        var d = await verif.DescuentosPendientes.AsNoTracking().SingleAsync();
        Assert.Equal((EstadoAjuste.Aplicado, (int?)pago.Id), (d.Estado, d.PagoAplicadoId));
    }

    /// <summary>Dos administradores revierten el mismo pago a la vez: se revierte una sola vez.</summary>
    protected async Task DosAdministradoresRevierteElMismoPagoAsync()
    {
        var cuando = _reloj.Ahora;
        await FacturaConLavadaAsync(cuando);
        var c = await CalcularAsync(Dia(cuando));
        int pagoId;
        await using (var db = Contexto())
        {
            var (r, id) = await new PagoService(db, _reloj).RegistrarAsync(_lavadorId, c.Periodo, c.Firma, "admin1", Rol.Administrador, OrigenPago.Fuera);
            Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
            pagoId = id!.Value;
        }
        var arranque = new TaskCompletionSource();
        var tareas = Enumerable.Range(0, 2).Select(i => Task.Run(async () =>
        {
            await arranque.Task;
            await using var db = Contexto();
            return await new PagoService(db, _reloj).RevertirAsync(pagoId, $"admin{i}", Rol.Administrador);
        })).ToList();
        arranque.SetResult();
        var rs = await Task.WhenAll(tareas);

        Assert.Single(rs, r => r.Ok);
        await using var verif = Contexto();
        Assert.Equal(1, await verif.PagosRevertidos.CountAsync());
        Assert.Equal(1, await verif.AuditLogs.CountAsync(a => a.Accion == "Pago.Revertir"));
        Assert.Equal(EstadoPago.Revertido, (await verif.PagosLavador.AsNoTracking().SingleAsync()).Estado);
    }

    private async Task<(int Cliente, int Factura)> FacturaACreditoAsync(decimal precio = 100m)
    {
        await using var db = Contexto();
        var cliente = Prueba.Cliente(db, "Juan Pérez");
        var b = new BorradorFactura(cliente, false, MetodoPago.Efectivo, null, [], [new ProductoFila { ProductoId = _productoId, Cantidad = (int)(precio / 100m) }], Credito: new CreditoPedido());
        var (r, id) = await new FacturaService(db, _reloj).GenerarAsync(b, "cajero1", "Cajero", Rol.Cajero);
        Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
        return (cliente, id!.Value);
    }

    /// <summary>Seis personas cobran a la vez RD$40 de una deuda de RD$100 (HU-108): entran dos cobros y nunca se cobra de más.</summary>
    protected async Task DosCobrosDeLaMismaDeudaAsync()
    {
        var (cliente, factura) = await FacturaACreditoAsync();
        var arranque = new TaskCompletionSource();
        var tareas = Enumerable.Range(0, 6).Select(i => Task.Run(async () =>
        {
            await arranque.Task;
            await using var db = Contexto();
            return (await new CobroService(db, _reloj).RegistrarAsync(cliente, "40", MetodoPago.Efectivo, null, [], $"cajero{i}", "Cajero", Rol.Cajero)).Resultado;
        })).ToList();
        arranque.SetResult();
        var rs = await Task.WhenAll(tareas);

        Assert.Equal(2, rs.Count(r => r.Ok));
        Assert.All(rs.Where(r => !r.Ok), r => Assert.Contains("RD$20.00", r.Errores["Monto"]));
        await using var verif = Contexto();
        Assert.Equal(20m, (await new CobroService(verif, _reloj).DeFacturaAsync(factura))!.Saldo);
        Assert.Equal(2, await verif.MovimientosCaja.CountAsync(m => m.Concepto == ConceptoMovimientoCaja.Cobro));
    }

    /// <summary>Se cobra una factura mientras el administrador la da por incobrable (CL-87): gana una de las dos cosas, nunca las dos.</summary>
    protected async Task CobrarMientrasSeDaPorIncobrableAsync()
    {
        for (var vez = 0; vez < 8; vez++)
        {
            var (cliente, factura) = await FacturaACreditoAsync();
            var arranque = new TaskCompletionSource();
            var cobra = Task.Run(async () =>
            {
                await arranque.Task;
                await using var db = Contexto();
                return (await new CobroService(db, _reloj).RegistrarAsync(cliente, "40", MetodoPago.Efectivo, null, [factura], "cajero1", "Cajero", Rol.Cajero)).Resultado;
            });
            var pierden = Enumerable.Range(0, 2).Select(i => Task.Run(async () =>
            {
                await arranque.Task;
                await using var db = Contexto();
                return await new CobroService(db, _reloj).MarcarIncobrableAsync(factura, "Prueba", $"admin{i}", "Admin", Rol.Administrador, 100m);
            })).ToList();
            arranque.SetResult();
            await Task.WhenAll([cobra, .. pierden]);
            var perdidas = pierden.Count(x => x.Result.Ok);
            Assert.Equal(cobra.Result.Ok ? 0 : 1, perdidas);
            await using var verif = Contexto();
            var deuda = (await new CobroService(verif, _reloj).DeFacturaAsync(factura))!;
            Assert.Equal(cobra.Result.Ok ? (40m, 0m, 60m) : (0m, 100m, 0m), (deuda.Cobrado, deuda.Incobrable, deuda.Saldo));
        }
    }

    /// <summary>Se cobra una factura mientras el administrador la cancela (RN-71): gana una de las dos cosas, nunca las dos.</summary>
    protected async Task CobrarMientrasSeCancelaAsync()
    {
        for (var vez = 0; vez < 8; vez++)
        {
            var (cliente, factura) = await FacturaACreditoAsync();
            var arranque = new TaskCompletionSource();
            var cobra = Task.Run(async () =>
            {
                await arranque.Task;
                await using var db = Contexto();
                return (await new CobroService(db, _reloj).RegistrarAsync(cliente, "100", MetodoPago.Efectivo, null, [], "cajero1", "Cajero", Rol.Cajero)).Resultado;
            });
            var cancela = Task.Run(async () =>
            {
                await arranque.Task;
                await using var db = Contexto();
                return await new CancelacionService(db, _reloj).CancelarDirectamenteAsync(factura, "Prueba", "admin1", Rol.Administrador);
            });
            arranque.SetResult();
            await Task.WhenAll(cobra, cancela);
            Assert.NotEqual(cobra.Result.Ok, cancela.Result.Ok);
            await using var verif = Contexto();
            var deuda = (await new CobroService(verif, _reloj).DeFacturaAsync(factura))!;
            Assert.Equal(cancela.Result.Ok, deuda.Estado == EstadoFactura.Cancelada);
            Assert.Equal(cobra.Result.Ok ? 100m : 0m, deuda.Cobrado);
        }
    }

    /// <summary>Se cobra mientras el cajero envía el cierre: o el cobro está en ese cierre o se rechaza porque ya no hay caja.</summary>
    protected async Task CobrarMientrasSeCierraAsync()
    {
        for (var turno = 0; turno < 8; turno++)
        {
            _reloj.Avanzar(TimeSpan.FromMinutes(1));
            var (cliente, _) = await FacturaACreditoAsync();
            int aperturaId;
            await using (var db = Contexto()) aperturaId = (await new CajaService(db, _reloj).VigenteAsync())!.Id;
            var arranque = new TaskCompletionSource();
            var cobra = Task.Run(async () =>
            {
                await arranque.Task;
                await using var db = Contexto();
                return (await new CobroService(db, _reloj).RegistrarAsync(cliente, "100", MetodoPago.Efectivo, null, [], "cajero1", "Cajero", Rol.Cajero)).Resultado;
            });
            var cierra = Task.Run(async () =>
            {
                await arranque.Task;
                await using var db = Contexto();
                return await new CierreService(db, _reloj).EnviarAsync(aperturaId, "0", "Prueba", "cajero1", Rol.Cajero);
            });
            arranque.SetResult();
            await Task.WhenAll(cobra, cierra);
            Assert.True(cierra.Result.Ok, string.Join(" | ", cierra.Result.Errores.Values));
            if (!cobra.Result.Ok) Assert.Equal(CobroService.SinCaja, cobra.Result.Errores["General"]);

            await using var verif = Contexto();
            var cierre = await verif.Cierres.AsNoTracking().SingleAsync(c => c.AperturaId == aperturaId);
            Assert.Equal(cobra.Result.Ok ? 100m : 0m, cierre.CobrosEfectivo);
            Assert.Equal(cierre.FondoInicial + cierre.TotalEfectivo + cierre.CobrosEfectivo, cierre.EfectivoEsperado);
            Assert.True((await new CajaService(verif, _reloj).AbrirAsync("0", "cajero1", Rol.Cajero)).Ok);
        }
    }

    /// <summary>Dos pagos a la vez con dinero de la caja y efectivo para uno solo: la caja paga uno y nunca queda en negativo (HU-102).</summary>
    protected async Task DosPagosConEfectivoParaUnoAsync()
    {
        var hoy = _reloj.Ahora;
        await FacturaConLavadaAsync(hoy.AddDays(-1));
        await FacturaConLavadaAsync(hoy);
        await using (var db = Contexto())
        {
            // 500 vendidos − 350 que ya salieron = 150 en la caja; cada pago es de 100.
            var aperturaId = (await new CajaService(db, _reloj).VigenteAsync())!.Id;
            db.MovimientosCaja.Add(new MovimientoCaja { AperturaId = aperturaId, Tipo = TipoMovimientoCaja.Salida, Monto = 350m, Detalle = "Otro", Usuario = "admin1", FechaUtc = hoy.UtcDateTime });
            await db.SaveChangesAsync();
        }
        var calculos = new[] { await CalcularAsync(Dia(hoy.AddDays(-1))), await CalcularAsync(Dia(hoy)) };
        var arranque = new TaskCompletionSource();
        var tareas = calculos.Select((c, i) => Task.Run(async () =>
        {
            await arranque.Task;
            await using var db = Contexto();
            return (await new PagoService(db, _reloj).RegistrarAsync(_lavadorId, c.Periodo, c.Firma, $"admin{i}", Rol.Administrador, OrigenPago.Caja)).Resultado;
        })).ToList();
        arranque.SetResult();
        var rs = await Task.WhenAll(tareas);

        Assert.Single(rs, r => r.Ok);
        Assert.Equal(PagoService.CajaInsuficiente(50m, 100m), Assert.Single(rs, r => !r.Ok).Errores["Origen"]);
        await using var verif = Contexto();
        Assert.Equal(1, await verif.PagosLavador.CountAsync());
        Assert.Equal(50m, (await new PagoService(verif, _reloj).CajaAsync())!.Efectivo);
    }

    /// <summary>
    /// El administrador paga con dinero de la caja mientras el cajero envía el cierre (HU-102): o la salida está sumada en el cierre,
    /// o el pago se rechaza porque ya no hay caja abierta. Nunca queda una salida en un turno cerrado sin contarse.
    /// </summary>
    protected async Task PagarConLaCajaMientrasSeCierraAsync()
    {
        const decimal fondo = 5000m; // de sobra: si un pago se rechaza, sus lavadas se suman al del turno siguiente
        for (var turno = 0; turno < 8; turno++)
        {
            var cuando = _reloj.Ahora.AddMinutes(1);
            await FacturaConLavadaAsync(cuando);
            int aperturaId;
            await using (var db = Contexto()) aperturaId = (await new CajaService(db, _reloj).VigenteAsync())!.Id;
            var c = await CalcularAsync(Dia(cuando));
            var arranque = new TaskCompletionSource();
            var paga = Task.Run(async () =>
            {
                await arranque.Task;
                await using var db = Contexto();
                return (await new PagoService(db, _reloj).RegistrarAsync(_lavadorId, c.Periodo, c.Firma, "admin1", Rol.Administrador, OrigenPago.Caja)).Resultado;
            });
            var cierra = Task.Run(async () =>
            {
                await arranque.Task;
                await using var db = Contexto();
                return await new CierreService(db, _reloj).EnviarAsync(aperturaId, "0", "Prueba", "cajero1", Rol.Cajero);
            });
            arranque.SetResult();
            var (rp, rc) = (await paga, await cierra);
            Assert.True(rc.Ok, string.Join(" | ", rc.Errores.Values));
            if (!rp.Ok) Assert.Equal(PagoService.SinCajaParaPagar, rp.Errores["Origen"]);

            await using var verif = Contexto();
            var cierre = await verif.Cierres.AsNoTracking().SingleAsync(x => x.AperturaId == aperturaId);
            var salidas = (await verif.MovimientosCaja.AsNoTracking().Where(m => m.AperturaId == aperturaId).Select(m => m.Monto).ToListAsync()).Sum();
            Assert.Equal(rp.Ok, salidas > 0);
            Assert.Equal((salidas, (turno == 0 ? 0m : fondo) + 250m - salidas), (cierre.PagadoLavadores, cierre.EfectivoEsperado));
            Assert.True((await new CajaService(verif, _reloj).AbrirAsync("5000", "cajero1", Rol.Cajero)).Ok);
        }
    }

    protected async Task MovimientoManualMientrasSeFacturaAsync()
    {
        var arranque = new TaskCompletionSource();
        var facturas = Task.Run(async () =>
        {
            await arranque.Task;
            for (var i = 0; i < 10; i++)
            {
                await using var db = Contexto();
                var b = new BorradorFactura(null, false, MetodoPago.Efectivo, null, [], [new ProductoFila { ProductoId = _productoId, Cantidad = 2 }]);
                var (r, _) = await new FacturaService(db, _reloj).GenerarAsync(b, "cajero1", "Cajero", Rol.Cajero);
                Assert.True(r.Ok, string.Join(" | ", r.Errores.Values));
            }
        });
        var entradas = Task.Run(async () =>
        {
            await arranque.Task;
            var aplicadas = 0;
            for (var i = 0; i < 10; i++)
            {
                await using var db = Contexto();
                var r = await new InventarioService(db, _reloj).RegistrarMovimientoAsync(_productoId, TipoMovimiento.Entrada, "5", "Compra", "cajero2", Rol.Cajero);
                if (r.Ok) aplicadas++; // si coincidió con una venta, el servicio avisa y no pisa las existencias
            }
            return aplicadas;
        });

        arranque.SetResult();
        await facturas;
        var entradasAplicadas = await entradas;

        await using var verif = Contexto();
        var existencias = (await verif.Productos.AsNoTracking().SingleAsync()).Existencias;
        var movimientos = await verif.Movimientos.AsNoTracking().ToListAsync();
        var neto = movimientos.Sum(m => m.Tipo == TipoMovimiento.Entrada ? m.Cantidad : -m.Cantidad);
        Assert.Equal(ExistenciasIniciales + neto, existencias); // las existencias siempre son la suma de sus movimientos
        Assert.Equal(10, movimientos.Count(m => m.Origen == OrigenMovimiento.Venta));
        Assert.Equal(entradasAplicadas, movimientos.Count(m => m.Origen == OrigenMovimiento.Manual));
    }
}

/// <summary>Escenarios de concurrencia sobre SQLite en archivo (en memoria todos compartirían una sola conexión).</summary>
public sealed class FacturacionConcurrenciaTests : EscenariosConcurrencia
{
    private readonly string _ruta;

    public FacturacionConcurrenciaTests() : this(Path.Combine(Path.GetTempPath(), $"cg-concurrencia-{Guid.NewGuid():N}.db")) { }

    private FacturacionConcurrenciaTests(string ruta)
        : base(() => new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={ruta}").Options),
               db => db.Database.EnsureCreated()) => _ruta = ruta;

    public override void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var archivo in new[] { _ruta, _ruta + "-wal", _ruta + "-shm", _ruta + "-journal" })
            if (File.Exists(archivo)) File.Delete(archivo);
    }

    [Theory]
    [InlineData(2, 10)] // dos usuarios, como pide HU-32
    [InlineData(8, 5)]  // y una carga mayor
    public Task Facturas_simultaneas_del_mismo_producto_no_duplican_numeros_ni_pierden_movimientos(int usuarios, int facturasPorUsuario) =>
        FacturasSimultaneasAsync(usuarios, facturasPorUsuario);

    [Theory]
    [InlineData(false)] // los dos cancelan directamente
    [InlineData(true)]  // los dos aprueban la misma solicitud
    public Task Dos_administradores_cancelando_la_misma_factura_a_la_vez_solo_la_cancelan_una_vez(bool conSolicitud) =>
        DosAdministradoresCancelanAsync(conSolicitud);

    [Fact]
    public Task Un_movimiento_manual_a_la_vez_que_se_factura_no_pierde_existencias() => MovimientoManualMientrasSeFacturaAsync();

    [Fact]
    public Task Dos_administradores_aprobando_el_mismo_cierre_a_la_vez_solo_lo_aprueba_uno() => DosAdministradoresApruebanElMismoCierreAsync();

    [Fact]
    public Task Una_correccion_a_la_vez_que_se_aprueba_el_cierre_no_lo_deja_a_medias() => CorreccionMientrasSeApruebaAsync();

    [Fact]
    public Task Facturar_mientras_se_envia_el_cierre_no_deja_facturas_fuera_del_total() => FacturarMientrasSeCierraAsync();

    [Fact]
    public Task Agregar_productos_mientras_se_cancela_junto_no_los_deja_cobrados_aparte() => AgregarMientrasSeCancelanJuntasAsync();

    [Fact]
    public Task Dos_cobros_a_la_vez_de_la_misma_deuda_no_cobran_de_mas() => DosCobrosDeLaMismaDeudaAsync();

    [Fact]
    public Task Cobrar_mientras_se_cancela_la_factura_no_deja_dinero_sin_factura() => CobrarMientrasSeCancelaAsync();

    [Fact]
    public Task Cobrar_mientras_se_da_por_incobrable_no_pierde_lo_cobrado() => CobrarMientrasSeDaPorIncobrableAsync();

    [Fact]
    public Task Cobrar_mientras_se_cierra_no_deja_cobros_sin_contar() => CobrarMientrasSeCierraAsync();

    [Fact]
    public Task Dos_pagos_con_efectivo_para_uno_solo_sacan_dinero_de_la_caja_una_vez() => DosPagosConEfectivoParaUnoAsync();

    [Fact]
    public Task Pagar_con_la_caja_mientras_se_cierra_no_deja_salidas_sin_contar() => PagarConLaCajaMientrasSeCierraAsync();

    [Fact]
    public Task Dos_administradores_pagando_lo_mismo_a_la_vez_lo_pagan_una_sola_vez() => DosAdministradoresPaganLoMismoAsync();

    [Fact]
    public Task Dos_pagos_a_la_vez_no_restan_dos_veces_el_mismo_descuento() => DosPagosRestanElMismoDescuentoAsync();

    [Fact]
    public Task Dos_administradores_revirtiendo_el_mismo_pago_a_la_vez_lo_revierten_una_sola_vez() => DosAdministradoresRevierteElMismoPagoAsync();
}

/// <summary>
/// Los mismos escenarios sobre SQL Server, con las migraciones reales de SqlServerAppDbContext y la estrategia de reintentos
/// de producción. Cada instancia crea una base propia y la borra al terminar. Se omiten si no hay un SQL Server de pruebas.
/// </summary>
public sealed class FacturacionConcurrenciaSqlServerTests : EscenariosConcurrencia
{
    private readonly DbContextOptions<SqlServerAppDbContext> _opciones;

    public FacturacionConcurrenciaSqlServerTests() : this(SqlServerPrueba.OpcionesBaseNueva()) { }

    private FacturacionConcurrenciaSqlServerTests(DbContextOptions<SqlServerAppDbContext> opciones)
        : base(() => new SqlServerAppDbContext(opciones), db => db.Database.Migrate()) => _opciones = opciones;

    public override void Dispose()
    {
        using var db = new SqlServerAppDbContext(_opciones);
        db.Database.EnsureDeleted();
    }

    [SqlServerTheory]
    [InlineData(2, 10)]
    [InlineData(8, 5)]
    public Task Facturas_simultaneas_del_mismo_producto_no_duplican_numeros_ni_pierden_movimientos(int usuarios, int facturasPorUsuario) =>
        FacturasSimultaneasAsync(usuarios, facturasPorUsuario);

    [SqlServerTheory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Dos_administradores_cancelando_la_misma_factura_a_la_vez_solo_la_cancelan_una_vez(bool conSolicitud) =>
        DosAdministradoresCancelanAsync(conSolicitud);

    [SqlServerFact]
    public Task Un_movimiento_manual_a_la_vez_que_se_factura_no_pierde_existencias() => MovimientoManualMientrasSeFacturaAsync();

    [SqlServerFact]
    public Task Dos_administradores_aprobando_el_mismo_cierre_a_la_vez_solo_lo_aprueba_uno() => DosAdministradoresApruebanElMismoCierreAsync();

    [SqlServerFact]
    public Task Una_correccion_a_la_vez_que_se_aprueba_el_cierre_no_lo_deja_a_medias() => CorreccionMientrasSeApruebaAsync();

    [SqlServerFact]
    public Task Facturar_mientras_se_envia_el_cierre_no_deja_facturas_fuera_del_total() => FacturarMientrasSeCierraAsync();

    [SqlServerFact]
    public Task Agregar_productos_mientras_se_cancela_junto_no_los_deja_cobrados_aparte() => AgregarMientrasSeCancelanJuntasAsync();

    [SqlServerFact]
    public Task Dos_cobros_a_la_vez_de_la_misma_deuda_no_cobran_de_mas() => DosCobrosDeLaMismaDeudaAsync();

    [SqlServerFact]
    public Task Cobrar_mientras_se_cancela_la_factura_no_deja_dinero_sin_factura() => CobrarMientrasSeCancelaAsync();

    [SqlServerFact]
    public Task Cobrar_mientras_se_da_por_incobrable_no_pierde_lo_cobrado() => CobrarMientrasSeDaPorIncobrableAsync();

    [SqlServerFact]
    public Task Cobrar_mientras_se_cierra_no_deja_cobros_sin_contar() => CobrarMientrasSeCierraAsync();

    [SqlServerFact]
    public Task Dos_pagos_con_efectivo_para_uno_solo_sacan_dinero_de_la_caja_una_vez() => DosPagosConEfectivoParaUnoAsync();

    [SqlServerFact]
    public Task Pagar_con_la_caja_mientras_se_cierra_no_deja_salidas_sin_contar() => PagarConLaCajaMientrasSeCierraAsync();

    [SqlServerFact]
    public Task Dos_administradores_pagando_lo_mismo_a_la_vez_lo_pagan_una_sola_vez() => DosAdministradoresPaganLoMismoAsync();

    [SqlServerFact]
    public Task Dos_pagos_a_la_vez_no_restan_dos_veces_el_mismo_descuento() => DosPagosRestanElMismoDescuentoAsync();

    [SqlServerFact]
    public Task Dos_administradores_revirtiendo_el_mismo_pago_a_la_vez_lo_revierten_una_sola_vez() => DosAdministradoresRevierteElMismoPagoAsync();
}
