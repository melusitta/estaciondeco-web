using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using EstacionDeco.Web.Panel;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Tests;

public sealed class ProductosAdminServiceTests : IDisposable
{
    private readonly SqliteConnection _conexion = new("Data Source=:memory:");
    private readonly TiendaContext _db;
    private readonly ProductosAdminService _servicio;

    public ProductosAdminServiceTests()
    {
        _conexion.Open();
        _db = new TiendaContext(new DbContextOptionsBuilder<TiendaContext>().UseSqlite(_conexion).Options);
        _db.Database.Migrate();
        _db.Categorias.AddRange(
            new Categoria { Id = 1, Nombre = "Velas", Slug = "velas", Orden = 1 },
            new Categoria { Id = 2, Nombre = "Deco", Slug = "deco", Orden = 2 });
        _db.SaveChanges();
        _servicio = new ProductosAdminService(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
        _conexion.Dispose();
    }

    private static DatosProducto Datos(int stock = 10, string nombre = "Vela") =>
        new(nombre, "Descripción", 1500m, stock, 1, true, false);

    [Fact]
    public async Task Dos_productos_con_el_mismo_nombre_tienen_direcciones_distintas()
    {
        Assert.Equal("vela", (await _servicio.CrearAsync(Datos(), null)).Slug);
        Assert.Equal("vela-2", (await _servicio.CrearAsync(Datos(), null)).Slug);
    }

    [Fact]
    public async Task Cambiar_el_nombre_no_rompe_los_enlaces()
    {
        var id = (await _servicio.CrearAsync(Datos(), null)).Id;
        await _servicio.EditarAsync(id, Datos(nombre: "Vela grande"), 10, null);

        var producto = await LeerAsync(id);
        Assert.Equal(("Vela grande", "vela"), (producto.Nombre, producto.Slug));
    }

    [Fact]
    public async Task Una_venta_en_el_medio_no_se_pisa_si_no_se_toco_el_stock()
    {
        var id = (await _servicio.CrearAsync(Datos(stock: 10), null)).Id;
        await VenderAsync(id, quedan: 7);

        var (resultado, _, _) = await _servicio.EditarAsync(id, Datos(stock: 10, nombre: "Otro"), stockVisto: 10, null);

        Assert.Equal(ResultadoEdicion.Guardado, resultado);
        Assert.Equal((7, "Otro"), ((await LeerAsync(id)).Stock, (await LeerAsync(id)).Nombre));
    }

    [Fact]
    public async Task Una_venta_en_el_medio_avisa_si_se_cambio_el_stock()
    {
        var id = (await _servicio.CrearAsync(Datos(stock: 10), null)).Id;
        await VenderAsync(id, quedan: 7);

        var (resultado, actual, _) = await _servicio.EditarAsync(id, Datos(stock: 20, nombre: "Otro"), stockVisto: 10, null);

        Assert.Equal((ResultadoEdicion.StockCambio, 7), (resultado, actual));
        Assert.Equal("Vela", (await LeerAsync(id)).Nombre); // no guardó nada a medias
    }

    [Fact]
    public async Task Categorias_no_se_repiten_y_se_pueden_ordenar()
    {
        Assert.NotNull(await _servicio.GuardarCategoriaAsync(null, "VELAS"));
        Assert.Null(await _servicio.GuardarCategoriaAsync(null, "Regalería"));
        Assert.Null(await _servicio.GuardarCategoriaAsync(1, "Velas de soja"));

        await _servicio.MoverCategoriaAsync(1, subir: true);  // ya es la primera: no cambia
        await _servicio.MoverCategoriaAsync(1, subir: false);

        var categorias = await _db.Categorias.AsNoTracking().OrderBy(c => c.Orden).ToListAsync();
        Assert.Equal(["Deco", "Velas de soja", "Regalería"], categorias.Select(c => c.Nombre));
        Assert.Equal(["deco", "velas", "regaleria"], categorias.Select(c => c.Slug));
    }

    private async Task VenderAsync(int id, int quedan)
    {
        await _db.Productos.Where(p => p.Id == id).ExecuteUpdateAsync(s => s.SetProperty(p => p.Stock, quedan));
        _db.ChangeTracker.Clear();
    }

    private Task<Producto> LeerAsync(int id) => _db.Productos.AsNoTracking().SingleAsync(p => p.Id == id);
}
