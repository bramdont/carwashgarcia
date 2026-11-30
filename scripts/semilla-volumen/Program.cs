using System.Diagnostics;
using System.Globalization;
using CarwashGarcia.Web.Data;
using CarwashGarcia.Web.Domain;
using CarwashGarcia.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

// HU-87 (RNF-27, S-59): genera el volumen de referencia del dashboard y mide cuánto tarda en calcularse.
//
//   dotnet run -c Release -- --sqlite /tmp/volumen.db                 genera 2 años × 150 facturas/día y mide
//   dotnet run -c Release -- --sqlserver "<cadena>" --dias 730       lo mismo sobre SQL Server (base vacía o de prueba)
//   dotnet run -c Release -- --sqlite /tmp/volumen.db --solo-medir     vuelve a medir sin generar
//
// Nunca usar contra la base de producción: inserta datos ficticios. Con la misma --semilla genera siempre lo mismo.
var a = Argumentos.Leer(args);
if (a.Ayuda || (a.Sqlite is null && a.SqlServer is null))
{
    Console.WriteLine("Uso: --sqlite <archivo.db> | --sqlserver \"<cadena>\"  [--dias 730] [--por-dia 150] [--minimo 150] [--semilla 2026] [--repeticiones 5] [--solo-medir]");
    return a.Ayuda ? 0 : 1;
}

await using var db = a.Sqlite is not null
    ? new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={a.Sqlite}").Options)
    : new SqlServerAppDbContext(new DbContextOptionsBuilder<SqlServerAppDbContext>().UseSqlServer(a.SqlServer, o => o.CommandTimeout(600)).Options);
await db.Database.MigrateAsync();
await DbSeeder.SembrarCatalogosAsync(db);

if (!a.SoloMedir)
{
    if (await db.Facturas.AnyAsync())
    {
        Console.WriteLine("La base ya tiene facturas: no se genera nada (use una base nueva o --solo-medir).");
        return 1;
    }
    var reloj = Stopwatch.StartNew();
    await new Semilla(db, a).GenerarAsync();
    Console.WriteLine($"Semilla generada en {reloj.Elapsed.TotalSeconds:0.0} s.");
}

Console.WriteLine($"Facturas: {await db.Facturas.CountAsync():N0} · Lavadas: {await db.FacturaLavadas.CountAsync():N0} · Productos vendidos: {await db.FacturaProductos.CountAsync():N0}");
Console.WriteLine($"Medición de DashboardService.CalcularAsync ({a.Repeticiones} repeticiones por periodo, tras una de calentamiento):");
var dash = new DashboardService(db, TimeProvider.System);
foreach (var periodo in DashboardService.Periodos)
{
    db.ChangeTracker.Clear();
    var (r, _) = await dash.CalcularAsync(periodo.Clave, Rol.Administrador); // calentamiento
    if (!r.Ok) throw new InvalidOperationException("El dashboard no se pudo calcular.");
    var tiempos = new List<double>();
    for (var i = 0; i < a.Repeticiones; i++)
    {
        db.ChangeTracker.Clear();
        var sw = Stopwatch.StartNew();
        await dash.CalcularAsync(periodo.Clave, Rol.Administrador);
        tiempos.Add(sw.Elapsed.TotalMilliseconds);
    }
    tiempos.Sort();
    Console.WriteLine($"  {periodo.Texto,-16} mediana {tiempos[tiempos.Count / 2],7:0} ms · máximo {tiempos[^1],7:0} ms");
}
return 0;

sealed record Argumentos(string? Sqlite, string? SqlServer, int Dias, int PorDia, int Minimo, int Semilla, int Repeticiones, bool SoloMedir, bool Ayuda)
{
    public static Argumentos Leer(string[] args)
    {
        string? V(string n) { var i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        int N(string n, int d) => int.TryParse(V(n), out var x) ? x : d;
        var porDia = N("--por-dia", 150);
        return new(V("--sqlite"), V("--sqlserver"), N("--dias", 730), porDia, Math.Clamp(N("--minimo", porDia), 0, porDia), N("--semilla", 2026), N("--repeticiones", 5),
            args.Contains("--solo-medir"), args.Contains("--ayuda") || args.Contains("-h"));
    }
}

/// <summary>
/// Genera un día por apertura con su cierre aprobado (hoy queda abierta), 150 facturas por día (el tope; --minimo para variar hacia
/// abajo) con 1 o 2 lavadas y productos en
/// el 30 %, el 2 % canceladas y el 1 % con cancelación solicitada, y pagos semanales a los lavadores de todo menos la última semana,
/// como un negocio al día. Inserta por bloques sin seguimiento de cambios para que sea rápido.
/// </summary>
sealed class Semilla(AppDbContext db, Argumentos a)
{
    private readonly Random _r = new(a.Semilla);

    public async Task GenerarAsync()
    {
        db.ChangeTracker.AutoDetectChangesEnabled = false;
        var hasher = new PasswordHasher<Usuario>();
        var cajeros = new[] { ("vol.cajero1", "Cajera Volumen"), ("vol.cajero2", "Cajero Volumen") };
        foreach (var (u, n) in cajeros) db.Usuarios.Add(Usuario(hasher, u, n, Rol.Cajero, true));
        for (var i = 1; i <= 12; i++) db.Usuarios.Add(Usuario(hasher, $"vol.lavador{i}", $"Lavador Volumen {i:00}", Rol.Lavador, activo: i <= 10));
        for (var i = 1; i <= 20; i++) db.Productos.Add(new Producto { Nombre = $"Producto volumen {i:00}", Precio = 100m + 25m * i, Existencias = 1000, Activo = true });
        await db.SaveChangesAsync();

        var tiposL = await db.TiposLavado.OrderBy(t => t.Id).Select(t => new { t.Id, t.Nombre }).ToListAsync();
        var tiposV = await db.TiposVehiculo.OrderBy(t => t.Id).Select(t => new { t.Id, t.Nombre }).ToListAsync();
        var lavadores = await db.Usuarios.Where(u => u.NombreUsuario.StartsWith("vol.lavador")).Select(u => new { u.Id, u.Nombre }).ToListAsync();
        var productos = await db.Productos.Where(p => p.Nombre.StartsWith("Producto volumen")).Select(p => new { p.Id, p.Nombre, p.Precio }).ToListAsync();

        var hoy = DateOnly.FromDateTime(DateTime.Now);
        var numero = 0;
        for (var d = a.Dias - 1; d >= 0; d--)
        {
            var dia = hoy.AddDays(-d);
            var cajero = cajeros[d % 2];
            var apertura = new AperturaCaja { FechaUtc = Utc(dia, 7, 30), Usuario = cajero.Item1, FondoInicial = 3000m,
                Estado = d == 0 ? EstadoApertura.Abierta : EstadoApertura.Cerrada };
            db.Aperturas.Add(apertura);
            await db.SaveChangesAsync();

            // --por-dia es el tope (S-59: hasta 150 por día). Por omisión todos los días llevan el tope, el peor caso; con --minimo
            // cada día lleva entre el mínimo y el tope, nunca más (SCRUM-809).
            var cantidad = a.Minimo >= a.PorDia ? a.PorDia : _r.Next(a.Minimo, a.PorDia + 1);
            decimal ef = 0, ta = 0, tr = 0;
            for (var i = 0; i < cantidad; i++)
            {
                var metodo = (MetodoPago)(_r.Next(10) switch { < 6 => 0, < 9 => 1, _ => 2 });
                var itbis = _r.Next(10) < 4;
                var f = new Factura
                {
                    Numero = ++numero, AperturaId = apertura.Id, FechaUtc = Utc(dia, 8, 0).AddMinutes(_r.Next(11 * 60)),
                    Cliente = "Cliente general", CajeroUsuario = cajero.Item1, CajeroNombre = cajero.Item2, AplicaItbis = itbis,
                    MetodoPago = metodo, ReferenciaPago = metodo == MetodoPago.Efectivo ? null : "REF" + _r.Next(1000, 9999),
                    Estado = _r.Next(100) switch { < 2 => EstadoFactura.Cancelada, < 3 => EstadoFactura.CancelacionSolicitada, _ => EstadoFactura.Generada },
                };
                for (var k = 0; k < 1 + (_r.Next(10) < 3 ? 1 : 0); k++)
                {
                    var tl = tiposL[_r.Next(10) < 6 ? 0 : _r.Next(tiposL.Count)];
                    var tv = tiposV[_r.Next(tiposV.Count)];
                    var lav = lavadores[_r.Next(lavadores.Count)];
                    var precio = 250m + 150m * tiposL.IndexOf(tl) + 50m * tiposV.IndexOf(tv);
                    f.Lavadas.Add(new FacturaLavada
                    {
                        TipoLavadoId = tl.Id, TipoVehiculoId = tv.Id, Lavado = tl.Nombre, Vehiculo = tv.Nombre, LavadorId = lav.Id, LavadorNombre = lav.Nombre,
                        PrecioBase = precio, ExentoItbis = !itbis, Itbis = itbis ? Math.Round(precio * 0.18m, 2) : 0m, ValorPago = 80m + 40m * tiposL.IndexOf(tl),
                    });
                }
                if (_r.Next(10) < 3)
                {
                    var p = productos[_r.Next(productos.Count)];
                    var cant = 1 + _r.Next(2);
                    f.Productos.Add(new FacturaProducto { ProductoId = p.Id, Producto = p.Nombre, Cantidad = cant, PrecioBase = p.Precio,
                        ExentoItbis = !itbis, Itbis = itbis ? Math.Round(p.Precio * cant * 0.18m, 2) : 0m });
                }
                f.Subtotal = f.Lavadas.Sum(l => l.PrecioBase) + f.Productos.Sum(p => p.PrecioBase * p.Cantidad);
                f.Itbis = f.Lavadas.Sum(l => l.Itbis) + f.Productos.Sum(p => p.Itbis);
                f.Total = f.Subtotal + f.Itbis;
                db.Facturas.Add(f);
                if (f.Estado != EstadoFactura.Cancelada)
                {
                    if (metodo == MetodoPago.Efectivo) ef += f.Total; else if (metodo == MetodoPago.Tarjeta) ta += f.Total; else tr += f.Total;
                }
            }
            if (d > 0)
            {
                var envio = Utc(dia, 19, 30);
                db.Cierres.Add(new CierreCaja
                {
                    AperturaId = apertura.Id, Cajero = cajero.Item1, FechaEnvioUtc = envio, PrimerEnvioUtc = envio, FondoInicial = 3000m,
                    ConteoFisico = 3000m + ef, TotalGeneral = ef + ta + tr, TotalEfectivo = ef, TotalTarjeta = ta, TotalTransferencia = tr,
                    EfectivoEsperado = 3000m + ef, Diferencia = 0m, Estado = EstadoCierre.Aprobado, ResueltoPor = "admin", FechaResolucionUtc = envio.AddHours(1),
                });
            }
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            if (d % 60 == 0) Console.WriteLine($"  {dia:dd/MM/yyyy}: {numero:N0} facturas");
        }
        await PagosSemanalesAsync(hoy);
    }

    /// <summary>Un pago por lavador y semana con sus lavadas de facturas no canceladas, salvo los últimos 7 días (quedan pendientes).</summary>
    private async Task PagosSemanalesAsync(DateOnly hoy)
    {
        var desde = hoy.AddDays(-(a.Dias - 1));
        for (var inicio = desde; inicio <= hoy.AddDays(-7); inicio = inicio.AddDays(7))
        {
            var fin = inicio.AddDays(6) < hoy.AddDays(-7) ? inicio.AddDays(6) : hoy.AddDays(-7);
            var (d0, d1) = (Utc(inicio, 0, 0), Utc(fin.AddDays(1), 0, 0));
            var lavadas = await (from l in db.FacturaLavadas.AsNoTracking()
                                 join f in db.Facturas.AsNoTracking() on l.FacturaId equals f.Id
                                 where f.FechaUtc >= d0 && f.FechaUtc < d1 && f.Estado != EstadoFactura.Cancelada
                                 select new { l.Id, l.FacturaId, l.LavadorId, l.LavadorNombre, l.ValorPago }).ToListAsync();
            foreach (var g in lavadas.GroupBy(l => l.LavadorId))
            {
                var bruto = g.Sum(x => x.ValorPago);
                var pago = new PagoLavador
                {
                    LavadorId = g.Key, LavadorNombre = g.First().LavadorNombre, FechaUtc = d1.AddHours(10), Desde = inicio, Hasta = fin,
                    MontoBruto = bruto, MontoNeto = bruto, RegistradoPor = "admin", Estado = EstadoPago.Vigente,
                    Lavadas = g.Select(x => new PagoLavadorLavada { FacturaLavadaId = x.Id, FacturaId = x.FacturaId, ValorPago = x.ValorPago, Vigente = true }).ToList(),
                };
                db.PagosLavador.Add(pago);
            }
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
        }
    }

    private static Usuario Usuario(PasswordHasher<Usuario> h, string u, string n, Rol rol, bool activo)
    {
        var x = new Usuario { NombreUsuario = u, Nombre = n, Rol = rol, Activo = activo };
        x.PasswordHash = h.HashPassword(x, Guid.NewGuid().ToString("N")); // cuentas de relleno: nadie conoce la contraseña
        return x;
    }

    /// <summary>Una hora local de un día (hora del equipo; en el servidor, la de República Dominicana) en UTC.</summary>
    private static DateTime Utc(DateOnly dia, int h, int m) =>
        DateTime.SpecifyKind(dia.ToDateTime(new TimeOnly(h, m)), DateTimeKind.Local).ToUniversalTime();
}
