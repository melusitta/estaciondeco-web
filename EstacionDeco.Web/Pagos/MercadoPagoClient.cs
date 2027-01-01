using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using EstacionDeco.Web.Models;
using Microsoft.Extensions.Options;

namespace EstacionDeco.Web.Pagos;

public record OrdenCreada(string Id, string CheckoutUrl);

// Los campos que necesitamos de una orden consultada a Mercado Pago.
public record OrdenMercadoPago(
    string? Id,
    string? Status,
    string? StatusDetail,
    string? ExternalReference,
    string? TotalAmount,
    string? TotalPaidAmount,
    string? Currency);

public class MercadoPagoException(string mensaje, Exception? causa = null) : Exception(mensaje, causa);

// El único lugar que habla con la API de Mercado Pago.
// Referencia: https://www.mercadopago.com.ar/developers/es/reference/online-payments/checkout-pro/create-order/post
public class MercadoPagoClient(
    HttpClient http,
    IOptions<MercadoPagoOpciones> opciones,
    ILogger<MercadoPagoClient> logger)
{
    // Mercado Pago usa nombres como "total_amount"; en C# escribimos TotalAmount.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public bool Configurado => !string.IsNullOrWhiteSpace(opciones.Value.AccessToken);

    public async Task<OrdenCreada> CrearOrdenAsync(Pedido pedido)
    {
        var items = pedido.Items
            .Select(i => new ItemOrden(i.Nombre, i.Cantidad, Monto(i.PrecioUnitario),
                i.ProductoId.ToString(CultureInfo.InvariantCulture)))
            .ToList();
        // El envío va como un renglón más, para que la suma de los renglones dé el total.
        if (pedido.Envio is { Precio: > 0 } envio)
        {
            items.Add(new ItemOrden($"Envío: {envio.Servicio}", 1, Monto(envio.Precio), "envio"));
        }

        var cuerpo = new Dictionary<string, object>
        {
            ["type"] = "online",
            ["processing_mode"] = "manual",
            ["total_amount"] = Monto(pedido.Total),
            ["external_reference"] = pedido.Codigo,
            ["payer"] = new { email = pedido.Email },
            ["items"] = items
        };

        var config = new Dictionary<string, object> { ["statement_descriptor"] = "ESTACIONDECO" };
        if (UrlDelPedido(pedido.Codigo) is { } url)
        {
            // Las tres llevan a la misma página, que muestra el estado verificado.
            config["online"] = new { success_url = url, failure_url = url, pending_url = url, auto_return = "approved" };
        }
        else
        {
            logger.LogWarning("Sin MercadoPago:UrlPublica con https, el comprador no vuelve solo a la tienda.");
        }
        cuerpo["config"] = config;

        using var pedidoHttp = new HttpRequestMessage(HttpMethod.Post, "v1/orders")
        {
            Content = JsonContent.Create(cuerpo, options: Json)
        };
        // Si este mismo envío llegara dos veces, Mercado Pago no crea dos órdenes.
        pedidoHttp.Headers.Add("X-Idempotency-Key", pedido.Codigo);

        using var respuesta = await EnviarAsync(pedidoHttp);
        await ExigirExitoAsync(respuesta, "crear la orden");

        var datos = await LeerAsync<RespuestaCreacion>(respuesta);
        if (string.IsNullOrEmpty(datos.Id)
            || !Uri.TryCreate(datos.CheckoutUrl, UriKind.Absolute, out var destino)
            || destino.Scheme != Uri.UriSchemeHttps)
        {
            throw new MercadoPagoException("Mercado Pago no devolvió el enlace de pago.");
        }

        return new OrdenCreada(datos.Id, datos.CheckoutUrl!);
    }

    // Devuelve null si Mercado Pago dice que la orden no existe.
    public async Task<OrdenMercadoPago?> ObtenerOrdenAsync(string ordenId)
    {
        using var pedidoHttp = new HttpRequestMessage(HttpMethod.Get, $"v1/orders/{Uri.EscapeDataString(ordenId)}");
        using var respuesta = await EnviarAsync(pedidoHttp);
        if (respuesta.StatusCode == HttpStatusCode.NotFound) return null;

        await ExigirExitoAsync(respuesta, "consultar la orden");
        return await LeerAsync<OrdenMercadoPago>(respuesta);
    }

    private async Task<HttpResponseMessage> EnviarAsync(HttpRequestMessage pedidoHttp)
    {
        if (!Configurado) throw new MercadoPagoException("Falta MercadoPago:AccessToken en user-secrets.");

        pedidoHttp.Headers.Authorization = new AuthenticationHeaderValue("Bearer", opciones.Value.AccessToken!.Trim());
        try
        {
            return await http.SendAsync(pedidoHttp);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new MercadoPagoException("No se pudo conectar con Mercado Pago.", ex);
        }
    }

    private async Task ExigirExitoAsync(HttpResponseMessage respuesta, string accion)
    {
        if (respuesta.IsSuccessStatusCode) return;

        var detalle = await respuesta.Content.ReadAsStringAsync();
        logger.LogError("Mercado Pago respondió {Codigo} al {Accion}: {Detalle}",
            (int)respuesta.StatusCode, accion, detalle.Length > 1000 ? detalle[..1000] : detalle);
        throw new MercadoPagoException($"Mercado Pago respondió {(int)respuesta.StatusCode} al {accion}.");
    }

    private static async Task<T> LeerAsync<T>(HttpResponseMessage respuesta)
    {
        try
        {
            return await respuesta.Content.ReadFromJsonAsync<T>(Json)
                ?? throw new MercadoPagoException("Mercado Pago devolvió una respuesta vacía.");
        }
        catch (JsonException ex)
        {
            throw new MercadoPagoException("No se entendió la respuesta de Mercado Pago.", ex);
        }
    }

    private string? UrlDelPedido(string codigo) =>
        Uri.TryCreate(opciones.Value.UrlPublica, UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps
            ? $"{url.GetLeftPart(UriPartial.Authority)}/pedido/{codigo}"
            : null;

    // Siempre con punto y dos decimales ("12500.50"), sin importar el idioma del servidor.
    private static string Monto(decimal pesos) => pesos.ToString("0.00", CultureInfo.InvariantCulture);

    private record ItemOrden(string Title, int Quantity, string UnitPrice, string ExternalCode);
    private record RespuestaCreacion(string? Id, string? CheckoutUrl);
}
