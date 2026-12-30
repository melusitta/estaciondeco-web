using System.Security.Cryptography;
using System.Text;
using EstacionDeco.Web.Pagos;

namespace EstacionDeco.Tests;

public class FirmaMercadoPagoTests
{
    private const string Clave = "clave-de-prueba";
    private const string Orden = "ORD01JQ4S4KY8HWQ6NA5PXB65B3D3";

    // La plantilla está escrita a mano, tal como figura en la documentación.
    private static readonly string Correcta =
        "ts=1742505638683,v1=" + Hmac("id:ord01jq4s4ky8hwq6na5pxb65b3d3;request-id:abc-123;ts:1742505638683;");

    [Fact]
    public void Acepta_la_firma_documentada_con_el_id_en_minusculas()
    {
        Assert.True(FirmaMercadoPago.EsValida(Clave, Correcta, "abc-123", Orden));
    }

    [Fact]
    public void Omite_los_datos_que_no_llegan()
    {
        var firma = "ts=5,v1=" + Hmac("ts:5;");
        Assert.True(FirmaMercadoPago.EsValida(Clave, firma, null, null));
    }

    [Fact]
    public void Rechaza_si_cambia_cualquier_dato()
    {
        Assert.False(FirmaMercadoPago.EsValida("otra-clave", Correcta, "abc-123", Orden));
        Assert.False(FirmaMercadoPago.EsValida(Clave, Correcta, "otro", Orden));
        Assert.False(FirmaMercadoPago.EsValida(Clave, Correcta, "abc-123", "ORD02"));
        Assert.False(FirmaMercadoPago.EsValida(Clave, Correcta.Replace("ts=1742505638683", "ts=1"), "abc-123", Orden));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hola")]
    [InlineData("ts=1")]
    [InlineData("v1=abc")]
    [InlineData("ts=1,v1=")]
    [InlineData("ts=1,v1=ñ")]
    public void Rechaza_encabezados_incompletos(string? encabezado)
    {
        Assert.False(FirmaMercadoPago.EsValida(Clave, encabezado, "abc-123", Orden));
    }

    private static string Hmac(string texto) => Convert.ToHexString(
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(Clave), Encoding.UTF8.GetBytes(texto))).ToLowerInvariant();
}
