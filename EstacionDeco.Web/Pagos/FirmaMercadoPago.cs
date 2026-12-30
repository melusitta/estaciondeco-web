using System.Security.Cryptography;
using System.Text;

namespace EstacionDeco.Web.Pagos;

// Comprueba que un aviso lo mandó Mercado Pago y no otra persona.
// Los dos conocemos la clave secreta: si la firma calculada acá coincide con la recibida, es auténtico.
// Referencia: https://www.mercadopago.com.ar/developers/es/docs/checkout-pro-orders/notifications
public static class FirmaMercadoPago
{
    public static bool EsValida(string clave, string? xSignature, string? xRequestId, string? dataId)
    {
        // El encabezado llega así: "ts=1742505638683,v1=ced36ab6..."
        string? ts = null, v1 = null;
        foreach (var parte in (xSignature ?? "").Split(','))
        {
            var dato = parte.Split('=', 2);
            if (dato.Length != 2) continue;
            if (dato[0].Trim() == "ts") ts = dato[1].Trim();
            if (dato[0].Trim() == "v1") v1 = dato[1].Trim();
        }
        if (string.IsNullOrEmpty(ts) || string.IsNullOrEmpty(v1)) return false;

        // Los datos que no llegan se omiten, y el id va en minúsculas.
        var manifiesto = new StringBuilder();
        if (!string.IsNullOrEmpty(dataId)) manifiesto.Append($"id:{dataId.ToLowerInvariant()};");
        if (!string.IsNullOrEmpty(xRequestId)) manifiesto.Append($"request-id:{xRequestId};");
        manifiesto.Append($"ts:{ts};");

        var calculada = Convert.ToHexStringLower(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(clave), Encoding.UTF8.GetBytes(manifiesto.ToString())));

        // Compara en tiempo constante, para no dar pistas de cuántos caracteres coinciden.
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(calculada), Encoding.UTF8.GetBytes(v1));
    }
}
