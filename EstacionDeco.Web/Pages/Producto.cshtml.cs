using EstacionDeco.Web.Carrito;
using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Pages;

public class ProductoModel(TiendaContext db, CarritoService carrito) : PageModel
{
    public Producto Producto { get; private set; } = null!;

    // TempData guarda un dato hasta la página siguiente: sobrevive a la redirección y después se borra.
    [TempData]
    public string? Mensaje { get; set; }

    [TempData]
    public bool MensajeOk { get; set; }

    public async Task<IActionResult> OnGetAsync(string slug)
    {
        var producto = await BuscarAsync(slug);

        // Un producto oculto responde igual que uno que no existe.
        if (producto is null) return NotFound();

        Producto = producto;
        return Page();
    }

    // Se ejecuta al enviar el formulario "Agregar al carrito".
    public async Task<IActionResult> OnPostAsync(string slug, int cantidad)
    {
        var producto = await BuscarAsync(slug);
        if (producto is null) return NotFound();

        var resultado = await carrito.AgregarAsync(producto.Id, cantidad);
        Mensaje = resultado.Mensaje;
        MensajeOk = resultado.Ok;

        // Redirigir evita que F5 vuelva a enviar el formulario y agregue otra vez.
        return RedirectToPage(new { slug });
    }

    // Include trae también la categoría, para mostrarla en la página.
    private Task<Producto?> BuscarAsync(string slug) =>
        db.Productos
            .AsNoTracking()
            .Include(p => p.Categoria)
            .FirstOrDefaultAsync(p => p.Slug == slug && p.Activo);
}
