using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Carrito;

// Una fila del carrito. El precio sale del producto, o sea, de la base.
public record LineaCarrito(Producto Producto, int Cantidad)
{
    public decimal Subtotal => Producto.Precio * Cantidad;
}

public record DetalleCarrito(List<LineaCarrito> Lineas, List<string> Avisos)
{
    public decimal Total => Lineas.Sum(l => l.Subtotal);
}

// Ok indica si se pudo hacer; Mensaje es lo que ve el visitante.
public record ResultadoCarrito(bool Ok, string Mensaje);

// Todas las reglas del carrito están acá. Las páginas solo llaman a estos métodos.
public class CarritoService(TiendaContext db, IHttpContextAccessor accesor)
{
    private static readonly TimeSpan Duracion = TimeSpan.FromDays(14);

    // Se guarda en memoria durante el pedido: así, después de un cambio,
    // el contador del menú muestra el valor nuevo y no el de la cookie que llegó.
    private List<ItemCarrito>? _items;

    private HttpContext Http => accesor.HttpContext
        ?? throw new InvalidOperationException("El carrito solo funciona dentro de un pedido web.");

    private List<ItemCarrito> Items =>
        _items ??= CookieCarrito.Leer(Http.Request.Cookies[CookieCarrito.Nombre]);

    // Para el contador del menú.
    public int CantidadTotal => Items.Sum(i => i.Cantidad);

    // Arma el carrito con los precios y el stock actuales, y corrige lo que ya no sea válido.
    public async Task<DetalleCarrito> ObtenerAsync()
    {
        var ids = Items.Select(i => i.ProductoId).ToList();
        var productos = await db.Productos
            .AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);

        var lineas = new List<LineaCarrito>();
        var avisos = new List<string>();

        foreach (var item in Items)
        {
            if (!productos.TryGetValue(item.ProductoId, out var producto))
            {
                avisos.Add("Quitamos un producto que ya no está disponible.");
            }
            else if (!producto.Activo || !producto.HayStock)
            {
                avisos.Add($"Quitamos \"{producto.Nombre}\" porque ya no está disponible.");
            }
            else if (item.Cantidad > producto.Stock)
            {
                lineas.Add(new LineaCarrito(producto, producto.Stock));
                avisos.Add($"Ajustamos \"{producto.Nombre}\" a {producto.Stock}, que es lo que queda disponible.");
            }
            else
            {
                lineas.Add(new LineaCarrito(producto, item.Cantidad));
            }
        }

        if (avisos.Count > 0)
        {
            Guardar(lineas.Select(l => new ItemCarrito(l.Producto.Id, l.Cantidad)).ToList());
        }

        return new DetalleCarrito(lineas, avisos);
    }

    // Si el producto ya estaba, suma la cantidad en la misma fila.
    public async Task<ResultadoCarrito> AgregarAsync(int productoId, int cantidad)
    {
        if (cantidad < 1) return new(false, "La cantidad tiene que ser 1 o más.");

        var producto = await BuscarDisponibleAsync(productoId);
        if (producto is null) return new(false, "Este producto no está disponible.");

        var posicion = Items.FindIndex(i => i.ProductoId == productoId);
        if (posicion < 0 && Items.Count >= CookieCarrito.MaximoProductos)
        {
            return new(false, "El carrito está lleno. Quitá algún producto para agregar otro.");
        }

        var tenia = posicion < 0 ? 0 : Items[posicion].Cantidad;
        var maximo = Maximo(producto);

        // Se compara así, y no con "tenia + cantidad", para que un número enorme no desborde el int.
        var alcanza = cantidad <= maximo - tenia;
        var nueva = new ItemCarrito(productoId, alcanza ? tenia + cantidad : maximo);

        if (posicion < 0) Items.Add(nueva);
        else Items[posicion] = nueva;
        Guardar(Items);

        return alcanza
            ? new(true, "Agregado al carrito.")
            : new(false, $"Hay {maximo} disponibles. Tu carrito quedó con {maximo}.");
    }

    // Reemplaza la cantidad de una fila que ya está en el carrito.
    public async Task<ResultadoCarrito> CambiarCantidadAsync(int productoId, int cantidad)
    {
        if (cantidad < 1) return new(false, "La cantidad tiene que ser 1 o más.");

        var posicion = Items.FindIndex(i => i.ProductoId == productoId);
        if (posicion < 0) return new(false, "Ese producto ya no está en el carrito.");

        var producto = await BuscarDisponibleAsync(productoId);
        if (producto is null)
        {
            Quitar(productoId);
            return new(false, "Quitamos un producto que ya no está disponible.");
        }

        var maximo = Maximo(producto);
        Items[posicion] = new ItemCarrito(productoId, Math.Min(cantidad, maximo));
        Guardar(Items);

        return cantidad <= maximo
            ? new(true, "Cantidad actualizada.")
            : new(false, $"Hay {maximo} disponibles de \"{producto.Nombre}\". Tu carrito quedó con {maximo}.");
    }

    public void Quitar(int productoId)
    {
        Items.RemoveAll(i => i.ProductoId == productoId);
        Guardar(Items);
    }

    public void Vaciar() => Guardar([]);

    private static int Maximo(Producto producto) =>
        Math.Min(producto.Stock, CookieCarrito.MaximoCantidad);

    private Task<Producto?> BuscarDisponibleAsync(int id) =>
        db.Productos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id && p.Activo && p.Stock > 0);

    private void Guardar(List<ItemCarrito> items)
    {
        _items = items;

        if (items.Count == 0)
        {
            Http.Response.Cookies.Delete(CookieCarrito.Nombre);
            return;
        }

        Http.Response.Cookies.Append(CookieCarrito.Nombre, CookieCarrito.Escribir(items), new CookieOptions
        {
            MaxAge = Duracion,
            HttpOnly = true,                 // el JavaScript de la página no puede leerla
            Secure = Http.Request.IsHttps,   // con https, solo viaja cifrada
            SameSite = SameSiteMode.Lax,     // no viaja en formularios enviados desde otros sitios
            IsEssential = true               // sin ella el carrito no funciona
        });
    }
}
