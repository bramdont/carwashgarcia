using CarwashGarcia.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CarwashGarcia.Web.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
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
