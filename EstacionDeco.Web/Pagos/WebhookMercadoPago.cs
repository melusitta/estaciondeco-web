using Microsoft.Extensions.Options;

namespace EstacionDeco.Web.Pagos;

// Webhook: una dirección que Mercado Pago llama para avisar que una orden cambió.
// Funciona aunque el comprador cierre el navegador antes de volver a la tienda.
public static class WebhookMercadoPago
{
    public const string Ruta = "/webhooks/mercadopago";

    public static void MapWebhookMercadoPago(this WebApplication app) => app.MapPost(Ruta, RecibirAsync);

    private static async Task<IResult> RecibirAsync(
        HttpRequest pedidoHttp,
        PedidoService pedidos,
        IOptions<MercadoPagoOpciones> opciones,
        ILoggerFactory loggers)
    {
        var logger = loggers.CreateLogger("WebhookMercadoPago");

        var clave = opciones.Value.ClaveWebhook?.Trim();
        if (string.IsNullOrEmpty(clave))
        {
            logger.LogError("Llegó un aviso, pero falta MercadoPago:ClaveWebhook en user-secrets.");
            return Responder(StatusCodes.Status503ServiceUnavailable, "sin configurar");
        }

        // Ejemplo de llamada: POST /webhooks/mercadopago?data.id=ORD01...&type=order
        var dataId = pedidoHttp.Query["data.id"].ToString();
        if (!FirmaMercadoPago.EsValida(clave, pedidoHttp.Headers["x-signature"], pedidoHttp.Headers["x-request-id"], dataId))
        {
            logger.LogWarning("Se rechazó un aviso con firma inválida.");
            return Responder(StatusCodes.Status401Unauthorized, "firma invalida");
        }

        if (pedidoHttp.Query["type"] != "order" || dataId.Length == 0)
        {
            return Responder(StatusCodes.Status200OK, "ignorado");
        }

        try
        {
            var actualizado = await pedidos.ActualizarAsync(dataId);
            logger.LogInformation("Aviso de la orden {Orden}: {Resultado}", dataId,
                actualizado ? "pedido actualizado" : "no corresponde a ningún pedido");
            return Responder(StatusCodes.Status200OK, "recibido");
        }
        catch (MercadoPagoException ex)
        {
            // Al no recibir un 200, Mercado Pago vuelve a avisar más tarde.
            logger.LogError(ex, "No se pudo verificar la orden {Orden}.", dataId);
            return Responder(StatusCodes.Status502BadGateway, "reintentar");
        }
    }

    // Con contenido propio, la tienda no reemplaza la respuesta por su página de error.
    private static IResult Responder(int codigo, string estado) => Results.Json(new { estado }, statusCode: codigo);
}
