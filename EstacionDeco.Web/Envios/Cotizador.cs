using EstacionDeco.Web.Carrito;
using EstacionDeco.Web.Models;

namespace EstacionDeco.Web.Envios;

// Lo que responde el correo por cada servicio. Economico = es el clásico, el que puede ser gratis.
public record Cotizacion(
    string Codigo, TipoEntrega Tipo, string Servicio, decimal Precio, int DiasMinimo, int DiasMaximo, bool Economico);

public record Sucursal(string Codigo, string Nombre, string Direccion, string Horario);

public class CotizadorException(string mensaje, Exception? causa = null) : Exception(mensaje, causa);

// Lo que la tienda necesita de un correo, sin importar cuál sea.
// Cuando estén las claves de MiCorreo, se agrega otra clase que cumpla esto y la pantalla no cambia.
public interface ICotizador
{
    bool Disponible { get; }
    bool EsDePrueba { get; }
    Task<List<Cotizacion>> CotizarAsync(string codigoPostal, Paquete paquete);
    Task<List<Sucursal>> SucursalesAsync(string codigoPostal);
}

// Inventa precios parecidos a los reales, para probar la pantalla. Program.cs solo lo usa en desarrollo.
public class CotizadorDePrueba : ICotizador
{
    public bool Disponible => true;
    public bool EsDePrueba => true;

    public Task<List<Cotizacion>> CotizarAsync(string codigoPostal, Paquete paquete)
    {
        // Los códigos que empiezan con 1 son de Buenos Aires y alrededores: más cerca, más barato.
        var cerca = codigoPostal[0] == '1';
        var kilosExtra = (paquete.PesoGramos - 1) / 1000;   // el primer kilo ya está incluido
        var recargo = (cerca ? 0m : 2500m) + kilosExtra * 900m;
        var demora = cerca ? 0 : 2;

        return Task.FromResult<List<Cotizacion>>(
        [
            new("domicilio-clasico", TipoEntrega.Domicilio, "Correo Argentino Clásico", 9300m + recargo, 3 + demora, 6 + demora, true),
            new("domicilio-expreso", TipoEntrega.Domicilio, "Correo Argentino Expreso", 10600m + recargo, 2 + demora, 4 + demora, false),
            new("sucursal-clasico", TipoEntrega.Sucursal, "Sucursal de Correo Argentino", 6600m + recargo, 3 + demora, 6 + demora, true)
        ]);
    }

    public Task<List<Sucursal>> SucursalesAsync(string codigoPostal) => Task.FromResult<List<Sucursal>>(
    [
        new("PRUEBA1", "Sucursal de prueba Centro", $"Calle Inventada 123 (CP {codigoPostal})", "Lunes a viernes de 10 a 18"),
        new("PRUEBA2", "Sucursal de prueba Norte", $"Avenida Inventada 456 (CP {codigoPostal})", "Lunes a viernes de 9 a 16")
    ]);
}

// Con la tienda publicada y sin claves del correo, solo se ofrece el retiro en persona.
public class SinCotizador : ICotizador
{
    public bool Disponible => false;
    public bool EsDePrueba => false;
    public Task<List<Cotizacion>> CotizarAsync(string codigoPostal, Paquete paquete) => Task.FromResult<List<Cotizacion>>([]);
    public Task<List<Sucursal>> SucursalesAsync(string codigoPostal) => Task.FromResult<List<Sucursal>>([]);
}

public record Paquete(int PesoGramos, int LargoCm, int AnchoCm, int AltoCm)
{
    // Límites del manual de MiCorreo.
    public bool EntraEnElCorreo => PesoGramos <= 25_000 && LargoCm <= 150 && AnchoCm <= 150 && AltoCm <= 150;

    // Calcula la caja como si los productos se apilaran, apoyados sobre su cara más grande.
    // Devuelve null si a algún producto le faltan las medidas.
    public static Paquete? Armar(IEnumerable<LineaCarrito> lineas)
    {
        int peso = 0, largo = 0, ancho = 0, alto = 0;
        foreach (var (producto, cantidad) in lineas)
        {
            if (producto.Medidas is not { } medidas) return null;

            int[] lados = [medidas.LargoCm, medidas.AnchoCm, medidas.AltoCm];
            Array.Sort(lados);
            peso += medidas.PesoGramos * cantidad;
            largo = Math.Max(largo, lados[2]);
            ancho = Math.Max(ancho, lados[1]);
            alto += lados[0] * cantidad;
        }
        return new Paquete(peso, largo, ancho, alto);
    }
}
