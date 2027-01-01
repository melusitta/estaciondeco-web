using System.ComponentModel.DataAnnotations;
using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using EstacionDeco.Web.Panel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Pages.Admin;

// La misma página sirve para crear (/admin/producto) y para editar (/admin/producto/5).
public class ProductoModel(TiendaContext db, ProductosAdminService productos, FotosService fotos) : PageModel
{
    public class Formulario
    {
        [Required(ErrorMessage = "Escribí el nombre.")]
        [StringLength(120, ErrorMessage = "Usá hasta 120 caracteres.")]
        public string Nombre { get; set; } = "";

        [Required(ErrorMessage = "Escribí una descripción.")]
        [StringLength(2000, ErrorMessage = "Usá hasta 2000 caracteres.")]
        public string Descripcion { get; set; } = "";

        // Es texto porque el formato argentino se interpreta en Precio.TryLeer.
        [Required(ErrorMessage = "Escribí el precio.")]
        public string Precio { get; set; } = "";

        [Required(ErrorMessage = "Escribí el stock.")]
        [Range(0, 99999, ErrorMessage = "El stock va de 0 a 99999.")]
        public int? Stock { get; set; }

        [Required(ErrorMessage = "Elegí una categoría.")]
        public int? CategoriaId { get; set; }

        [Range(1, 25000, ErrorMessage = "El peso va de 1 a 25000 gramos.")]
        public int? PesoGramos { get; set; }

        [Range(1, 150, ErrorMessage = "El largo va de 1 a 150 cm.")]
        public int? LargoCm { get; set; }

        [Range(1, 150, ErrorMessage = "El ancho va de 1 a 150 cm.")]
        public int? AnchoCm { get; set; }

        [Range(1, 150, ErrorMessage = "El alto va de 1 a 150 cm.")]
        public int? AltoCm { get; set; }

        public bool Activo { get; set; } = true;
        public bool Destacado { get; set; }
    }

    [BindProperty]
    public Formulario Datos { get; set; } = new();

    // El stock que había al abrir la página, para detectar ventas en el medio.
    [BindProperty]
    public int StockVisto { get; set; }

    [BindProperty]
    public IFormFile? Foto { get; set; }

    public int? Id { get; private set; }
    public string? ImagenActual { get; private set; }
    public string? SlugActual { get; private set; }
    public List<Categoria> Categorias { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int? id)
    {
        if (!await PrepararAsync(id)) return NotFound();
        if (id is null) return Page();

        var producto = await db.Productos.AsNoTracking().SingleAsync(p => p.Id == id);
        StockVisto = producto.Stock;
        Datos = new Formulario
        {
            Nombre = producto.Nombre,
            Descripcion = producto.Descripcion,
            Precio = Precio.Escribir(producto.Precio),
            Stock = producto.Stock,
            CategoriaId = producto.CategoriaId,
            PesoGramos = producto.PesoGramos,
            LargoCm = producto.LargoCm,
            AnchoCm = producto.AnchoCm,
            AltoCm = producto.AltoCm,
            Activo = producto.Activo,
            Destacado = producto.Destacado
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int? id)
    {
        if (!await PrepararAsync(id)) return NotFound();

        if (!Precio.TryLeer(Datos.Precio, out var precio) && !string.IsNullOrWhiteSpace(Datos.Precio))
        {
            ModelState.AddModelError("Datos.Precio", "Escribilo como 12.500 o 12.500,50, con coma para los centavos.");
        }
        if (Datos.CategoriaId is not null && Categorias.All(c => c.Id != Datos.CategoriaId))
        {
            ModelState.AddModelError("Datos.CategoriaId", "Esa categoría ya no existe.");
        }

        // Las cuatro medidas van juntas: con una sola no se puede cotizar.
        int?[] medidas = [Datos.PesoGramos, Datos.LargoCm, Datos.AnchoCm, Datos.AltoCm];
        var cargadas = medidas.Count(m => m is not null);
        if (cargadas is > 0 and < 4)
        {
            ModelState.AddModelError("Datos.PesoGramos", "Completá el peso y las tres medidas, o dejá los cuatro vacíos.");
        }
        if (!ModelState.IsValid) return MostrarErrores();

        string? imagenNueva = null;
        if (Foto is { Length: > 0 })
        {
            try
            {
                imagenNueva = await fotos.GuardarAsync(Foto);
            }
            catch (FotoInvalidaException ex)
            {
                ModelState.AddModelError(nameof(Foto), ex.Message);
                return MostrarErrores();
            }
        }

        var datos = new DatosProducto(Datos.Nombre.Trim(), Datos.Descripcion.Trim(), precio,
            Datos.Stock!.Value, Datos.CategoriaId!.Value, Datos.Activo, Datos.Destacado,
            cargadas == 4 ? new Medidas(medidas[0]!.Value, medidas[1]!.Value, medidas[2]!.Value, medidas[3]!.Value) : null);

        var guardado = false;
        try
        {
            if (id is null)
            {
                await productos.CrearAsync(datos, imagenNueva);
                guardado = true;
            }
            else
            {
                var (resultado, stockActual, fotoAnterior) =
                    await productos.EditarAsync(id.Value, datos, StockVisto, imagenNueva);
                if (resultado == ResultadoEdicion.NoExiste) return NotFound();
                if (resultado == ResultadoEdicion.StockCambio)
                {
                    ModelState.AddModelError("Datos.Stock",
                        $"Mientras editabas, el stock cambió de {StockVisto} a {stockActual}. Revisá el número y guardá de nuevo.");
                    StockVisto = stockActual;
                    ModelState.Remove(nameof(StockVisto)); // para que el campo oculto tome el valor nuevo
                    return MostrarErrores();
                }

                guardado = true;
                fotos.Eliminar(fotoAnterior);
            }
        }
        finally
        {
            // Si no se guardó el producto, la foto nueva quedaría suelta en la carpeta.
            if (!guardado) fotos.Eliminar(imagenNueva);
        }

        TempData["Mensaje"] = $"Se guardó \"{datos.Nombre}\".";
        return RedirectToPage("/Admin/Productos");
    }

    private PageResult MostrarErrores()
    {
        // Por seguridad, el navegador no conserva el archivo elegido al volver a mostrar la página.
        if (Foto is not null && ModelState[nameof(Foto)]?.Errors.Count is null or 0)
        {
            ModelState.AddModelError(nameof(Foto), "Volvé a elegir la foto antes de guardar.");
        }
        return Page();
    }

    // Carga lo que la página necesita siempre. Devuelve false si el producto no existe.
    private async Task<bool> PrepararAsync(int? id)
    {
        Id = id;
        Categorias = await db.Categorias.AsNoTracking().OrderBy(c => c.Orden).ToListAsync();
        if (id is null) return true;

        var actual = await db.Productos.Where(p => p.Id == id)
            .Select(p => new { p.ImagenUrl, p.Slug, p.Activo })
            .FirstOrDefaultAsync();
        ImagenActual = actual?.ImagenUrl;
        SlugActual = actual?.Activo == true ? actual.Slug : null;
        return actual is not null;
    }
}
