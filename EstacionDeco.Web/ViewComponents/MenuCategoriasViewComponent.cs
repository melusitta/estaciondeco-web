using EstacionDeco.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.ViewComponents;

// Un "View Component" es un pedazo de página con su propia consulta.
// El menú aparece en todas las páginas, así evitamos repetir esta consulta en cada una.
public class MenuCategoriasViewComponent(TiendaContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var categorias = await db.Categorias
            .AsNoTracking()
            .OrderBy(c => c.Orden)
            .ToListAsync();

        return View(categorias);
    }
}
