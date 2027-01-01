using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Panel;

public record DatosProducto(
    string Nombre, string Descripcion, decimal Precio, int Stock, int CategoriaId, bool Activo, bool Destacado,
    Medidas? Medidas = null);

public enum ResultadoEdicion { Guardado, NoExiste, StockCambio }

public class ProductosAdminService(TiendaContext db)
{
    public async Task<Producto> CrearAsync(DatosProducto datos, string? imagenUrl)
    {
        var producto = new Producto
        {
            Nombre = datos.Nombre,
            Descripcion = datos.Descripcion,
            // Se arma una sola vez: si después cambia el nombre, los enlaces compartidos siguen funcionando.
            Slug = await Slug.UnicoAsync(Slug.Crear(datos.Nombre, "producto"),
                s => db.Productos.AnyAsync(p => p.Slug == s)),
            Precio = datos.Precio,
            Stock = datos.Stock,
            CategoriaId = datos.CategoriaId,
            Activo = datos.Activo,
            Destacado = datos.Destacado,
            ImagenUrl = imagenUrl,
            Medidas = datos.Medidas
        };
        db.Productos.Add(producto);
        await db.SaveChangesAsync();
        return producto;
    }

    // stockVisto es el que había al abrir el formulario. Devuelve también la foto anterior si se reemplazó.
    public async Task<(ResultadoEdicion Resultado, int StockActual, string? FotoAnterior)> EditarAsync(
        int id, DatosProducto datos, int stockVisto, string? imagenNueva)
    {
        // Mientras dura la transacción no puede entrar una venta que cambie el stock.
        await using var transaccion = await db.Database.BeginTransactionAsync();

        var producto = await db.Productos.FirstOrDefaultAsync(p => p.Id == id);
        if (producto is null) return (ResultadoEdicion.NoExiste, 0, null);

        // Si no tocó el stock, se conserva el de la base, aunque haya entrado una venta.
        if (datos.Stock != stockVisto)
        {
            if (producto.Stock != stockVisto) return (ResultadoEdicion.StockCambio, producto.Stock, null);
            producto.Stock = datos.Stock;
        }

        producto.Nombre = datos.Nombre;
        producto.Descripcion = datos.Descripcion;
        producto.Precio = datos.Precio;
        producto.CategoriaId = datos.CategoriaId;
        producto.Activo = datos.Activo;
        producto.Destacado = datos.Destacado;
        producto.Medidas = datos.Medidas;

        string? anterior = null;
        if (imagenNueva is not null)
        {
            anterior = producto.ImagenUrl;
            producto.ImagenUrl = imagenNueva;
        }

        await db.SaveChangesAsync();
        await transaccion.CommitAsync();
        return (ResultadoEdicion.Guardado, producto.Stock, anterior);
    }

    // Devuelve un mensaje de error, o null si salió bien.
    public async Task<string?> GuardarCategoriaAsync(int? id, string nombre)
    {
        // Se compara en C# porque SQLite no iguala mayúsculas con tilde ("Árbol" y "árbol").
        var categorias = await db.Categorias.ToListAsync();
        if (categorias.Any(c => c.Id != id && string.Equals(c.Nombre, nombre, StringComparison.CurrentCultureIgnoreCase)))
        {
            return "Ya hay una categoría con ese nombre.";
        }

        if (id is null)
        {
            db.Categorias.Add(new Categoria
            {
                Nombre = nombre,
                Slug = await Slug.UnicoAsync(Slug.Crear(nombre, "categoria"),
                    s => Task.FromResult(categorias.Any(c => c.Slug == s))),
                Orden = categorias.Select(c => c.Orden).DefaultIfEmpty().Max() + 1
            });
        }
        else
        {
            var categoria = categorias.FirstOrDefault(c => c.Id == id);
            if (categoria is null) return "Esa categoría ya no existe.";
            categoria.Nombre = nombre;
        }

        await db.SaveChangesAsync();
        return null;
    }

    public async Task MoverCategoriaAsync(int id, bool subir)
    {
        var categorias = await db.Categorias.OrderBy(c => c.Orden).ThenBy(c => c.Id).ToListAsync();
        var desde = categorias.FindIndex(c => c.Id == id);
        var hasta = subir ? desde - 1 : desde + 1;
        if (desde < 0 || hasta < 0 || hasta >= categorias.Count) return;

        (categorias[desde], categorias[hasta]) = (categorias[hasta], categorias[desde]);
        for (var i = 0; i < categorias.Count; i++) categorias[i].Orden = i + 1;
        await db.SaveChangesAsync();
    }
}
