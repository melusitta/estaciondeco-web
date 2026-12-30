using EstacionDeco.Web.Carrito;
using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Tests;

// Cada prueba usa una base SQLite nueva en memoria: no toca estaciondeco.db.
public sealed class CarritoServiceTests : IDisposable
{
    private const int Vela = 1;        // $ 12.500,00, stock 10
    private const int Sahumerio = 2;   // $ 3.850,50, stock 4
    private const int Agotado = 3;
    private const int Oculto = 4;

    private readonly SqliteConnection _conexion = new("Data Source=:memory:");
    private readonly TiendaContext _db;

    public CarritoServiceTests()
    {
        _conexion.Open();
        _db = new TiendaContext(new DbContextOptionsBuilder<TiendaContext>().UseSqlite(_conexion).Options);
        _db.Database.Migrate();

        var categoria = new Categoria { Nombre = "Prueba", Slug = "prueba" };
        _db.Productos.AddRange(
            Crear(Vela, "Vela", 12500m, 10, categoria),
            Crear(Sahumerio, "Sahumerio", 3850.50m, 4, categoria),
            Crear(Agotado, "Agotado", 100m, 0, categoria),
            Crear(Oculto, "Oculto", 100m, 5, categoria, activo: false));
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _db.Dispose();
        _conexion.Dispose();
    }

    [Fact]
    public async Task El_total_suma_precio_por_cantidad_con_centavos()
    {
        var (carrito, _) = Abrir("1-2.2-3");

        var detalle = await carrito.ObtenerAsync();

        Assert.Equal(36551.50m, detalle.Total); // 2 × 12.500 + 3 × 3.850,50
        Assert.Empty(detalle.Avisos);
    }

    [Fact]
    public async Task El_total_usa_el_precio_actual_de_la_base()
    {
        await _db.Productos.Where(p => p.Id == Vela)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Precio, 15000m));

        var (carrito, _) = Abrir("1-2");

        Assert.Equal(30000m, (await carrito.ObtenerAsync()).Total);
    }

    [Fact]
    public async Task Agregar_dos_veces_suma_en_la_misma_fila()
    {
        var (carrito, http) = Abrir();
        Assert.True((await carrito.AgregarAsync(Vela, 2)).Ok);

        // Un pedido nuevo que llega con la cookie que dejó el anterior.
        (carrito, _) = Abrir(CookieEnviada(http));
        Assert.True((await carrito.AgregarAsync(Vela, 3)).Ok);

        var linea = Assert.Single((await carrito.ObtenerAsync()).Lineas);
        Assert.Equal(5, linea.Cantidad);
        Assert.Equal(5, carrito.CantidadTotal);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(int.MaxValue)]
    public async Task Agregar_no_supera_el_stock(int cantidad)
    {
        var (carrito, http) = Abrir("2-1");

        var resultado = await carrito.AgregarAsync(Sahumerio, cantidad);

        Assert.False(resultado.Ok);
        Assert.Equal("2-4", CookieEnviada(http));
    }

    [Theory]
    [InlineData(Vela, 0)]
    [InlineData(Vela, -3)]
    [InlineData(Agotado, 1)]
    [InlineData(Oculto, 1)]
    [InlineData(999, 1)]
    public async Task No_agrega_cantidades_invalidas_ni_productos_no_disponibles(int id, int cantidad)
    {
        var (carrito, _) = Abrir();

        Assert.False((await carrito.AgregarAsync(id, cantidad)).Ok);
        Assert.Equal(0, carrito.CantidadTotal);
    }

    [Fact]
    public async Task Cambiar_la_cantidad_la_reemplaza_y_respeta_el_stock()
    {
        var (carrito, _) = Abrir("2-1");

        Assert.True((await carrito.CambiarCantidadAsync(Sahumerio, 3)).Ok);
        Assert.Equal(3, carrito.CantidadTotal);

        Assert.False((await carrito.CambiarCantidadAsync(Sahumerio, 50)).Ok);
        Assert.Equal(4, carrito.CantidadTotal);

        Assert.False((await carrito.CambiarCantidadAsync(Sahumerio, 0)).Ok);
        Assert.Equal(4, carrito.CantidadTotal);
    }

    [Fact]
    public async Task Quita_lo_no_disponible_ajusta_el_stock_y_avisa()
    {
        var (carrito, http) = Abrir("1-1.2-9.3-1.4-1.999-1");

        var detalle = await carrito.ObtenerAsync();

        Assert.Equal(4, detalle.Avisos.Count);
        Assert.Equal(12500m + 4 * 3850.50m, detalle.Total);
        Assert.Equal("1-1.2-4", CookieEnviada(http));
    }

    [Fact]
    public void Quitar_y_vaciar()
    {
        var (carrito, http) = Abrir("1-2.2-1");

        carrito.Quitar(Vela);
        Assert.Equal("2-1", CookieEnviada(http));

        carrito.Vaciar();
        Assert.Equal(0, carrito.CantidadTotal);
        Assert.Equal("", CookieEnviada(http));
    }

    [Fact]
    public async Task La_cookie_dura_14_dias_y_esta_protegida()
    {
        var (carrito, http) = Abrir();
        http.Request.Scheme = "https";

        await carrito.AgregarAsync(Vela, 1);

        var cookie = http.Response.Headers.SetCookie.ToString().ToLowerInvariant();
        Assert.Contains("max-age=1209600", cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=lax", cookie);
    }

    // Simula un pedido del navegador que llega con esa cookie.
    private (CarritoService Carrito, DefaultHttpContext Http) Abrir(string? cookie = null)
    {
        var http = new DefaultHttpContext();
        if (!string.IsNullOrEmpty(cookie))
        {
            http.Request.Headers.Cookie = $"{CookieCarrito.Nombre}={cookie}";
        }

        return (new CarritoService(_db, new HttpContextAccessor { HttpContext = http }), http);
    }

    // La última cookie que el servidor le manda al navegador.
    private static string CookieEnviada(HttpContext http)
    {
        var encabezado = http.Response.Headers.SetCookie.Last()!;
        return encabezado.Split(';')[0].Split('=', 2)[1];
    }

    private static Producto Crear(int id, string nombre, decimal precio, int stock, Categoria categoria, bool activo = true) =>
        new()
        {
            Id = id,
            Nombre = nombre,
            Slug = nombre.ToLowerInvariant(),
            Descripcion = nombre,
            Precio = precio,
            Stock = stock,
            Activo = activo,
            Categoria = categoria
        };
}
