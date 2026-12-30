namespace EstacionDeco.Web.Pagos;

// Se completa con la sección "MercadoPago" de la configuración.
// Las claves van en user-secrets: nunca en appsettings.json ni en el código.
public class MercadoPagoOpciones
{
    // Access Token del entorno de prueba.
    public string? AccessToken { get; set; }

    // "Firma secreta" que Mercado Pago genera al guardar el webhook.
    public string? ClaveWebhook { get; set; }

    // Dirección https por la que se llega a la tienda desde internet.
    public string? UrlPublica { get; set; }

    public string BaseUrl { get; set; } = "https://api.mercadopago.com/";
}
