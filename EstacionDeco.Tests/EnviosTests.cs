using System.Net;
using System.Text.RegularExpressions;
using EstacionDeco.Web.Carrito;
using EstacionDeco.Web.Envios;
using EstacionDeco.Web.Models;
using EstacionDeco.Web.Pagos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EstacionDeco.Tests;

public class CalculosDeEnvioTests
{
    [Theory]
    [InlineData("5000", "5000")]
    [InlineData(" 1865 ", "1865")]
    [InlineData("b1865abc", "1865")]
    [InlineData("0123", null)]
    [InlineData("186", null)]
    [InlineData("18655", null)]
    [InlineData("5000.domicilio-expreso", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Codigo_postal(string? texto, string? esperado) => Assert.Equal(esperado, CodigoPostal.Leer(texto));

    [Fact]
    public void Las_fechas_saltean_el_fin_de_semana()
    {
        var jueves = new DateOnly(2026, 12, 31);
        Assert.Equal(new DateOnly(2027, 1, 4), DiasHabiles.Sumar(jueves, 2));
        Assert.Equal("entre el viernes 01/01 y el lunes 04/01", DiasHabiles.Rango(jueves, 1, 2));
    }

    [Fact]
    public void El_paquete_suma_pesos_y_apila_los_productos()
    {
        var paquete = Paquete.Armar([Linea(new(500, 12, 10, 8), 2), Linea(new(100, 4, 25, 6), 1)]);
        Assert.Equal(new Paquete(1100, 25, 10, 20), paquete);
    }

    [Fact]
    public void Sin_medidas_no_hay_paquete_y_uno_enorme_no_entra()
    {
        Assert.Null(Paquete.Armar([Linea(new(500, 12, 10, 8), 1), Linea(null, 1)]));
        Assert.False(Paquete.Armar([Linea(new(500, 12, 10, 8), 51)])!.EntraEnElCorreo); // 25,5 kg
        Assert.False(Paquete.Armar([Linea(new(1, 10, 10, 10), 16)])!.EntraEnElCorreo);  // 160 cm de alto
    }

    private static LineaCarrito Linea(Medidas? medidas, int cantidad) => new(new Producto
    {
        Nombre = "x", Slug = "x", Descripcion = "x", Medidas = medidas
    }, cantidad);
}

// La vela de ejemplo cuesta $ 12.500 y pesa 500 g. Enviarla a Córdoba (5000) sale $ 11.800 con el cotizador de prueba.
public sealed class EnviosTests : IDisposable
{
    private readonly TiendaDePrueba _tienda = new();

    public void Dispose() => _tienda.Dispose();

    [Fact]
    public async Task El_envio_a_domicilio_se_suma_al_total_y_se_guarda_con_el_pedido()
    {
        var navegador = await ConCarritoAsync(_tienda);
        await CodigoPostalAsync(navegador, "5000");
        var carrito = await LeerAsync(navegador, "/carrito");
        Assert.Contains("Envío a domicilio", carrito);
        Assert.Contains("data-total=\"$ 24.300,00\"", carrito);
        Assert.Contains("son de prueba", carrito);

        await ComprarAsync(navegador, "domicilio-clasico", Direccion());

        var pedido = await PedidoAsync();
        Assert.Equal(24300m, pedido.Total);
        Assert.Null(pedido.RetiroNombre);
        var envio = pedido.Envio!;
        Assert.Equal((11800m, 11800m, true, "5000"), (envio.Precio, envio.Costo, envio.EsDePrueba, envio.CodigoPostal));
        Assert.Equal(("San Martín", "123", null, "Córdoba", "X"),
            (envio.Calle, envio.Numero, envio.Piso, envio.Localidad, envio.Provincia));
        Assert.Equal((500, 12, 12, 12), (envio.PesoGramos, envio.LargoCm, envio.AnchoCm, envio.AltoCm));
        Assert.Null(envio.SucursalCodigo);
    }

    [Fact]
    public async Task A_sucursal_guarda_la_sucursal_y_no_pide_direccion()
    {
        var navegador = await ConCarritoAsync(_tienda);
        await CodigoPostalAsync(navegador, "1865");

        var sinSucursal = await ComprarAsync(navegador, "sucursal-clasico", []);
        Assert.Contains("Elegí una sucursal", await TextoAsync(sinSucursal));
        var inventada = await ComprarAsync(navegador, "sucursal-clasico", new() { ["SucursalCodigo"] = "NOEXISTE" });
        Assert.Contains("Elegí una sucursal", await TextoAsync(inventada));
        Assert.Equal(0, await CantidadAsync());

        await ComprarAsync(navegador, "sucursal-clasico", new() { ["SucursalCodigo"] = "PRUEBA2" });

        var pedido = await PedidoAsync();
        Assert.Equal(12500m + 6600m, pedido.Total);
        Assert.Equal(("PRUEBA2", "Sucursal de prueba Norte", null),
            (pedido.Envio!.SucursalCodigo, pedido.Envio.SucursalNombre, pedido.Envio.Calle));
    }

    [Theory]
    [InlineData("andreani-sucursal", "ANDREANI1", "OCA1", 7400)]
    [InlineData("oca-sucursal", "OCA1", "PRUEBA1", 7100)]
    public async Task Cada_correo_ofrece_solo_sus_sucursales(string opcion, string propia, string ajena, int precio)
    {
        var navegador = await ConCarritoAsync(_tienda);
        await CodigoPostalAsync(navegador, "1865");

        var conAjena = await ComprarAsync(navegador, opcion, new() { ["SucursalCodigo"] = ajena });
        var pagina = await TextoAsync(conAjena);
        Assert.Contains("Elegí una sucursal", pagina);
        Assert.Contains($"value=\"{propia}\"", pagina);
        Assert.DoesNotContain($"value=\"{ajena}\"", pagina);
        Assert.Equal(0, await CantidadAsync());

        await ComprarAsync(navegador, opcion, new() { ["SucursalCodigo"] = propia });
        var pedido = await PedidoAsync();
        Assert.Equal(12500m + precio, pedido.Total);
        Assert.Equal(propia, pedido.Envio!.SucursalCodigo);
    }

    [Theory]
    [InlineData("andreani-domicilio", "Andreani", 12600)]
    [InlineData("oca-domicilio", "OCA", 12300)]
    public async Task Andreani_y_OCA_a_domicilio_se_cobran_aunque_haya_envio_gratis(string opcion, string servicio, int precio)
    {
        await _tienda.ConBaseAsync(db => db.AjustesEnvio.ExecuteUpdateAsync(s => s.SetProperty(a => a.GratisDesde, 100m)));
        var navegador = await ConCarritoAsync(_tienda);
        await CodigoPostalAsync(navegador, "5000");

        await ComprarAsync(navegador, opcion, Direccion());

        var pedido = await PedidoAsync();
        Assert.Equal(12500m + precio, pedido.Total);
        Assert.Equal((servicio, (decimal)precio), (pedido.Envio!.Servicio, pedido.Envio.Precio));
    }

    [Theory]
    [InlineData("Direccion.Calle", "", "Escribí la calle")]
    [InlineData("Direccion.Provincia", "", "Elegí la provincia")]
    [InlineData("Direccion.Provincia", "O", "Elegí la provincia")]
    [InlineData("Direccion.Piso", "1234", "Usá hasta 3 caracteres")]
    [InlineData("CentavosVistos", "100", "El total cambió")]
    [InlineData("EntregaVista", "1865.domicilio-clasico", "Cambió la forma de entrega")]
    public async Task Con_un_dato_invalido_no_se_crea_el_pedido(string campo, string valor, string mensaje)
    {
        var navegador = await ConCarritoAsync(_tienda);
        await CodigoPostalAsync(navegador, "5000");
        var campos = Direccion();
        campos[campo] = valor;

        var respuesta = await ComprarAsync(navegador, "domicilio-clasico", campos);

        Assert.Contains(mensaje, await TextoAsync(respuesta));
        Assert.Equal(0, await CantidadAsync());
    }

    [Fact]
    public async Task A_domicilio_sin_ningun_campo_de_direccion_no_se_crea_el_pedido()
    {
        var navegador = await ConCarritoAsync(_tienda);
        await CodigoPostalAsync(navegador, "5000");

        var respuesta = await ComprarAsync(navegador, "domicilio-clasico", []);

        Assert.Contains("Escribí la calle", await TextoAsync(respuesta));
        Assert.Equal(0, await CantidadAsync());
    }

    [Theory]
    [InlineData("49999", true)]     // le falta un peso
    [InlineData("12500", false)]    // justo
    public async Task El_envio_gratis_es_solo_para_el_clasico(string desde, bool cobra)
    {
        var monto = decimal.Parse(desde);
        await _tienda.ConBaseAsync(db => db.AjustesEnvio.ExecuteUpdateAsync(s => s.SetProperty(a => a.GratisDesde, monto)));
        var navegador = await ConCarritoAsync(_tienda);
        await CodigoPostalAsync(navegador, "5000");

        var carrito = await LeerAsync(navegador, "/carrito");
        Assert.Contains(cobra ? "Te faltan $ 37.499,00" : "¡Tenés envío gratis", carrito);

        await ComprarAsync(navegador, "domicilio-clasico", Direccion());
        await ComprarAsync(navegador, "domicilio-expreso", Direccion());

        var pedidos = await _tienda.ConBaseAsync(db => db.Pedidos.AsNoTracking().Include(p => p.Envio).OrderBy(p => p.Id).ToListAsync());
        Assert.Equal(cobra ? 24300m : 12500m, pedidos[0].Total);
        Assert.Equal(11800m, pedidos[0].Envio!.Costo); // lo que paga la tienda queda registrado
        Assert.Equal(12500m + 13100m, pedidos[1].Total);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("99999")]
    public async Task Un_codigo_postal_invalido_avisa_y_no_ofrece_envios(string codigo)
    {
        var navegador = await ConCarritoAsync(_tienda);
        await CodigoPostalAsync(navegador, codigo);

        var carrito = await LeerAsync(navegador, "/carrito");

        Assert.Contains("Revisá el código postal", carrito);
        Assert.DoesNotContain("Envío a domicilio", carrito);
    }

    [Fact]
    public async Task Sin_medidas_solo_se_puede_retirar()
    {
        await _tienda.ConBaseAsync(db => db.Productos.ExecuteUpdateAsync(s => s.SetProperty(p => p.AltoCm, (int?)null)));
        var navegador = await ConCarritoAsync(_tienda);

        var carrito = await LeerAsync(navegador, "/carrito");

        Assert.Contains("todavía no se puede enviar por correo", carrito);
        Assert.Contains("Por ahora no estamos tomando pedidos", carrito); // los lugares de ejemplo están ocultos
        Assert.DoesNotContain("name=\"codigoPostal\"", carrito);
    }

    [Fact]
    public async Task Si_el_correo_no_responde_se_puede_retirar_igual()
    {
        using var tienda = new TiendaDePrueba { Cotizador = new CotizadorCaido() };
        await tienda.ConBaseAsync(db => db.PuntosRetiro.ExecuteUpdateAsync(s => s.SetProperty(p => p.Activo, true)));
        var navegador = await ConCarritoAsync(tienda);
        await CodigoPostalAsync(navegador, "5000");

        var carrito = await LeerAsync(navegador, "/carrito");

        Assert.Contains("No pudimos consultar los precios del correo", carrito);
        Assert.Contains("Puesto en la plaza", carrito);
    }

    [Fact]
    public void Publicada_la_tienda_no_usa_los_precios_de_prueba()
    {
        using var tienda = new TiendaDePrueba();
        using var publicada = tienda.WithWebHostBuilder(b => b.UseEnvironment("Production"));
        Assert.IsType<SinCotizador>(publicada.Services.GetRequiredService<ICotizador>());
    }

    [Fact]
    public async Task Desde_el_panel_se_cambian_las_medidas_y_el_envio_gratis()
    {
        var panel = _tienda.Navegador();
        await PanelTests.IngresarAsync(panel, TiendaDePrueba.Clave);

        var campos = new Dictionary<string, string>
        {
            ["Datos.Nombre"] = "Vela", ["Datos.Descripcion"] = "Vela", ["Datos.Precio"] = "100", ["Datos.Stock"] = "10",
            ["StockVisto"] = "10", ["Datos.CategoriaId"] = "1", ["Datos.Activo"] = "true", ["Datos.PesoGramos"] = "700"
        };
        var incompleto = await PanelTests.EnviarAsync(panel, "/admin/producto/1", "/admin/producto/1", campos);
        Assert.Contains("Completá el peso y las tres medidas", await TextoAsync(incompleto));

        (campos["Datos.LargoCm"], campos["Datos.AnchoCm"], campos["Datos.AltoCm"]) = ("20", "15", "10");
        await PanelTests.EnviarAsync(panel, "/admin/producto/1", "/admin/producto/1", campos);
        var producto = await _tienda.ConBaseAsync(db => db.Productos.AsNoTracking().SingleAsync(p => p.Id == 1));
        Assert.Equal(new Medidas(700, 20, 15, 10), producto.Medidas);

        foreach (var (texto, esperado) in new (string, decimal?)[] { ("50.000", 50000m), ("50000.5", 50000m), ("", null) })
        {
            await PanelTests.EnviarAsync(panel, "/admin/envios", "/admin/envios", new() { ["GratisDesde"] = texto });
            Assert.Equal(esperado, await _tienda.ConBaseAsync(db => db.AjustesEnvio.Select(a => a.GratisDesde).SingleAsync()));
        }
    }

    [Fact]
    public async Task Un_envio_pagado_se_despacha_y_el_comprador_lo_ve()
    {
        var navegador = await ConCarritoAsync(_tienda);
        await CodigoPostalAsync(navegador, "5000");
        await ComprarAsync(navegador, "domicilio-clasico", Direccion());
        await _tienda.ConBaseAsync(db => db.Pedidos.ExecuteUpdateAsync(s => s.SetProperty(p => p.Estado, EstadoPedido.Pagado)));
        var pedido = await PedidoAsync();

        var panel = _tienda.Navegador();
        await PanelTests.IngresarAsync(panel, TiendaDePrueba.Clave);
        var ruta = $"/admin/pedido/{pedido.Id}";
        var detalle = await LeerAsync(panel, ruta);
        Assert.Contains("Marcar como despachado", detalle);
        Assert.Contains("San Martín 123", detalle);
        Assert.Contains("El precio es de prueba", detalle);
        await PanelTests.EnviarAsync(panel, ruta, ruta + "?handler=Listo", new() { ["listo"] = "true" });

        Assert.Contains("Envío a Córdoba", await LeerAsync(panel, "/admin/pedidos"));
        Assert.Contains("¡Tu pedido está en camino!", await LeerAsync(navegador, $"/pedido/{pedido.Codigo}"));
    }

    private static Dictionary<string, string> Direccion() => new()
    {
        ["Direccion.Calle"] = "San Martín", ["Direccion.Numero"] = "123",
        ["Direccion.Localidad"] = "Córdoba", ["Direccion.Provincia"] = "X"
    };

    private Task<int> CantidadAsync() => _tienda.ConBaseAsync(db => db.Pedidos.CountAsync());

    private Task<Pedido> PedidoAsync() =>
        _tienda.ConBaseAsync(db => db.Pedidos.AsNoTracking().Include(p => p.Envio).SingleAsync());

    private static Task<HttpResponseMessage> CodigoPostalAsync(HttpClient navegador, string codigo) =>
        PanelTests.EnviarAsync(navegador, "/carrito", "/carrito?handler=CodigoPostal", new() { ["codigoPostal"] = codigo });

    internal static async Task<HttpClient> ConCarritoAsync(TiendaDePrueba tienda)
    {
        var navegador = tienda.Navegador();
        const string producto = "/producto/vela-de-soja-vainilla";
        await PanelTests.EnviarAsync(navegador, producto, producto, new() { ["cantidad"] = "1" });
        return navegador;
    }

    // Elige la entrega en el carrito y completa la compra, como una persona.
    // Mercado Pago no responde en estas pruebas: el pedido se guarda y queda cancelado.
    internal static async Task<HttpResponseMessage> ComprarAsync(
        HttpClient navegador, string? entrega, Dictionary<string, string> extra)
    {
        var elegida = entrega is null ? new Dictionary<string, string>() : new() { ["entrega"] = entrega };
        var paso = await PanelTests.EnviarAsync(navegador, "/carrito", "/carrito?handler=Continuar", elegida);
        const string pagina = "/finalizar-compra";
        if (paso.Headers.Location?.ToString() != pagina) return await navegador.GetAsync("/carrito");

        var html = await navegador.GetStringAsync(pagina);
        var campos = new Dictionary<string, string>
        {
            ["CentavosVistos"] = Oculto(html, "CentavosVistos"), ["EntregaVista"] = Oculto(html, "EntregaVista"),
            ["Datos.Nombre"] = "Ana", ["Datos.Email"] = "ana@example.com", ["Datos.Telefono"] = "1155550000"
        };
        foreach (var (campo, valor) in extra) campos[campo] = valor;
        return await PanelTests.EnviarAsync(navegador, pagina, pagina, campos);
    }

    private static string Oculto(string html, string nombre) =>
        Regex.Match(html, $"name=\"{nombre}\" value=\"([^\"]+)\"").Groups[1].Value;

    // La moneda separa el signo con un espacio especial; acá se compara con uno común.
    internal static async Task<string> TextoAsync(HttpResponseMessage respuesta) =>
        WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()).Replace('\u00A0', ' ');

    internal static async Task<string> LeerAsync(HttpClient navegador, string ruta) =>
        await TextoAsync((await navegador.GetAsync(ruta)).EnsureSuccessStatusCode());

    private sealed class CotizadorCaido : ICotizador
    {
        public bool Disponible => true;
        public bool EsDePrueba => true;
        public Task<List<Cotizacion>> CotizarAsync(string codigoPostal, Paquete paquete) => throw new CotizadorException("caído");
        public Task<List<Sucursal>> SucursalesAsync(string codigoPostal) => throw new CotizadorException("caído");
    }
}
