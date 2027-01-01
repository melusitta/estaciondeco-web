using EstacionDeco.Web.Carrito;
using EstacionDeco.Web.Models;

namespace EstacionDeco.Web.Envios;

// Lo que se ofrece por cada servicio de un correo. PuedeSerGratis = entra en la promoción de envío gratis.
public record Cotizacion(
    string Codigo, string Correo, TipoEntrega Tipo, string Servicio, decimal Precio, int DiasMinimo, int DiasMaximo,
    bool PuedeSerGratis = false);

public record Sucursal(string Codigo, string Correo, string Nombre, string Direccion, string Horario);

public class CotizadorException(string mensaje, Exception? causa = null) : Exception(mensaje, causa);

// Lo que la tienda necesita de los correos, sin importar cuáles sean.
// Para usar precios reales se agrega otra clase que cumpla esto, y la pantalla no cambia.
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
    private const string CorreoArgentino = "Correo Argentino", Andreani = "Andreani", Oca = "OCA";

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
            new("domicilio-clasico", CorreoArgentino, TipoEntrega.Domicilio, "Correo Argentino Clásico", 9300m + recargo, 3 + demora, 6 + demora, true),
            new("domicilio-expreso", CorreoArgentino, TipoEntrega.Domicilio, "Correo Argentino Expreso", 10600m + recargo, 2 + demora, 4 + demora),
            new("andreani-domicilio", Andreani, TipoEntrega.Domicilio, "Andreani", 10100m + recargo, 2 + demora, 5 + demora),
            new("oca-domicilio", Oca, TipoEntrega.Domicilio, "OCA", 9800m + recargo, 3 + demora, 5 + demora),
            new("sucursal-clasico", CorreoArgentino, TipoEntrega.Sucursal, "Sucursal de Correo Argentino", 6600m + recargo, 3 + demora, 6 + demora, true),
            new("andreani-sucursal", Andreani, TipoEntrega.Sucursal, "Sucursal de Andreani", 7400m + recargo, 2 + demora, 5 + demora),
            new("oca-sucursal", Oca, TipoEntrega.Sucursal, "Sucursal de OCA", 7100m + recargo, 3 + demora, 5 + demora)
        ]);
    }

    public Task<List<Sucursal>> SucursalesAsync(string codigoPostal) => Task.FromResult<List<Sucursal>>(
    [
        new("PRUEBA1", CorreoArgentino, "Sucursal de prueba Centro", $"Calle Inventada 123 (CP {codigoPostal})", "Lunes a viernes de 10 a 18"),
        new("PRUEBA2", CorreoArgentino, "Sucursal de prueba Norte", $"Avenida Inventada 456 (CP {codigoPostal})", "Lunes a viernes de 9 a 16"),
        new("ANDREANI1", Andreani, "Andreani de prueba", $"Calle Imaginaria 789 (CP {codigoPostal})", "Lunes a viernes de 9 a 18"),
        new("OCA1", Oca, "OCA de prueba", $"Avenida Imaginaria 321 (CP {codigoPostal})", "Lunes a viernes de 8 a 17")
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
