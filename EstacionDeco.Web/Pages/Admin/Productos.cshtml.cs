using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Pages.Admin;

public class ProductosModel(TiendaContext db) : PageModel
{
    public List<Categoria> Categorias { get; private set; } = [];

    // Incluye los ocultos: es la diferencia con el catálogo público.
    public async Task OnGetAsync() =>
        Categorias = await db.Categorias
            .AsNoTracking()
            .Include(c => c.Productos.OrderBy(p => p.Nombre))
            .OrderBy(c => c.Orden)
            .ToListAsync();
}
