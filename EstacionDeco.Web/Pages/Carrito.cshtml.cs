using EstacionDeco.Web.Carrito;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace EstacionDeco.Web.Pages;

public class CarritoModel(CarritoService carrito) : PageModel
{
    public DetalleCarrito Detalle { get; private set; } = null!;

    [TempData]
    public string? Mensaje { get; set; }

    [TempData]
    public bool MensajeOk { get; set; }

    public async Task OnGetAsync() => Detalle = await carrito.ObtenerAsync();

    // Cada botón llama a su método: asp-page-handler="Cantidad" ejecuta OnPostCantidadAsync.
    public async Task<IActionResult> OnPostCantidadAsync(int productoId, int cantidad)
    {
        var resultado = await carrito.CambiarCantidadAsync(productoId, cantidad);
        return Volver(resultado.Ok, resultado.Mensaje);
    }

    public IActionResult OnPostQuitar(int productoId)
    {
        carrito.Quitar(productoId);
        return Volver(true, "Producto quitado.");
    }

    public IActionResult OnPostVaciar()
    {
        carrito.Vaciar();
        return Volver(true, "Vaciaste el carrito.");
    }

    private RedirectToPageResult Volver(bool ok, string mensaje)
    {
        MensajeOk = ok;
        Mensaje = mensaje;
        return RedirectToPage("/Carrito", pageHandler: "");
    }
}
