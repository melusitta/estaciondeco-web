using EstacionDeco.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Data;

// Representa la conexión con la base. Cada DbSet es una tabla.
public class TiendaContext(DbContextOptions<TiendaContext> options) : DbContext(options)
{
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Producto> Productos => Set<Producto>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Índices únicos: la base rechaza dos registros con la misma URL.
        modelBuilder.Entity<Categoria>().HasIndex(c => c.Slug).IsUnique();
        modelBuilder.Entity<Producto>().HasIndex(p => p.Slug).IsUnique();

        // SQLite no tiene un tipo decimal propio: $ 12.500,50 se guarda como 1250050.
        modelBuilder.Entity<Producto>()
            .Property(p => p.Precio)
            .HasConversion(
                pesos => (long)Math.Round(pesos * 100m),
                centavos => centavos / 100m);

        // No permite borrar una categoría que todavía tiene productos.
        modelBuilder.Entity<Producto>()
            .HasOne(p => p.Categoria)
            .WithMany(c => c.Productos)
            .HasForeignKey(p => p.CategoriaId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
