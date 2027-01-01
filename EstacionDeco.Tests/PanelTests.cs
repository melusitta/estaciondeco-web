using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using EstacionDeco.Web.Data;
using EstacionDeco.Web.Envios;
using EstacionDeco.Web.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace EstacionDeco.Tests;

// Levanta la tienda completa, con una base y una carpeta de fotos temporales.
public sealed class TiendaDePrueba : WebApplicationFactory<Program>
{
    public const string Email = "panel@example.com";
    public const string Clave = "clave solo para pruebas";

    private readonly string _carpeta = Directory.CreateTempSubdirectory("estaciondeco-").FullName;

    // Para simular un correo distinto del cotizador de prueba.
    public ICotizador? Cotizador { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        if (Cotizador is not null) builder.ConfigureTestServices(s => s.AddSingleton(Cotizador));
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Tienda", $"Data Source={Path.Combine(_carpeta, "prueba.db")}");
        builder.UseSetting("Fotos:Carpeta", Path.Combine(_carpeta, "fotos"));
        builder.UseSetting("Admin:Email", Email);
        builder.UseSetting("Admin:ClaveInicial", Clave);
        // Nunca usa las claves reales ni sale a internet.
        builder.UseSetting("MercadoPago:AccessToken", "token-de-prueba");
        builder.UseSetting("MercadoPago:BaseUrl", "http://127.0.0.1:9/");
    }

    public HttpClient Navegador() => CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        BaseAddress = new Uri("https://localhost")
    });

    public async Task<T> ConBaseAsync<T>(Func<TiendaContext, Task<T>> accion)
    {
        using var scope = Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<TiendaContext>());
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_carpeta)) Directory.Delete(_carpeta, recursive: true);
    }
}

public sealed class PanelTests : IDisposable
{
    private readonly TiendaDePrueba _tienda = new();

    public void Dispose() => _tienda.Dispose();

    [Fact]
    public async Task Sin_sesion_ninguna_pagina_del_panel_se_abre()
    {
        var navegador = _tienda.Navegador();
        var rutas = _tienda.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(e => "/" + e.RoutePattern.RawText!.TrimStart('/'))
            .Where(r => r.StartsWith("/admin", StringComparison.OrdinalIgnoreCase) && !r.Contains("ingresar", StringComparison.OrdinalIgnoreCase))
            .Select(r => Regex.Replace(r, @"\{[^}]+\}", "1"))
            .Distinct()
            .ToList();
        Assert.True(rutas.Count >= 10, string.Join(", ", rutas));

        foreach (var ruta in rutas)
        {
            foreach (var metodo in new[] { HttpMethod.Get, HttpMethod.Post })
            {
                var respuesta = await navegador.SendAsync(new HttpRequestMessage(metodo, ruta));
                Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
                Assert.Contains("/admin/ingresar", respuesta.Headers.Location!.ToString());
            }
        }
    }

    [Fact]
    public async Task Con_la_clave_correcta_se_entra_y_al_salir_se_cierra()
    {
        var navegador = _tienda.Navegador();
        var respuesta = await IngresarAsync(navegador, TiendaDePrueba.Clave, "?volver=%2Fadmin%2Fpedidos");
        Assert.Equal("/admin/pedidos", respuesta.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.OK, (await navegador.GetAsync("/admin/pedidos")).StatusCode);

        await EnviarAsync(navegador, "/admin", "/admin/ingresar?handler=Salir", []);
        Assert.Equal(HttpStatusCode.Redirect, (await navegador.GetAsync("/admin/pedidos")).StatusCode);
    }

    [Fact]
    public async Task No_redirige_a_otros_sitios_despues_de_ingresar()
    {
        var respuesta = await IngresarAsync(_tienda.Navegador(), TiendaDePrueba.Clave, "?volver=https%3A%2F%2Fmalo.example");
        Assert.Equal("/admin", respuesta.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Cinco_intentos_fallidos_bloquean_aunque_despues_la_clave_sea_correcta()
    {
        var navegador = _tienda.Navegador();
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await IngresarAsync(navegador, "clave incorrecta")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await IngresarAsync(navegador, TiendaDePrueba.Clave)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await navegador.GetAsync("/admin")).StatusCode);
    }

    [Fact]
    public async Task Crear_con_foto_se_ve_en_la_tienda_y_ocultar_lo_saca()
    {
        var navegador = _tienda.Navegador();
        await IngresarAsync(navegador, TiendaDePrueba.Clave);

        var campos = Producto("Vela de prueba", "12.500,50");
        var foto = FotosServiceTests.Imagen(300, 200, SKEncodedImageFormat.Png);
        var creado = await EnviarAsync(navegador, "/admin/producto", "/admin/producto", campos, foto);
        Assert.Equal(HttpStatusCode.Redirect, creado.StatusCode);

        var producto = await _tienda.ConBaseAsync(db => db.Productos.AsNoTracking().SingleAsync(p => p.Nombre == "Vela de prueba"));
        Assert.Equal(12500.50m, producto.Precio);
        var imagen = await navegador.GetAsync(producto.ImagenUrl);
        Assert.Equal("image/jpeg", imagen.Content.Headers.ContentType!.MediaType);
        Assert.Equal(HttpStatusCode.OK, (await navegador.GetAsync($"/producto/{producto.Slug}")).StatusCode);

        campos["Datos.Activo"] = "false";
        campos["StockVisto"] = "5";
        var editado = await EnviarAsync(navegador, $"/admin/producto/{producto.Id}", $"/admin/producto/{producto.Id}", campos);
        Assert.Equal(HttpStatusCode.Redirect, editado.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await navegador.GetAsync($"/producto/{producto.Slug}")).StatusCode);
    }

    [Theory]
    [InlineData("12500.50", false, "con coma para los centavos")]
    [InlineData("100", true, "foto JPG, PNG o WebP")]
    public async Task Un_precio_ambiguo_o_un_archivo_falso_no_se_guardan(string precio, bool archivoFalso, string mensaje)
    {
        var navegador = _tienda.Navegador();
        await IngresarAsync(navegador, TiendaDePrueba.Clave);

        var respuesta = await EnviarAsync(navegador, "/admin/producto", "/admin/producto",
            Producto("No guardar", precio), archivoFalso ? "<script>"u8.ToArray() : null);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains(mensaje, WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
        Assert.False(await _tienda.ConBaseAsync(db => db.Productos.AnyAsync(p => p.Nombre == "No guardar")));
    }

    [Fact]
    public async Task Solo_un_pedido_pagado_se_puede_entregar()
    {
        var navegador = _tienda.Navegador();
        await IngresarAsync(navegador, TiendaDePrueba.Clave);
        var pendiente = await PedidoAsync(EstadoPedido.Pendiente);
        var pagado = await PedidoAsync(EstadoPedido.Pagado);

        foreach (var id in new[] { pendiente, pagado })
        {
            await EnviarAsync(navegador, $"/admin/pedido/{id}", $"/admin/pedido/{id}?handler=Entrega",
                new() { ["entregado"] = "true", ["Estado"] = "Pagado" });
        }

        var pedidos = await _tienda.ConBaseAsync(db => db.Pedidos.AsNoTracking().ToDictionaryAsync(p => p.Id));
        Assert.Null(pedidos[pendiente].EntregadoUtc);
        Assert.Equal(EstadoPedido.Pendiente, pedidos[pendiente].Estado);
        Assert.NotNull(pedidos[pagado].EntregadoUtc);

        var filtrado = await navegador.GetStringAsync("/admin/pedidos?filtro=Pendiente");
        Assert.Contains($"/admin/pedido/{pendiente}\"", filtrado);
        Assert.DoesNotContain($"/admin/pedido/{pagado}\"", filtrado);
    }

    private static Dictionary<string, string> Producto(string nombre, string precio) => new()
    {
        ["Datos.Nombre"] = nombre,
        ["Datos.Descripcion"] = "Descripción",
        ["Datos.Precio"] = precio,
        ["Datos.Stock"] = "5",
        ["Datos.CategoriaId"] = "1",
        ["Datos.Activo"] = "true",
        ["Datos.Destacado"] = "false"
    };

    private Task<int> PedidoAsync(EstadoPedido estado) => _tienda.ConBaseAsync(async db =>
    {
        var pedido = new Pedido
        {
            Codigo = Guid.NewGuid().ToString("N"), CreadoUtc = DateTime.UtcNow, Estado = estado,
            Nombre = "Ana", Email = "ana@example.com", Telefono = "1155550000", Total = 100m
        };
        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync();
        return pedido.Id;
    });

    internal static Task<HttpResponseMessage> IngresarAsync(HttpClient navegador, string clave, string consulta = "") =>
        EnviarAsync(navegador, "/admin/ingresar" + consulta, "/admin/ingresar" + consulta,
            new() { ["Email"] = TiendaDePrueba.Email, ["Clave"] = clave });

    // Abre la página, toma el token antifalsificación y envía el formulario, como un navegador.
    internal static async Task<HttpResponseMessage> EnviarAsync(
        HttpClient navegador, string pagina, string destino, Dictionary<string, string> campos, byte[]? foto = null)
    {
        var html = await navegador.GetStringAsync(pagina);
        var token = Regex.Match(html, "__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)").Groups[1].Value;

        var formulario = new MultipartFormDataContent { { new StringContent(token), "__RequestVerificationToken" } };
        foreach (var (nombre, valor) in campos) formulario.Add(new StringContent(valor), nombre);
        if (foto is not null)
        {
            var archivo = new ByteArrayContent(foto);
            archivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            formulario.Add(archivo, "Foto", "..\\..\\foto.jpg");
        }
        return await navegador.PostAsync(destino, formulario);
    }
}
