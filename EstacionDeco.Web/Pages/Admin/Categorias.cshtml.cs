using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using EstacionDeco.Web.Panel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Pages.Admin;

public class CategoriasModel(TiendaContext db, ProductosAdminService productos) : PageModel
{
    public List<Categoria> Categorias { get; private set; } = [];

    public async Task OnGetAsync() =>
        Categorias = await db.Categorias.AsNoTracking().OrderBy(c => c.Orden).ToListAsync();

    // Sin id crea una categoría; con id le cambia el nombre.
    public async Task<IActionResult> OnPostGuardarAsync(int? id, string? nombre)
    {
        nombre = nombre?.Trim() ?? "";
        var error = nombre.Length is 0 or > 60
            ? "El nombre tiene que tener entre 1 y 60 caracteres."
            : await productos.GuardarCategoriaAsync(id, nombre);

        TempData["Mensaje"] = error ?? $"Se guardó \"{nombre}\".";
        TempData["MensajeOk"] = error is null;
        return RedirectToPage("/Admin/Categorias", pageHandler: "");
    }

    public async Task<IActionResult> OnPostMoverAsync(int id, bool subir)
    {
        await productos.MoverCategoriaAsync(id, subir);
        return RedirectToPage("/Admin/Categorias", pageHandler: "");
    }
}
