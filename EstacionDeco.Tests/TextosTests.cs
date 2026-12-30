using EstacionDeco.Web.Panel;

namespace EstacionDeco.Tests;

public class TextosTests
{
    [Theory]
    [InlineData("12500", 12500)]
    [InlineData("12.500", 12500)]
    [InlineData("12500,5", 12500.5)]
    [InlineData("12.500,50", 12500.5)]
    [InlineData(" $ 1.234.567 ", 1234567)]
    [InlineData("0,50", 0.5)]
    public void Lee_precios_argentinos(string texto, double esperado)
    {
        Assert.True(Precio.TryLeer(texto, out var precio));
        Assert.Equal((decimal)esperado, precio);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("gratis")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("12500.50")]
    [InlineData("12.50")]
    [InlineData("1.2500")]
    [InlineData("12,500.50")]
    [InlineData("12,505")]
    [InlineData("1e5")]
    [InlineData("999999999")]
    public void Rechaza_precios_ambiguos_o_invalidos(string? texto) => Assert.False(Precio.TryLeer(texto, out _));

    [Fact]
    public void Lo_que_escribe_se_puede_volver_a_leer()
    {
        Assert.Equal("1.234.567,80", Precio.Escribir(1234567.8m));
        Assert.True(Precio.TryLeer(Precio.Escribir(1234567.8m), out var precio));
        Assert.Equal(1234567.8m, precio);
    }

    [Theory]
    [InlineData("Vela de soja: Ñandú!", "vela-de-soja-nandu")]
    [InlineData("  Sándalo   x 10 ", "sandalo-x-10")]
    [InlineData("¡!", "producto")]
    public void Arma_direcciones_legibles(string nombre, string esperado) =>
        Assert.Equal(esperado, Slug.Crear(nombre, "producto"));

    [Fact]
    public void Muestra_la_hora_argentina() =>
        Assert.Equal("31/12/2026 22:30", Hora.Argentina(new DateTime(2027, 1, 1, 1, 30, 0)));
}
