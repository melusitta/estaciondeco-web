using System.Net;
using System.Text.RegularExpressions;
using EstacionDeco.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Tests;

public sealed class RetirosTests : IDisposable
{
    private readonly TiendaDePrueba _tienda = new();

    public void Dispose() => _tienda.Dispose();

    [Fact]
    public async Task Los_lugares_de_ejemplo_estan_ocultos_y_sin_lugares_no_se_puede_comprar()
    {
        var navegador = await ConCarritoAsync();

        var pagina = await LeerAsync(navegador, "/finalizar-compra");
        Assert.Contains("Por ahora no estamos tomando pedidos", pagina);
        Assert.DoesNotContain("Pagar con Mercado Pago", pagina);
        Assert.DoesNotContain("Puesto en la plaza", pagina);

        await ComprarAsync(navegador, retiroId: "1");
        Assert.Equal(0, await PedidosAsync());
    }

    [Fact]
    public async Task El_pedido_guarda_una_copia_del_lugar_elegido()
    {
        await AgregarAsync("Estación", activo: true);
        var plaza = await AgregarAsync("Plaza", activo: true);
        var navegador = await ConCarritoAsync();

        await ComprarAsync(navegador, plaza.ToString());
        await _tienda.ConBaseAsync(db => db.PuntosRetiro
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Nombre, "Otro").SetProperty(p => p.Direccion, "Otra")));

        var pedido = await _tienda.ConBaseAsync(db => db.Pedidos.AsNoTracking().SingleAsync());
        Assert.Equal(("Plaza", "Dirección de Plaza", "De 15 a 20"),
            (pedido.RetiroNombre, pedido.RetiroDireccion, pedido.RetiroHorario));
        Assert.Equal(12500m, pedido.Total); // retirar es gratis
    }

    [Theory]
    [InlineData(null, "Elegí dónde retirar")]
    [InlineData("oculto", "Ese lugar ya no está disponible")]
    [InlineData("9999", "Ese lugar ya no está disponible")]
    [InlineData("abc", "Revisá este valor")]
    public async Task Sin_un_lugar_valido_no_se_crea_el_pedido(string? elegido, string mensaje)
    {
        await AgregarAsync("Estación", activo: true);
        await AgregarAsync("Plaza", activo: true);
        var oculto = await AgregarAsync("Oculto", activo: false);
        var navegador = await ConCarritoAsync();

        var respuesta = await ComprarAsync(navegador, elegido == "oculto" ? oculto.ToString() : elegido);

        Assert.Contains(mensaje, WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
        Assert.Equal(0, await PedidosAsync());
    }

    [Fact]
    public async Task Desde_el_panel_se_completa_un_lugar_y_aparece_en_la_tienda()
    {
        var panel = _tienda.Navegador();
        await PanelTests.IngresarAsync(panel, TiendaDePrueba.Clave);
        var campos = new Dictionary<string, string>
        {
            ["Datos.Nombre"] = "Puesto en la plaza", ["Datos.Direccion"] = "",
            ["Datos.Horario"] = "Sábados de 15 a 20", ["Datos.Activo"] = "true"
        };

        // Sin la dirección no se guarda, así que nunca se publica un lugar incompleto.
        var incompleto = await PanelTests.EnviarAsync(panel, "/admin/retiro/2", "/admin/retiro/2", campos);
        Assert.Contains("Escribí dónde queda", WebUtility.HtmlDecode(await incompleto.Content.ReadAsStringAsync()));

        campos["Datos.Direccion"] = "Plaza de prueba";
        var guardado = await PanelTests.EnviarAsync(panel, "/admin/retiro/2", "/admin/retiro/2", campos);
        Assert.Equal(HttpStatusCode.Redirect, guardado.StatusCode);

        var pagina = await LeerAsync(await ConCarritoAsync(), "/finalizar-compra");
        Assert.Contains("Plaza de prueba", pagina);
        Assert.Contains("checked", pagina); // si hay uno solo, ya viene elegido

        campos["Datos.Activo"] = "false";
        await PanelTests.EnviarAsync(panel, "/admin/retiro/2", "/admin/retiro/2", campos);
        Assert.DoesNotContain("Plaza de prueba", await LeerAsync(await ConCarritoAsync(), "/finalizar-compra"));
    }

    [Theory]
    [InlineData(EstadoPedido.Pagado, true)]
    [InlineData(EstadoPedido.Pendiente, false)]
    [InlineData(EstadoPedido.Reembolsado, false)]
    public async Task Solo_un_pedido_pagado_puede_estar_listo(EstadoPedido estado, bool esperado)
    {
        var panel = _tienda.Navegador();
        await PanelTests.IngresarAsync(panel, TiendaDePrueba.Clave);
        var (id, codigo) = await _tienda.ConBaseAsync(async db =>
        {
            var pedido = new Pedido
            {
                Codigo = Guid.NewGuid().ToString("N"), Estado = estado, Nombre = "Ana", Email = "ana@example.com",
                Telefono = "1155550000", Total = 100m, RetiroNombre = "Plaza", RetiroDireccion = "Centro", RetiroHorario = "Sábados"
            };
            db.Pedidos.Add(pedido);
            await db.SaveChangesAsync();
            return (pedido.Id, pedido.Codigo);
        });

        await PanelTests.EnviarAsync(panel, $"/admin/pedido/{id}", $"/admin/pedido/{id}?handler=Listo", new() { ["listo"] = "true" });

        var listo = await _tienda.ConBaseAsync(db => db.Pedidos.Where(p => p.Id == id).Select(p => p.ListoUtc).SingleAsync());
        Assert.Equal(esperado, listo is not null);
        var publica = await LeerAsync(_tienda.Navegador(), $"/pedido/{codigo}");
        Assert.Equal(esperado, publica.Contains("¡Tu pedido está listo!"));
    }

    private Task<int> AgregarAsync(string nombre, bool activo) => _tienda.ConBaseAsync(async db =>
    {
        var punto = new PuntoRetiro { Nombre = nombre, Direccion = $"Dirección de {nombre}", Horario = "De 15 a 20", Activo = activo };
        db.PuntosRetiro.Add(punto);
        await db.SaveChangesAsync();
        return punto.Id;
    });

    private Task<int> PedidosAsync() => _tienda.ConBaseAsync(db => db.Pedidos.CountAsync());

    private async Task<HttpClient> ConCarritoAsync()
    {
        var navegador = _tienda.Navegador();
        const string producto = "/producto/vela-de-soja-vainilla";
        await PanelTests.EnviarAsync(navegador, producto, producto, new() { ["cantidad"] = "1" });
        return navegador;
    }

    // Mercado Pago no responde en estas pruebas: el pedido se guarda y queda cancelado.
    private static async Task<HttpResponseMessage> ComprarAsync(HttpClient navegador, string? retiroId)
    {
        const string pagina = "/finalizar-compra";
        var vistos = Regex.Match(await navegador.GetStringAsync(pagina), "name=\"CentavosVistos\" value=\"(\\d+)\"").Groups[1].Value;
        var campos = new Dictionary<string, string>
        {
            ["CentavosVistos"] = vistos, ["Datos.Nombre"] = "Ana",
            ["Datos.Email"] = "ana@example.com", ["Datos.Telefono"] = "1155550000"
        };
        if (retiroId is not null) campos["RetiroId"] = retiroId;
        return await PanelTests.EnviarAsync(navegador, pagina, pagina, campos);
    }

    private static async Task<string> LeerAsync(HttpClient navegador, string ruta) =>
        WebUtility.HtmlDecode(await navegador.GetStringAsync(ruta));
}
