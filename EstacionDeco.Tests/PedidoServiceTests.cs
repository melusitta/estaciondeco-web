using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using EstacionDeco.Web.Carrito;
using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using EstacionDeco.Web.Pagos;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EstacionDeco.Tests;

// Usa un Mercado Pago simulado: ninguna prueba sale a internet.
public sealed class PedidoServiceTests : IDisposable
{
    private const string OrdenId = "ORDTST01ABC";

    private readonly SqliteConnection _conexion = new("Data Source=:memory:");
    private readonly TiendaContext _db;
    private readonly MercadoPagoSimulado _mp = new();
    private readonly PedidoService _servicio;

    public PedidoServiceTests()
    {
        _conexion.Open();
        _db = new TiendaContext(new DbContextOptionsBuilder<TiendaContext>().UseSqlite(_conexion).Options);
        _db.Database.Migrate();
        _db.Productos.Add(new Producto
        {
            Nombre = "Vela", Slug = "vela", Descripcion = "Vela", Precio = 12500.50m, Stock = 10,
            Categoria = new Categoria { Nombre = "Prueba", Slug = "prueba" }
        });
        _db.SaveChanges();
        _db.ChangeTracker.Clear();

        var opciones = Options.Create(new MercadoPagoOpciones
        {
            AccessToken = "token-de-prueba",
            UrlPublica = "https://tienda.example/"
        });
        var http = new HttpClient(_mp) { BaseAddress = new Uri("https://mp.example/") };
        _servicio = new PedidoService(_db,
            new MercadoPagoClient(http, opciones, NullLogger<MercadoPagoClient>.Instance),
            NullLogger<PedidoService>.Instance);
    }

    public void Dispose()
    {
        _db.Dispose();
        _conexion.Dispose();
    }

    [Fact]
    public async Task Crear_guarda_el_pedido_pendiente_y_envia_los_montos_del_servidor()
    {
        var cultura = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("es-AR"); // acá el decimal se escribe con coma
        try
        {
            var creado = await CrearPedidoAsync(cantidad: 2);

            var pedido = await LeerAsync();
            Assert.Equal(EstadoPedido.Pendiente, pedido.Estado);
            Assert.Equal(25001m, pedido.Total);
            Assert.Equal(OrdenId, pedido.OrdenMercadoPagoId);
            Assert.Equal(10, await StockAsync()); // todavía no se descuenta

            using var enviado = JsonDocument.Parse(_mp.UltimoCuerpo!);
            var raiz = enviado.RootElement;
            Assert.Equal("25001.00", raiz.GetProperty("total_amount").GetString());
            Assert.Equal("12500.50", raiz.GetProperty("items")[0].GetProperty("unit_price").GetString());
            Assert.Equal(creado.Codigo, raiz.GetProperty("external_reference").GetString());
            Assert.Equal($"https://tienda.example/pedido/{creado.Codigo}",
                raiz.GetProperty("config").GetProperty("online").GetProperty("success_url").GetString());
        }
        finally
        {
            CultureInfo.CurrentCulture = cultura;
        }
    }

    [Fact]
    public async Task El_envio_se_cobra_como_un_renglon_mas_y_los_renglones_suman_el_total()
    {
        var producto = await _db.Productos.AsNoTracking().SingleAsync();
        await _servicio.CrearAsync(new DetalleCarrito([new LineaCarrito(producto, 2)], []), "Ana", "ana@example.com", "1155550000",
            retiro: null, new PedidoEnvio { Servicio = "Clásico", Precio = 9300.25m, Estimado = "pronto", CodigoPostal = "5000" });

        using var enviado = JsonDocument.Parse(_mp.UltimoCuerpo!);
        var raiz = enviado.RootElement;
        var suma = raiz.GetProperty("items").EnumerateArray().Sum(i => i.GetProperty("quantity").GetInt32()
            * decimal.Parse(i.GetProperty("unit_price").GetString()!, CultureInfo.InvariantCulture));
        Assert.Equal("34301.25", raiz.GetProperty("total_amount").GetString());
        Assert.Equal(34301.25m, suma);
        Assert.Equal("Envío: Clásico", raiz.GetProperty("items")[1].GetProperty("title").GetString());

        // Pagar solo los productos no alcanza.
        _mp.Responder("processed", "accredited", "25001.00");
        await ActualizarAsync();
        Assert.Equal(EstadoPedido.Pendiente, (await LeerAsync()).Estado);
    }

    [Fact]
    public async Task Si_Mercado_Pago_falla_al_crear_el_pedido_queda_cancelado()
    {
        _mp.Codigo = HttpStatusCode.InternalServerError;

        await Assert.ThrowsAsync<MercadoPagoException>(() => CrearPedidoAsync(1));

        Assert.Equal(EstadoPedido.Cancelado, (await LeerAsync()).Estado);
    }

    [Fact]
    public async Task Un_pago_acreditado_marca_pagado_y_descuenta_stock_una_sola_vez()
    {
        await CrearPedidoAsync(3);
        _mp.Responder("processed", "accredited", "37501.50");

        // Mercado Pago puede mandar el mismo aviso varias veces.
        Assert.True(await ActualizarAsync());
        Assert.True(await ActualizarAsync());

        var pedido = await LeerAsync();
        Assert.Equal(EstadoPedido.Pagado, pedido.Estado);
        Assert.NotNull(pedido.PagadoUtc);
        Assert.Null(pedido.Revision);
        Assert.Equal(7, await StockAsync());
    }

    [Theory]
    [InlineData("created", "created", EstadoPedido.Pendiente)]
    [InlineData("processing", "in_process", EstadoPedido.Pendiente)]
    [InlineData("action_required", "waiting_payment", EstadoPedido.Pendiente)]
    [InlineData("processed", "otro_detalle", EstadoPedido.Pendiente)]
    [InlineData("failed", "rejected_by_issuer", EstadoPedido.Rechazado)]
    [InlineData("canceled", "canceled", EstadoPedido.Cancelado)]
    [InlineData("expired", "expired", EstadoPedido.Cancelado)]
    public async Task Ningun_otro_estado_marca_pagado(string estado, string detalle, EstadoPedido esperado)
    {
        await CrearPedidoAsync(1);
        _mp.Responder(estado, detalle, "12500.50");

        await ActualizarAsync();

        Assert.Equal(esperado, (await LeerAsync()).Estado);
        Assert.Equal(10, await StockAsync());
    }

    [Theory]
    [InlineData("1.00", "1.00", "ARS")]
    [InlineData("12500.50", "1.00", "ARS")]
    [InlineData("12500.50", "12500.50", "USD")]
    [InlineData("12500.50", null, "ARS")]
    public async Task Un_monto_o_moneda_distintos_no_marcan_pagado(string total, string? pagado, string moneda)
    {
        await CrearPedidoAsync(1);
        _mp.Responder("processed", "accredited", total, pagado, moneda);

        await ActualizarAsync();

        var pedido = await LeerAsync();
        Assert.Equal(EstadoPedido.Pendiente, pedido.Estado);
        Assert.NotNull(pedido.Revision);
        Assert.Equal(10, await StockAsync());
    }

    [Fact]
    public async Task Una_orden_distinta_de_la_original_no_paga_el_pedido()
    {
        await CrearPedidoAsync(1);
        _mp.Responder("processed", "accredited", "12500.50");
        _mp.OrdenId = "ORDTST01OTRA";

        await ActualizarAsync();

        Assert.Equal(EstadoPedido.Pendiente, (await LeerAsync()).Estado);
    }

    [Fact]
    public async Task Un_rechazo_puede_terminar_en_pago_pero_un_aviso_viejo_no_lo_deshace()
    {
        await CrearPedidoAsync(1);
        foreach (var (estado, detalle) in new[] { ("failed", "high_risk"), ("processed", "accredited"), ("failed", "high_risk") })
        {
            _mp.Responder(estado, detalle, "12500.50");
            await ActualizarAsync();
        }

        Assert.Equal(EstadoPedido.Pagado, (await LeerAsync()).Estado);
    }

    [Fact]
    public async Task Un_reembolso_posterior_cambia_el_estado_y_pide_revision()
    {
        await CrearPedidoAsync(1);
        _mp.Responder("processed", "accredited", "12500.50");
        await ActualizarAsync();
        _mp.Responder("refunded", "refunded", "12500.50");
        await ActualizarAsync();

        var pedido = await LeerAsync();
        Assert.Equal(EstadoPedido.Reembolsado, pedido.Estado);
        Assert.NotNull(pedido.Revision);
    }

    [Fact]
    public async Task Pagado_sin_stock_suficiente_queda_pagado_y_pide_revision()
    {
        await CrearPedidoAsync(3);
        await _db.Productos.ExecuteUpdateAsync(s => s.SetProperty(p => p.Stock, 1));
        _mp.Responder("processed", "accredited", "37501.50");

        await ActualizarAsync();

        var pedido = await LeerAsync();
        Assert.Equal(EstadoPedido.Pagado, pedido.Estado);
        Assert.Contains("Falta stock", pedido.Revision);
        Assert.Equal(0, await StockAsync());
    }

    [Fact]
    public async Task Una_orden_inexistente_o_ajena_se_ignora()
    {
        await CrearPedidoAsync(1);

        _mp.Codigo = HttpStatusCode.NotFound;
        Assert.False(await ActualizarAsync());

        _mp.Codigo = HttpStatusCode.OK;
        _mp.Responder("processed", "accredited", "12500.50");
        _mp.Referencia = "de-otra-aplicacion";
        Assert.False(await ActualizarAsync());

        Assert.Equal(EstadoPedido.Pendiente, (await LeerAsync()).Estado);
    }

    [Fact]
    public async Task Si_no_se_puede_consultar_el_pedido_no_cambia()
    {
        await CrearPedidoAsync(1);
        _mp.Codigo = HttpStatusCode.InternalServerError;

        await Assert.ThrowsAsync<MercadoPagoException>(ActualizarAsync);

        Assert.Equal(EstadoPedido.Pendiente, (await LeerAsync()).Estado);
    }

    private async Task<Pedido> CrearPedidoAsync(int cantidad)
    {
        var producto = await _db.Productos.AsNoTracking().SingleAsync();
        var carrito = new DetalleCarrito([new LineaCarrito(producto, cantidad)], []);
        return await _servicio.CrearAsync(carrito, "Ana Prueba", "ana@example.com", "1155550000",
            new PuntoRetiro { Nombre = "Plaza", Direccion = "Centro", Horario = "Sábados" });
    }

    // Olvida lo que quedó en memoria, como si fuera un pedido web nuevo.
    private Task<bool> ActualizarAsync()
    {
        _db.ChangeTracker.Clear();
        return _servicio.ActualizarAsync(OrdenId);
    }

    private Task<Pedido> LeerAsync() => _db.Pedidos.AsNoTracking().SingleAsync();

    private Task<int> StockAsync() => _db.Productos.AsNoTracking().Select(p => p.Stock).SingleAsync();

    private sealed class MercadoPagoSimulado : HttpMessageHandler
    {
        private object _orden = new { };
        private (string Estado, string Detalle, string Total, string? Pagado, string Moneda) _datos;

        public HttpStatusCode Codigo { get; set; } = HttpStatusCode.OK;
        public string OrdenId { get; set; } = PedidoServiceTests.OrdenId;
        public string? Referencia { get; set; }
        public string? UltimoCuerpo { get; private set; }

        public void Responder(string estado, string detalle, string total) =>
            Responder(estado, detalle, total, total, "ARS");

        public void Responder(string estado, string detalle, string total, string? pagado, string moneda) =>
            _datos = (estado, detalle, total, pagado, moneda);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken token)
        {
            Assert.Equal("Bearer token-de-prueba", pedido.Headers.Authorization!.ToString());

            if (pedido.Method == HttpMethod.Post)
            {
                Assert.Single(pedido.Headers.GetValues("X-Idempotency-Key"));
                UltimoCuerpo = await pedido.Content!.ReadAsStringAsync(token);
                using var json = JsonDocument.Parse(UltimoCuerpo);
                Referencia = json.RootElement.GetProperty("external_reference").GetString();
                _orden = new { id = OrdenId, checkout_url = "https://mp.example/pagar" };
            }
            else
            {
                _orden = new
                {
                    id = OrdenId,
                    status = _datos.Estado,
                    status_detail = _datos.Detalle,
                    external_reference = Referencia,
                    total_amount = _datos.Total,
                    total_paid_amount = _datos.Pagado,
                    currency = _datos.Moneda
                };
            }

            return new HttpResponseMessage(Codigo)
            {
                Content = new StringContent(JsonSerializer.Serialize(_orden), Encoding.UTF8, "application/json")
            };
        }
    }
}
