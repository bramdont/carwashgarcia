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
    public DbSet<AvisoCosto> AvisosCosto => Set<AvisoCosto>();
    public DbSet<AperturaCaja> Aperturas => Set<AperturaCaja>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Factura> Facturas => Set<Factura>();
    public DbSet<FacturaLavada> FacturaLavadas => Set<FacturaLavada>();
    public DbSet<FacturaProducto> FacturaProductos => Set<FacturaProducto>();
    public DbSet<Secuencia> Secuencias => Set<Secuencia>();
    public DbSet<SolicitudCancelacion> SolicitudesCancelacion => Set<SolicitudCancelacion>();
    public DbSet<Cancelacion> Cancelaciones => Set<Cancelacion>();
    public DbSet<MovimientoCaja> MovimientosCaja => Set<MovimientoCaja>();
    public DbSet<CierreCaja> Cierres => Set<CierreCaja>();
    public DbSet<CuentaPorCobrar> CuentasPorCobrar => Set<CuentaPorCobrar>();
    public DbSet<DeudaIncobrable> DeudasIncobrables => Set<DeudaIncobrable>();
    public DbSet<Cobro> Cobros => Set<Cobro>();
    public DbSet<CobroDetalle> CobroDetalles => Set<CobroDetalle>();
    public DbSet<AvisoCredito> AvisosCredito => Set<AvisoCredito>();
    public DbSet<PagoLavador> PagosLavador => Set<PagoLavador>();
    public DbSet<PagoLavadorLavada> PagoLavadorLavadas => Set<PagoLavadorLavada>();
    public DbSet<PagoRevertido> PagosRevertidos => Set<PagoRevertido>();
    public DbSet<DescuentoPendiente> DescuentosPendientes => Set<DescuentoPendiente>();
    public DbSet<ReintegroPendiente> ReintegrosPendientes => Set<ReintegroPendiente>();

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
                case AuditLog:
                    throw new InvalidOperationException("La bitácora es de solo inserción: sus registros no se modifican ni se borran (RNF-16).");
                case MovimientoCaja:
                    throw new InvalidOperationException("Los movimientos de caja son de solo inserción: no se modifican ni se borran.");
                case AvisoCosto when e.State == EntityState.Deleted:
                    throw new InvalidOperationException("Los avisos de cambio de costo no se borran: se marcan como vistos.");
                case AvisoCosto:
                    SoloCambian(e, nameof(AvisoCosto.VistoPor), nameof(AvisoCosto.VistoUtc));
                    break;
                case CuentaPorCobrar or CobroDetalle:
                    throw new InvalidOperationException("Las deudas y el detalle de sus cobros no se modifican ni se borran.");
                case DeudaIncobrable when e.State == EntityState.Deleted:
                    throw new InvalidOperationException("Las deudas incobrables no se borran: se vuelven a poner por cobrar.");
                case DeudaIncobrable:
                    SoloCambian(e, nameof(DeudaIncobrable.Vigente), nameof(DeudaIncobrable.ReactivadaPor), nameof(DeudaIncobrable.FechaReactivacionUtc));
                    if (!(bool)e.Property(nameof(DeudaIncobrable.Vigente)).OriginalValue!)
                        throw new InvalidOperationException("Esa deuda ya se volvió a poner por cobrar.");
                    break;
                case Cobro or AvisoCredito when e.State == EntityState.Deleted:
                    throw new InvalidOperationException("Los cobros y los avisos de crédito no se borran: un cobro se revierte y un aviso se marca como visto.");
                case AvisoCredito:
                    SoloCambian(e, nameof(AvisoCredito.VistoPor), nameof(AvisoCredito.VistoUtc));
                    break;
                case Cobro c:
                    // Un cobro registrado solo puede pasar de vigente a revertido (RN-71); su monto y su reparto no cambian.
                    SoloCambian(e, nameof(Cobro.Estado), nameof(Cobro.RevertidoPor), nameof(Cobro.FechaReversionUtc), nameof(Cobro.MotivoReversion));
                    if ((EstadoCobro)e.Property(nameof(Cobro.Estado)).OriginalValue! != EstadoCobro.Vigente || c.Estado != EstadoCobro.Revertido)
                        throw new InvalidOperationException("Un cobro solo puede pasar de vigente a revertido.");
                    break;
                case PagoRevertido:
                    throw new InvalidOperationException("Los pagos revertidos son un registro histórico: no se modifican ni se borran.");
                case PagoLavador when e.State == EntityState.Deleted:
                case PagoLavadorLavada when e.State == EntityState.Deleted:
                case DescuentoPendiente when e.State == EntityState.Deleted:
                case ReintegroPendiente when e.State == EntityState.Deleted:
                    throw new InvalidOperationException("Los pagos a lavadores, sus descuentos y sus reintegros no se borran: se revierten o se anulan.");
                case PagoLavador p:
                    // Un pago registrado solo puede pasar de vigente a revertido (RF-84); sus montos y lavadas no cambian.
                    SoloCambian(e, nameof(PagoLavador.Estado));
                    if ((EstadoPago)e.Property(nameof(PagoLavador.Estado)).OriginalValue! != EstadoPago.Vigente || p.Estado != EstadoPago.Revertido)
                        throw new InvalidOperationException("Un pago solo puede pasar de vigente a revertido.");
                    break;
                case PagoLavadorLavada l:
                    SoloCambian(e, nameof(PagoLavadorLavada.Vigente));
                    if (l.Vigente) throw new InvalidOperationException("Una lavada de un pago revertido no vuelve a ese pago.");
                    break;
                case DescuentoPendiente or ReintegroPendiente:
                    // El monto y el origen no cambian; un ajuste anulado es definitivo (RF-142).
                    SoloCambian(e, "Estado", "PagoAplicadoId", "PagoRevertidoAnuloId");
                    if ((EstadoAjuste)e.Property("Estado").OriginalValue! == EstadoAjuste.Anulado)
                        throw new InvalidOperationException("Un descuento o reintegro anulado no cambia de estado.");
                    break;
                case Cliente when e.State == EntityState.Deleted:
                    throw new InvalidOperationException("Los clientes no se borran: se dan de baja.");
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

    private static void SoloCambian(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry e, params string[] permitidas)
    {
        foreach (var p in e.Properties.Where(p => p.IsModified && !permitidas.Contains(p.Metadata.Name)))
            throw new InvalidOperationException($"{e.Metadata.ClrType.Name}: el dato {p.Metadata.Name} no se puede modificar.");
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
            e.Property(x => x.Telefono).HasMaxLength(20);
            e.Property(x => x.LogoContentType).HasMaxLength(50);
            e.ToTable("DatosNegocio");
        });

        b.Entity<Producto>(e =>
        {
            e.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            e.Property(x => x.Precio).HasPrecision(18, 2);
            e.Property(x => x.Costo).HasPrecision(18, 2);
            // Si dos usuarios mueven el mismo producto a la vez, el segundo guardado falla en vez de pisar las existencias.
            e.Property(x => x.Existencias).IsConcurrencyToken();
            e.HasIndex(x => x.Nombre).IsUnique();
        });

        b.Entity<AvisoCosto>(e =>
        {
            e.ToTable("AvisosCosto");
            e.Property(x => x.Producto).HasMaxLength(100).IsRequired();
            e.Property(x => x.CostoAnterior).HasPrecision(18, 2);
            e.Property(x => x.CostoNuevo).HasPrecision(18, 2);
            e.Property(x => x.Usuario).HasMaxLength(50).IsRequired();
            e.Property(x => x.UsuarioNombre).HasMaxLength(100).IsRequired();
            e.Property(x => x.VistoPor).HasMaxLength(50);
            e.HasIndex(x => x.VistoUtc); // el contador de avisos sin ver se consulta en cada pantalla del administrador
            e.HasOne<Producto>().WithMany().HasForeignKey(x => x.ProductoId).OnDelete(DeleteBehavior.Restrict);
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
                         nameof(CierreCaja.TotalCredito), nameof(CierreCaja.CobrosEfectivo), nameof(CierreCaja.CobrosTarjeta), nameof(CierreCaja.CobrosTransferencia),
                         nameof(CierreCaja.PagadoLavadores), nameof(CierreCaja.EfectivoEsperado), nameof(CierreCaja.Diferencia) })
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

        b.Entity<MovimientoCaja>(e =>
        {
            e.ToTable("MovimientosCaja");
            e.Ignore(x => x.Efecto);
            e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Concepto).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Monto).HasPrecision(18, 2);
            e.Property(x => x.Detalle).HasMaxLength(100).IsRequired();
            e.Property(x => x.Usuario).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.AperturaId);
            // Un pago sale de la caja una sola vez y vuelve como máximo una.
            e.HasIndex(x => new { x.PagoId, x.Concepto }).IsUnique();
            // Un cobro entra una sola vez y sale como máximo una.
            e.HasIndex(x => new { x.CobroId, x.Concepto }).IsUnique();
            e.HasOne<Cobro>().WithMany().HasForeignKey(x => x.CobroId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AperturaCaja>().WithMany().HasForeignKey(x => x.AperturaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PagoLavador>().WithMany().HasForeignKey(x => x.PagoId).OnDelete(DeleteBehavior.Restrict);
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

        b.Entity<Cliente>(e =>
        {
            e.ToTable("Clientes");
            e.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            e.Property(x => x.Telefono).HasMaxLength(20).IsRequired();
            e.Property(x => x.Documento).HasMaxLength(11);
            e.Property(x => x.RegistradoPor).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.Telefono); // no es único: dos personas pueden compartir teléfono (CL-75)
            e.HasIndex(x => x.Documento).IsUnique(); // SQL Server añade solo el filtro de los que no tienen
        });

        b.Entity<Factura>(e =>
        {
            e.HasOne<Cliente>().WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Factura>().WithMany().HasForeignKey(x => x.FacturaOrigenId).OnDelete(DeleteBehavior.Restrict); // HU-106
            e.Property(x => x.Cliente).HasMaxLength(100).IsRequired();
            e.Property(x => x.CajeroUsuario).HasMaxLength(50).IsRequired();
            e.Property(x => x.CajeroNombre).HasMaxLength(100).IsRequired();
            e.Property(x => x.MetodoPago).HasConversion<string>().HasMaxLength(15);
            e.Property(x => x.ReferenciaPago).HasMaxLength(50);
            e.Property(x => x.MontoRecibido).HasPrecision(18, 2);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(25);
            e.Property(x => x.Subtotal).HasPrecision(18, 2);
            e.Property(x => x.Itbis).HasPrecision(18, 2);
            e.Property(x => x.Total).HasPrecision(18, 2);
            e.HasIndex(x => x.Numero).IsUnique(); // red de seguridad: nunca dos facturas con el mismo número
            // Ventas por periodo del dashboard y del cierre (HU-87, RNF-27): rango de fechas y estado de la factura en el mismo índice,
            // así las facturas canceladas se descartan sin leer la tabla. En SQL Server incluye método y total, que es todo lo que
            // leen DSH-01 y DSH-08. Reemplaza al índice solo por fecha: la fecha sigue siendo la primera columna.
            e.HasIndex(x => new { x.FechaUtc, x.Estado }, "IX_Facturas_FechaUtc_Estado").IncludeProperties(x => new { x.MetodoPago, x.Total });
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
            e.Property(x => x.Costo).HasPrecision(18, 2);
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

        // ---------- EP-14 Crédito y cobros ----------
        b.Entity<CuentaPorCobrar>(e =>
        {
            e.ToTable("CuentasPorCobrar");
            e.Property(x => x.Monto).HasPrecision(18, 2);
            e.Property(x => x.Usuario).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.FacturaId).IsUnique(); // una factura tiene como máximo una deuda
            e.HasIndex(x => x.ClienteId);
            e.HasOne<Factura>().WithMany().HasForeignKey(x => x.FacturaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Cliente>().WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<DeudaIncobrable>(e =>
        {
            e.ToTable("DeudasIncobrables");
            e.Property(x => x.Monto).HasPrecision(18, 2);
            e.Property(x => x.Motivo).HasMaxLength(300).IsRequired();
            e.Property(x => x.Usuario).HasMaxLength(50).IsRequired();
            e.Property(x => x.UsuarioNombre).HasMaxLength(100).IsRequired();
            e.Property(x => x.ReactivadaPor).HasMaxLength(50);
            e.Property(x => x.Vigente).IsConcurrencyToken();
            // Una deuda está dada por incobrable una sola vez; las que se volvieron a poner por cobrar se conservan.
            e.HasIndex(x => x.CuentaId, "IX_DeudasIncobrables_CuentaId_Vigente").IsUnique().HasFilter("\"Vigente\" = 1");
            e.HasOne<CuentaPorCobrar>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Cobro>(e =>
        {
            e.ToTable("Cobros");
            e.Property(x => x.Cliente).HasMaxLength(100).IsRequired();
            e.Property(x => x.Monto).HasPrecision(18, 2);
            e.Property(x => x.Metodo).HasConversion<string>().HasMaxLength(15);
            e.Property(x => x.Referencia).HasMaxLength(50);
            e.Property(x => x.Usuario).HasMaxLength(50).IsRequired();
            e.Property(x => x.UsuarioNombre).HasMaxLength(100).IsRequired();
            e.Property(x => x.RevertidoPor).HasMaxLength(50);
            e.Property(x => x.MotivoReversion).HasMaxLength(300);
            // Si dos administradores revierten el mismo cobro a la vez, uno solo gana.
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(15).IsConcurrencyToken();
            e.HasIndex(x => x.ClienteId);
            e.HasIndex(x => x.AperturaId);
            e.HasIndex(x => x.FechaUtc);
            e.HasOne<Cliente>().WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AperturaCaja>().WithMany().HasForeignKey(x => x.AperturaId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Detalles).WithOne().HasForeignKey(x => x.CobroId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<CobroDetalle>(e =>
        {
            e.ToTable("CobroDetalles");
            e.Property(x => x.Monto).HasPrecision(18, 2);
            e.HasIndex(x => new { x.CobroId, x.CuentaId }).IsUnique();
            e.HasOne<CuentaPorCobrar>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<AvisoCredito>(e =>
        {
            e.ToTable("AvisosCredito");
            e.Property(x => x.Cliente).HasMaxLength(100).IsRequired();
            e.Property(x => x.Monto).HasPrecision(18, 2);
            e.Property(x => x.Usuario).HasMaxLength(50).IsRequired();
            e.Property(x => x.UsuarioNombre).HasMaxLength(100).IsRequired();
            e.Property(x => x.VistoPor).HasMaxLength(50);
            e.HasIndex(x => x.VistoUtc); // se cuenta en cada pantalla del administrador
            e.HasOne<Factura>().WithMany().HasForeignKey(x => x.FacturaId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- EP-09 Pago a lavadores ----------
        b.Entity<PagoLavador>(e =>
        {
            e.ToTable("PagosLavador");
            e.Property(x => x.LavadorNombre).HasMaxLength(100).IsRequired();
            e.Property(x => x.RegistradoPor).HasMaxLength(50).IsRequired();
            e.Property(x => x.Origen).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(15);
            // Si dos administradores revierten el mismo pago a la vez, uno solo gana.
            e.Property(x => x.Estado).IsConcurrencyToken();
            foreach (var p in new[] { nameof(PagoLavador.MontoBruto), nameof(PagoLavador.DescuentosAplicados), nameof(PagoLavador.ReintegrosAplicados), nameof(PagoLavador.MontoNeto) })
                e.Property(p).HasPrecision(18, 2);
            e.HasIndex(x => new { x.LavadorId, x.FechaUtc });
            e.HasIndex(x => x.FechaUtc);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.LavadorId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lavadas).WithOne().HasForeignKey(x => x.PagoId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<PagoLavadorLavada>(e =>
        {
            e.Property(x => x.ValorPago).HasPrecision(18, 2);
            // Una lavada está en a lo sumo un pago vigente: la base impide pagarla dos veces (RN-34), aunque dos administradores
            // paguen a la vez. Al revertir el pago la fila deja de ser vigente y la lavada se puede volver a pagar.
            e.HasIndex(x => x.FacturaLavadaId, "IX_PagoLavadorLavadas_FacturaLavadaId_Vigente").IsUnique().HasFilter("\"Vigente\" = 1");
            e.HasIndex(x => x.FacturaLavadaId);
            e.HasOne<FacturaLavada>().WithMany().HasForeignKey(x => x.FacturaLavadaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Factura>().WithMany().HasForeignKey(x => x.FacturaId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<PagoRevertido>(e =>
        {
            e.ToTable("PagosRevertidos");
            e.Property(x => x.LavadorNombre).HasMaxLength(100).IsRequired();
            e.Property(x => x.RegistradoPor).HasMaxLength(50).IsRequired();
            e.Property(x => x.RevertidoPor).HasMaxLength(50).IsRequired();
            foreach (var p in new[] { nameof(PagoRevertido.MontoBruto), nameof(PagoRevertido.DescuentosAplicados), nameof(PagoRevertido.ReintegrosAplicados), nameof(PagoRevertido.MontoNeto) })
                e.Property(p).HasPrecision(18, 2);
            e.HasIndex(x => x.PagoId).IsUnique(); // un pago se revierte una sola vez
            e.HasIndex(x => x.FechaReversionUtc);
            e.HasOne<PagoLavador>().WithMany().HasForeignKey(x => x.PagoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.LavadorId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<DescuentoPendiente>(e =>
        {
            e.ToTable("DescuentosPendientes");
            e.Property(x => x.Monto).HasPrecision(18, 2);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(15);
            // Si dos pagos intentan restar el mismo descuento a la vez, uno solo lo aplica.
            e.Property(x => x.Estado).IsConcurrencyToken();
            e.HasIndex(x => new { x.LavadorId, x.Estado });
            // Una lavada cancelada origina a lo sumo un descuento, y un reintegro a lo sumo un descuento contrario.
            e.HasIndex(x => x.OrigenFacturaLavadaId).IsUnique().HasFilter("\"OrigenFacturaLavadaId\" IS NOT NULL");
            e.HasIndex(x => x.OrigenReintegroId).IsUnique().HasFilter("\"OrigenReintegroId\" IS NOT NULL");
            e.HasIndex(x => x.PagoAplicadoId);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.LavadorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FacturaLavada>().WithMany().HasForeignKey(x => x.OrigenFacturaLavadaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ReintegroPendiente>().WithMany().HasForeignKey(x => x.OrigenReintegroId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PagoLavador>().WithMany().HasForeignKey(x => x.PagoRevertidoOrigenId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PagoLavador>().WithMany().HasForeignKey(x => x.PagoAplicadoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PagoLavador>().WithMany().HasForeignKey(x => x.PagoRevertidoAnuloId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ReintegroPendiente>(e =>
        {
            e.ToTable("ReintegrosPendientes");
            e.Property(x => x.Monto).HasPrecision(18, 2);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(15);
            e.Property(x => x.Estado).IsConcurrencyToken();
            e.HasIndex(x => new { x.LavadorId, x.Estado });
            e.HasIndex(x => x.OrigenDescuentoId).IsUnique(); // un descuento origina a lo sumo un reintegro
            e.HasIndex(x => x.PagoAplicadoId);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.LavadorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<DescuentoPendiente>().WithMany().HasForeignKey(x => x.OrigenDescuentoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PagoLavador>().WithMany().HasForeignKey(x => x.PagoRevertidoOrigenId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PagoLavador>().WithMany().HasForeignKey(x => x.PagoAplicadoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PagoLavador>().WithMany().HasForeignKey(x => x.PagoRevertidoAnuloId).OnDelete(DeleteBehavior.Restrict);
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
