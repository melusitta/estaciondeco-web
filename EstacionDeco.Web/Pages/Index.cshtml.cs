using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Pages;

// ASP.NET crea el TiendaContext y lo pasa solo: se llama "inyección de dependencias".
public class IndexModel(TiendaContext db) : PageModel
{
    public List<Categoria> Categorias { get; private set; } = [];
    public List<Producto> Destacados { get; private set; } = [];

    // Se ejecuta cuando alguien abre la página.
    public async Task OnGetAsync()
    {
        // AsNoTracking: solo vamos a mostrar los datos, no a modificarlos.
        Categorias = await db.Categorias
            .AsNoTracking()
            .OrderBy(c => c.Orden)
            .ToListAsync();

        Destacados = await db.Productos
            .AsNoTracking()
            .Where(p => p.Activo && p.Destacado)
            .OrderBy(p => p.Nombre)
            .Take(8)
            .ToListAsync();
    }
}
