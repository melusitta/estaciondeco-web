using EstacionDeco.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EstacionDeco.Web.Data;

// Representa la conexión con la base. Cada DbSet es una tabla.
// IdentityUserContext agrega las tablas de las cuentas que entran al panel.
public class TiendaContext(DbContextOptions<TiendaContext> options) : IdentityUserContext<IdentityUser>(options)
{
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<PuntoRetiro> PuntosRetiro => Set<PuntoRetiro>();
    public DbSet<PedidoEnvio> PedidosEnvio => Set<PedidoEnvio>();
    public DbSet<AjustesEnvio> AjustesEnvio => Set<AjustesEnvio>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuracion)
    {
        // Todos los decimal de la tienda son dinero y se guardan en centavos.
        configuracion.Properties<decimal>().HaveConversion<PesosACentavos>();

        // El estado se guarda como texto ("Pagado"), más fácil de leer que un número.
        configuracion.Properties<EstadoPedido>().HaveConversion<string>().HaveMaxLength(20);
        configuracion.Properties<TipoEntrega>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder); // tablas de Identity

        // Índices únicos: la base rechaza dos registros con la misma URL.
        modelBuilder.Entity<Categoria>().HasIndex(c => c.Slug).IsUnique();
        modelBuilder.Entity<Producto>().HasIndex(p => p.Slug).IsUnique();

        // Un código por pedido, y una orden de Mercado Pago no puede pagar dos pedidos.
        modelBuilder.Entity<Pedido>().HasIndex(p => p.Codigo).IsUnique();
        modelBuilder.Entity<Pedido>().HasIndex(p => p.OrdenMercadoPagoId).IsUnique();

        // Cada pedido tiene un envío como mucho.
        modelBuilder.Entity<Pedido>()
            .HasOne(p => p.Envio)
            .WithOne()
            .HasForeignKey<PedidoEnvio>(e => e.PedidoId);

        // No permite borrar una categoría que todavía tiene productos.
        modelBuilder.Entity<Producto>()
            .HasOne(p => p.Categoria)
            .WithMany(c => c.Productos)
            .HasForeignKey(p => p.CategoriaId)
            .OnDelete(DeleteBehavior.Restrict);

        // Ni borrar un producto que figura en un pedido.
        modelBuilder.Entity<PedidoItem>()
            .HasOne(i => i.Producto)
            .WithMany()
            .HasForeignKey(i => i.ProductoId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

// SQLite no tiene un tipo decimal propio: $ 12.500,50 se guarda como 1250050.
public class PesosACentavos() : ValueConverter<decimal, long>(
    pesos => (long)Math.Round(pesos * 100m),
    centavos => centavos / 100m);
