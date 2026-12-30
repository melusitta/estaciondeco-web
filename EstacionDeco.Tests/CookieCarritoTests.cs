using EstacionDeco.Web.Carrito;

namespace EstacionDeco.Tests;

// [Fact] es una prueba. [Theory] es la misma prueba repetida con cada [InlineData].
public class CookieCarritoTests
{
    [Fact]
    public void Lo_que_se_escribe_se_puede_volver_a_leer()
    {
        List<ItemCarrito> items = [new(3, 2), new(7, 1)];

        var texto = CookieCarrito.Escribir(items);

        Assert.Equal("3-2.7-1", texto);
        Assert.Equal(items, CookieCarrito.Leer(texto));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hola")]
    [InlineData("1")]
    [InlineData("1-0")]
    [InlineData("1--5")]
    [InlineData("-1-5")]
    [InlineData("1-2-3")]
    [InlineData("1-1,5")]
    [InlineData("99999999999-1")]
    [InlineData("1-99999999999")]
    public void Una_cookie_alterada_se_ignora(string? texto)
    {
        Assert.Empty(CookieCarrito.Leer(texto));
    }

    [Fact]
    public void Conserva_lo_valido_y_descarta_lo_demas()
    {
        Assert.Equal([new ItemCarrito(3, 2)], CookieCarrito.Leer("x.3-2.4-0"));
    }

    [Fact]
    public void Un_producto_repetido_cuenta_una_sola_vez()
    {
        Assert.Equal([new ItemCarrito(3, 2)], CookieCarrito.Leer("3-2.3-9"));
    }

    [Fact]
    public void Limita_la_cantidad_y_el_numero_de_productos()
    {
        var texto = string.Join('.', Enumerable.Range(1, 80).Select(id => $"{id}-5000"));

        var items = CookieCarrito.Leer(texto);

        Assert.Equal(CookieCarrito.MaximoProductos, items.Count);
        Assert.All(items, i => Assert.Equal(CookieCarrito.MaximoCantidad, i.Cantidad));
    }
}
