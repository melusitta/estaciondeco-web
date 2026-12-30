using System.Globalization;

namespace EstacionDeco.Web.Carrito;

// Lo único que se guarda en el navegador: qué producto y cuántos.
public record ItemCarrito(int ProductoId, int Cantidad);

// Convierte el carrito en texto para la cookie, y al revés.
// Ejemplo: "3-2.7-1" = 2 unidades del producto 3 y 1 del producto 7.
public static class CookieCarrito
{
    public const string Nombre = "carrito";
    public const int MaximoProductos = 50;
    public const int MaximoCantidad = 999;

    public static string Escribir(IEnumerable<ItemCarrito> items) =>
        string.Join('.', items.Select(i => $"{i.ProductoId}-{i.Cantidad}"));

    // El visitante puede editar la cookie: todo lo que no tenga sentido se ignora.
    public static List<ItemCarrito> Leer(string? texto)
    {
        var items = new List<ItemCarrito>();
        if (string.IsNullOrEmpty(texto)) return items;

        foreach (var parte in texto.Split('.'))
        {
            if (items.Count == MaximoProductos) break;

            var datos = parte.Split('-');
            if (datos.Length != 2
                || !EsNumeroPositivo(datos[0], out var id)
                || !EsNumeroPositivo(datos[1], out var cantidad)
                || items.Any(i => i.ProductoId == id))
            {
                continue;
            }

            items.Add(new ItemCarrito(id, Math.Min(cantidad, MaximoCantidad)));
        }

        return items;
    }

    private static bool EsNumeroPositivo(string texto, out int numero) =>
        int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out numero) && numero > 0;
}
