using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Pages;

public class CatalogoModel(TiendaContext db) : PageModel
{
    public List<Categoria> Categorias { get; private set; } = [];
    public List<Producto> Productos { get; private set; } = [];
    public Categoria? CategoriaActual { get; private set; }

    // "slug" llega desde la URL: en /catalogo/velas vale "velas"; en /catalogo es null.
    public async Task<IActionResult> OnGetAsync(string? slug)
    {
        Categorias = await db.Categorias
            .AsNoTracking()
            .OrderBy(c => c.Orden)
            .ToListAsync();

        // La consulta se arma por partes y recién se ejecuta en ToListAsync.
        var consulta = db.Productos.AsNoTracking().Where(p => p.Activo);

        if (slug is not null)
        {
            CategoriaActual = Categorias.FirstOrDefault(c => c.Slug == slug);
            if (CategoriaActual is null) return NotFound();

            consulta = consulta.Where(p => p.CategoriaId == CategoriaActual.Id);
        }

        Productos = await consulta.OrderBy(p => p.Nombre).ToListAsync();
        return Page();
    }
}
