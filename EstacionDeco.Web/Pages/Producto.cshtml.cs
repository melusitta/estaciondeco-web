using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Pages;

public class ProductoModel(TiendaContext db) : PageModel
{
    public Producto Producto { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(string slug)
    {
        // Include trae también la categoría, para mostrarla en la página.
        var producto = await db.Productos
            .AsNoTracking()
            .Include(p => p.Categoria)
            .FirstOrDefaultAsync(p => p.Slug == slug && p.Activo);

        // Un producto oculto responde igual que uno que no existe.
        if (producto is null) return NotFound();

        Producto = producto;
        return Page();
    }
}
