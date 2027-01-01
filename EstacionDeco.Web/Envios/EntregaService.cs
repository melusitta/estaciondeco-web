using EstacionDeco.Web.Carrito;
using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using EstacionDeco.Web.Panel;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Envios;

// Una forma de recibir la compra. Tiene Retiro o Cotizacion, según el tipo.
public record OpcionEntrega(
    string Id, TipoEntrega Tipo, string Nombre, decimal Precio, string Detalle,
    PuntoRetiro? Retiro = null, Cotizacion? Cotizacion = null);

public record Entregas(
    string? CodigoPostal,
    string? ElegidaId,
    List<OpcionEntrega> Opciones,
    List<Sucursal> Sucursales,
    Paquete? Paquete,
    bool HayCorreo,          // la tienda puede cotizar envíos
    bool EsDePrueba,
    string? Aviso,
    decimal? GratisDesde)
{
    // Lo que el comprador eligió antes, solo si todavía existe.
    public OpcionEntrega? Elegida => Opciones.FirstOrDefault(o => o.Id == ElegidaId);

    // Las sucursales del correo de esa opción: un paquete de OCA no se retira en Andreani.
    public List<Sucursal> SucursalesDe(OpcionEntrega opcion) => opcion.Tipo == TipoEntrega.Sucursal
        ? [.. Sucursales.Where(s => s.Correo == opcion.Cotizacion?.Correo)]
        : [];

    // El paquete se conoce y entra en el correo: tiene sentido pedir el código postal.
    public bool SePuedeEnviar => HayCorreo && Paquete is { EntraEnElCorreo: true };

    public bool SePuedeComprar => SePuedeEnviar || Opciones.Count > 0;
}

// Arma las formas de entrega del carrito, siempre con precios calculados en el servidor.
public class EntregaService(
    TiendaContext db, ICotizador cotizador, IHttpContextAccessor accesor, ILogger<EntregaService> logger)
{
    // Guarda solo el código postal y qué opción se eligió: "5000.domicilio-clasico". Nunca un precio.
    public const string Cookie = "entrega";

    private HttpContext Http => accesor.HttpContext
        ?? throw new InvalidOperationException("Las entregas solo funcionan dentro de un pedido web.");

    public async Task<Entregas> ObtenerAsync(DetalleCarrito carrito)
    {
        var (codigoPostal, elegida) = Leer();
        var paquete = Paquete.Armar(carrito.Lineas);
        var gratisDesde = cotizador.Disponible
            ? await db.AjustesEnvio.Select(a => a.GratisDesde).FirstOrDefaultAsync()
            : null;

        var opciones = new List<OpcionEntrega>();
        var sucursales = new List<Sucursal>();
        string? aviso = null;

        if (cotizador.Disponible && paquete is null)
        {
            aviso = "Algún producto de tu carrito todavía no se puede enviar por correo.";
        }
        else if (cotizador.Disponible && !paquete!.EntraEnElCorreo)
        {
            aviso = "Tu compra es demasiado grande para enviarla por correo.";
        }
        else if (cotizador.Disponible && codigoPostal is not null)
        {
            try
            {
                var esGratis = gratisDesde is not null && carrito.Total >= gratisDesde;
                var cotizaciones = await cotizador.CotizarAsync(codigoPostal, paquete!);
                sucursales = await cotizador.SucursalesAsync(codigoPostal);

                var hoy = Hora.Hoy();
                opciones.AddRange(cotizaciones
                    // Si ese correo no tiene sucursales en la zona, no se ofrece retirar en una.
                    .Where(c => c.Tipo != TipoEntrega.Sucursal || sucursales.Any(s => s.Correo == c.Correo))
                    .Select(c => new OpcionEntrega(c.Codigo, c.Tipo, c.Servicio,
                        esGratis && c.PuedeSerGratis ? 0m : c.Precio,
                        DiasHabiles.Rango(hoy, c.DiasMinimo, c.DiasMaximo), Cotizacion: c)));

                if (opciones.Count == 0) aviso = "El correo no llega a ese código postal.";
            }
            catch (CotizadorException ex)
            {
                logger.LogError(ex, "No se pudo cotizar el envío.");
                opciones.Clear();
                aviso = "No pudimos consultar los precios del correo. Probá de nuevo en unos minutos.";
            }
        }

        var retiros = await db.PuntosRetiro.AsNoTracking().Where(p => p.Activo).OrderBy(p => p.Id).ToListAsync();
        opciones.AddRange(retiros.Select(r =>
            new OpcionEntrega($"retiro-{r.Id}", TipoEntrega.Retiro, r.Nombre, 0m, r.Horario, Retiro: r)));

        return new Entregas(codigoPostal, elegida, opciones, sucursales, paquete,
            cotizador.Disponible, cotizador.EsDePrueba, aviso, gratisDesde);
    }

    public void GuardarCodigoPostal(string codigoPostal) => Guardar(codigoPostal, Leer().Elegida);

    public void GuardarElegida(string id) => Guardar(Leer().CodigoPostal, id);

    // El visitante puede editar la cookie: el código se valida acá, y la opción al buscarla en la lista.
    private (string? CodigoPostal, string? Elegida) Leer()
    {
        var partes = (Http.Request.Cookies[Cookie] ?? "").Split('.', 2);
        return (CodigoPostal.Leer(partes[0]), partes.Length == 2 && partes[1].Length > 0 ? partes[1] : null);
    }

    private void Guardar(string? codigoPostal, string? elegida) =>
        Http.Response.Cookies.Append(Cookie, $"{codigoPostal}.{elegida}", new CookieOptions
        {
            MaxAge = TimeSpan.FromDays(14),
            HttpOnly = true,
            Secure = Http.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            IsEssential = true
        });
}
