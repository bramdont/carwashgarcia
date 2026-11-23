using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    /// <summary>Para los contextos por proveedor (ver <see cref="SqlServerAppDbContext"/>), que comparten este modelo.</summary>
    protected AppDbContext(DbContextOptions options) : base(options) { }

    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Configuracion> Configuraciones => Set<Configuracion>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<TipoLavado> TiposLavado => Set<TipoLavado>();
    public DbSet<TipoVehiculo> TiposVehiculo => Set<TipoVehiculo>();
    public DbSet<Combinacion> Combinaciones => Set<Combinacion>();
    public DbSet<DatosNegocio> DatosNegocio => Set<DatosNegocio>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<MovimientoInventario> Movimientos => Set<MovimientoInventario>();
    public DbSet<AperturaCaja> Aperturas => Set<AperturaCaja>();
    public DbSet<Factura> Facturas => Set<Factura>();
    public DbSet<FacturaLavada> FacturaLavadas => Set<FacturaLavada>();
    public DbSet<FacturaProducto> FacturaProductos => Set<FacturaProducto>();
    public DbSet<Secuencia> Secuencias => Set<Secuencia>();
    public DbSet<SolicitudCancelacion> SolicitudesCancelacion => Set<SolicitudCancelacion>();
    public DbSet<Cancelacion> Cancelaciones => Set<Cancelacion>();
    public DbSet<CierreCaja> Cierres => Set<CierreCaja>();

    // Las facturas generadas no se pueden modificar (RNF-05, HU-36, CL-08): ni sus líneas ni sus importes.
    // Solo puede cambiar el estado, y solo hacia la cancelación.
    private static readonly (EstadoFactura De, EstadoFactura A)[] TransicionesPermitidas =
    [
        (EstadoFactura.Generada, EstadoFactura.CancelacionSolicitada),
        (EstadoFactura.Generada, EstadoFactura.Cancelada),
        (EstadoFactura.CancelacionSolicitada, EstadoFactura.Cancelada),
        (EstadoFactura.CancelacionSolicitada, EstadoFactura.Generada), // el administrador rechaza la solicitud
    ];

    private void VerificarInmutabilidad()
    {
        foreach (var e in ChangeTracker.Entries())
        {
            if (e.State is not (EntityState.Modified or EntityState.Deleted)) continue;
            switch (e.Entity)
            {
                case FacturaLavada or FacturaProducto:
                    throw new InvalidOperationException("Las facturas generadas no se pueden modificar.");
                case Cancelacion:
                    throw new InvalidOperationException("Las cancelaciones son un registro histórico: no se modifican ni se borran.");
                case Factura when e.State == EntityState.Deleted:
                    throw new InvalidOperationException("Las facturas generadas no se pueden eliminar.");
                case Factura f:
                    foreach (var p in e.Properties.Where(p => p.IsModified && p.Metadata.Name != nameof(Factura.Estado)))
                        throw new InvalidOperationException($"Las facturas generadas no se pueden modificar ({p.Metadata.Name}).");
                    var de = (EstadoFactura)e.Property(nameof(Factura.Estado)).OriginalValue!;
                    if (de != f.Estado && !TransicionesPermitidas.Contains((de, f.Estado)))
                        throw new InvalidOperationException($"Una factura {de} no puede pasar a {f.Estado}.");
                    break;
            }
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        VerificarInmutabilidad();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        VerificarInmutabilidad();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Usuario>(e =>
        {
            e.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            e.Property(x => x.NombreUsuario).HasMaxLength(50).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(500).IsRequired();
            e.Property(x => x.Rol).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => x.NombreUsuario).IsUnique();
        });

        b.Entity<Configuracion>(e =>
        {
            e.HasKey(x => x.Clave);
            e.Property(x => x.Clave).HasMaxLength(100);
            e.Property(x => x.Valor).HasMaxLength(200).IsRequired();
            e.ToTable("Configuracion");
        });

        b.Entity<TipoLavado>(e =>
        {
            e.Property(x => x.Nombre).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.Nombre).IsUnique();
        });

        b.Entity<TipoVehiculo>(e =>
        {
            e.Property(x => x.Nombre).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.Nombre).IsUnique();
        });

        b.Entity<Combinacion>(e =>
        {
            e.Property(x => x.Tarifa).HasPrecision(18, 2);
            e.Property(x => x.ValorPago).HasPrecision(18, 2);
            e.HasIndex(x => new { x.TipoLavadoId, x.TipoVehiculoId }).IsUnique();
            e.HasOne<TipoLavado>().WithMany().HasForeignKey(x => x.TipoLavadoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<TipoVehiculo>().WithMany().HasForeignKey(x => x.TipoVehiculoId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<DatosNegocio>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Direccion).HasMaxLength(300);
            e.Property(x => x.Rnc).HasMaxLength(20);
            e.Property(x => x.LogoContentType).HasMaxLength(50);
            e.ToTable("DatosNegocio");
        });

        b.Entity<Producto>(e =>
        {
            e.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            e.Property(x => x.Precio).HasPrecision(18, 2);
            // Si dos usuarios mueven el mismo producto a la vez, el segundo guardado falla en vez de pisar las existencias.
            e.Property(x => x.Existencias).IsConcurrencyToken();
            e.HasIndex(x => x.Nombre).IsUnique();
        });

        b.Entity<MovimientoInventario>(e =>
        {
            e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Origen).HasConversion<string>().HasMaxLength(15);
            e.Property(x => x.Motivo).HasMaxLength(200);
            e.Property(x => x.Usuario).HasMaxLength(50).IsRequired();
            e.HasIndex(x => new { x.ProductoId, x.FechaUtc });
            e.HasOne<Producto>().WithMany().HasForeignKey(x => x.ProductoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Factura>().WithMany().HasForeignKey(x => x.FacturaId).OnDelete(DeleteBehavior.Restrict); // ventas y cancelaciones
        });

        b.Entity<CierreCaja>(e =>
        {
            e.ToTable("Cierres");
            e.Property(x => x.Cajero).HasMaxLength(50).IsRequired();
            e.Property(x => x.Comentario).HasMaxLength(300);
            e.Property(x => x.MotivoRechazo).HasMaxLength(300);
            e.Property(x => x.ResueltoPor).HasMaxLength(50);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(15);
            foreach (var p in new[] { nameof(CierreCaja.FondoInicial), nameof(CierreCaja.ConteoFisico), nameof(CierreCaja.TotalGeneral),
                         nameof(CierreCaja.TotalEfectivo), nameof(CierreCaja.TotalTarjeta), nameof(CierreCaja.TotalTransferencia),
                         nameof(CierreCaja.EfectivoEsperado), nameof(CierreCaja.Diferencia) })
                e.Property(p).HasPrecision(18, 2);
            // Si el cajero corrige a la vez que el administrador resuelve, uno solo gana.
            e.Property(x => x.Estado).IsConcurrencyToken();
            // Una apertura tiene como máximo un cierre pendiente y como máximo uno aprobado; los rechazados se conservan todos.
            // Dos índices con igualdad simple (en vez de IN) para que valgan igual en SQLite y en SQL Server.
            e.HasIndex(x => x.AperturaId, "IX_Cierres_AperturaId_Pendiente").IsUnique().HasFilter("\"Estado\" = 'Pendiente'");
            e.HasIndex(x => x.AperturaId, "IX_Cierres_AperturaId_Aprobado").IsUnique().HasFilter("\"Estado\" = 'Aprobado'");
            e.HasIndex(x => x.FechaEnvioUtc);
            e.HasOne<AperturaCaja>().WithMany().HasForeignKey(x => x.AperturaId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<AperturaCaja>(e =>
        {
            e.Property(x => x.FondoInicial).HasPrecision(18, 2);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(15);
            e.Property(x => x.Usuario).HasMaxLength(50).IsRequired();
            // Garantiza en la base que nunca haya dos aperturas abiertas (CL-35), aunque dos cajeros abran a la vez.
            // Comillas dobles: valen igual en SQLite y en SQL Server.
            e.HasIndex(x => x.Estado).IsUnique().HasFilter("\"Estado\" = 'Abierta'");
        });

        b.Entity<Factura>(e =>
        {
            e.Property(x => x.Cliente).HasMaxLength(100).IsRequired();
            e.Property(x => x.CajeroUsuario).HasMaxLength(50).IsRequired();
            e.Property(x => x.CajeroNombre).HasMaxLength(100).IsRequired();
            e.Property(x => x.MetodoPago).HasConversion<string>().HasMaxLength(15);
            e.Property(x => x.ReferenciaPago).HasMaxLength(50);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(25);
            e.Property(x => x.Subtotal).HasPrecision(18, 2);
            e.Property(x => x.Itbis).HasPrecision(18, 2);
            e.Property(x => x.Total).HasPrecision(18, 2);
            e.HasIndex(x => x.Numero).IsUnique(); // red de seguridad: nunca dos facturas con el mismo número
            e.HasIndex(x => x.FechaUtc);
            e.HasOne<AperturaCaja>().WithMany().HasForeignKey(x => x.AperturaId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lavadas).WithOne().HasForeignKey(x => x.FacturaId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Productos).WithOne().HasForeignKey(x => x.FacturaId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<FacturaLavada>(e =>
        {
            e.Property(x => x.Lavado).HasMaxLength(50).IsRequired();
            e.Property(x => x.Vehiculo).HasMaxLength(50).IsRequired();
            e.Property(x => x.Placa).HasMaxLength(15);
            e.Property(x => x.LavadorNombre).HasMaxLength(100).IsRequired();
            e.Property(x => x.PrecioBase).HasPrecision(18, 2);
            e.Property(x => x.Itbis).HasPrecision(18, 2);
            e.Property(x => x.ValorPago).HasPrecision(18, 2);
            e.HasIndex(x => x.LavadorId); // para las lavadas pendientes de pago de cada lavador (EP-09)
            e.HasOne<TipoLavado>().WithMany().HasForeignKey(x => x.TipoLavadoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<TipoVehiculo>().WithMany().HasForeignKey(x => x.TipoVehiculoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.LavadorId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<FacturaProducto>(e =>
        {
            e.Property(x => x.Producto).HasMaxLength(100).IsRequired();
            e.Property(x => x.PrecioBase).HasPrecision(18, 2);
            e.Property(x => x.Itbis).HasPrecision(18, 2);
            e.HasOne<Producto>().WithMany().HasForeignKey(x => x.ProductoId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<SolicitudCancelacion>(e =>
        {
            e.Property(x => x.Solicitante).HasMaxLength(50).IsRequired();
            e.Property(x => x.ResueltaPor).HasMaxLength(50);
            e.Property(x => x.Motivo).HasMaxLength(300);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(15);
            // Si dos administradores resuelven la misma solicitud a la vez, solo uno gana.
            e.Property(x => x.Estado).IsConcurrencyToken();
            // Una factura no puede tener dos solicitudes pendientes (comillas dobles: valen en SQLite y SQL Server).
            e.HasIndex(x => x.FacturaId).IsUnique().HasFilter("\"Estado\" = 'Pendiente'");
            e.HasIndex(x => x.FechaUtc);
            e.HasOne<Factura>().WithMany().HasForeignKey(x => x.FacturaId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Cancelacion>(e =>
        {
            e.Property(x => x.Motivo).HasMaxLength(300).IsRequired();
            e.Property(x => x.SolicitadaPor).HasMaxLength(50);
            e.Property(x => x.AutorizadaPor).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.FacturaId).IsUnique(); // una factura se cancela una sola vez
            e.HasOne<Factura>().WithMany().HasForeignKey(x => x.FacturaId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Secuencia>(e =>
        {
            e.HasKey(x => x.Nombre);
            e.Property(x => x.Nombre).HasMaxLength(30);
            e.HasData(new Secuencia { Nombre = Secuencia.NombreFactura, Ultimo = 0 });
        });

        b.Entity<AuditLog>(e =>
        {
            e.Property(x => x.Usuario).HasMaxLength(50).IsRequired();
            e.Property(x => x.Accion).HasMaxLength(60).IsRequired();
            e.Property(x => x.Entidad).HasMaxLength(60).IsRequired();
            e.Property(x => x.EntidadId).HasMaxLength(60).IsRequired();
            e.HasIndex(x => x.FechaUtc);
        });
    }
}
