using EstacionDeco.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Data;

// Productos ficticios para probar la tienda. Solo se cargan en desarrollo.
public static class DatosDeEjemplo
{
    public static async Task CargarAsync(TiendaContext db)
    {
        // Quedan ocultos hasta que se completen desde el panel.
        if (!await db.PuntosRetiro.AnyAsync())
        {
            db.PuntosRetiro.AddRange(
                new PuntoRetiro { Nombre = "Estación de tren", Direccion = "", Horario = "Día y hora a coordinar" },
                new PuntoRetiro { Nombre = "Puesto en la plaza", Direccion = "", Horario = "Sábados y domingos" });
            await db.SaveChangesAsync();
        }
        // Si ya hay categorías, no toca nada.
        if (await db.Categorias.AnyAsync()) return;

        var velas = new Categoria { Nombre = "Velas", Slug = "velas", Orden = 1 };
        var sahumerios = new Categoria { Nombre = "Sahumerios", Slug = "sahumerios", Orden = 2 };
        var perfuminas = new Categoria { Nombre = "Perfuminas", Slug = "perfuminas", Orden = 3 };
        var deco = new Categoria { Nombre = "Deco", Slug = "deco", Orden = 4 };

        db.Productos.AddRange(
            new Producto
            {
                Nombre = "Vela de soja vainilla",
                Slug = "vela-de-soja-vainilla",
                Descripcion = "Vela aromática de cera de soja en vaso de vidrio, con aroma a vainilla.",
                Precio = 12500m, Stock = 10, Destacado = true,
                ImagenUrl = "/img/productos/vela.svg", Categoria = velas
            },
            new Producto
            {
                Nombre = "Vela de soja lavanda",
                Slug = "vela-de-soja-lavanda",
                Descripcion = "Vela aromática de cera de soja en vaso de vidrio, con aroma a lavanda.",
                Precio = 12500m, Stock = 0,
                ImagenUrl = "/img/productos/vela.svg", Categoria = velas
            },
            new Producto
            {
                Nombre = "Sahumerios de sándalo",
                Slug = "sahumerios-de-sandalo",
                Descripcion = "Paquete de sahumerios con aroma a sándalo.",
                Precio = 3200m, Stock = 25, Destacado = true,
                ImagenUrl = "/img/productos/sahumerio.svg", Categoria = sahumerios
            },
            new Producto
            {
                Nombre = "Sahumerios de palo santo",
                Slug = "sahumerios-de-palo-santo",
                Descripcion = "Paquete de sahumerios con aroma a palo santo.",
                Precio = 3850.50m, Stock = 18,
                ImagenUrl = "/img/productos/sahumerio.svg", Categoria = sahumerios
            },
            new Producto
            {
                Nombre = "Perfumina textil algodón",
                Slug = "perfumina-textil-algodon",
                Descripcion = "Perfumina para telas y ambientes, con aroma a algodón.",
                Precio = 7900m, Stock = 12, Destacado = true,
                ImagenUrl = "/img/productos/perfumina.svg", Categoria = perfuminas
            },
            new Producto
            {
                Nombre = "Perfumina textil cítricos",
                Slug = "perfumina-textil-citricos",
                Descripcion = "Perfumina para telas y ambientes, con aroma cítrico.",
                Precio = 7900m, Stock = 8,
                ImagenUrl = "/img/productos/perfumina.svg", Categoria = perfuminas
            },
            new Producto
            {
                Nombre = "Florero de cerámica",
                Slug = "florero-de-ceramica",
                Descripcion = "Florero de cerámica de líneas simples, para flores secas o frescas.",
                Precio = 18900m, Stock = 4, Destacado = true,
                ImagenUrl = "/img/productos/florero.svg", Categoria = deco
            },
            new Producto
            {
                // Está inactivo a propósito, para comprobar que no se vea en la tienda.
                Nombre = "Bandeja de madera",
                Slug = "bandeja-de-madera",
                Descripcion = "Bandeja decorativa de madera.",
                Precio = 21500m, Stock = 3, Activo = false,
                ImagenUrl = "/img/productos/florero.svg", Categoria = deco
            });

        // Recién acá se escriben los cambios en la base.
        await db.SaveChangesAsync();
    }
}
