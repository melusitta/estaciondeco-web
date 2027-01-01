using EstacionDeco.Web.Carrito;
using EstacionDeco.Web.Envios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace EstacionDeco.Web.Pages;

public class CarritoModel(CarritoService carrito, EntregaService entregas) : PageModel
{
    public DetalleCarrito Detalle { get; private set; } = null!;
    public Entregas Entregas { get; private set; } = null!;

    [TempData]
    public string? Mensaje { get; set; }

    [TempData]
    public bool MensajeOk { get; set; }

    // Se muestra al lado de las opciones de entrega.
    [TempData]
    public string? ErrorEntrega { get; set; }

    public decimal Total => Detalle.Total + (Entregas.Elegida?.Precio ?? 0m);

    // Cuánto falta comprar para el envío gratis; 0 si ya lo tiene, null si no se ofrece.
    public decimal? FaltaParaGratis =>
        Entregas.SePuedeEnviar && Entregas.GratisDesde is { } desde ? Math.Max(0m, desde - Detalle.Total) : null;

    public async Task OnGetAsync() => await CargarAsync();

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

    public IActionResult OnPostCodigoPostal(string? codigoPostal)
    {
        if (CodigoPostal.Leer(codigoPostal) is { } valido) entregas.GuardarCodigoPostal(valido);
        else ErrorEntrega = "Revisá el código postal: son cuatro números, por ejemplo 5000.";

        return VolverAEntrega();
    }

    // entrega.js lo llama al tocar una opción, para recordarla aunque después cambie una cantidad.
    public async Task<IActionResult> OnPostElegirAsync(string? entrega) =>
        await GuardarElegidaAsync(entrega) ? new NoContentResult() : BadRequest();

    public async Task<IActionResult> OnPostContinuarAsync(string? entrega)
    {
        if (await GuardarElegidaAsync(entrega)) return RedirectToPage("/FinalizarCompra");

        ErrorEntrega = "Elegí cómo querés recibir tu compra.";
        return VolverAEntrega();
    }

    private async Task<bool> GuardarElegidaAsync(string? id)
    {
        await CargarAsync();
        if (Entregas.Opciones.All(o => o.Id != id)) return false;

        entregas.GuardarElegida(id!);
        return true;
    }

    private async Task CargarAsync()
    {
        Detalle = await carrito.ObtenerAsync();
        Entregas = await entregas.ObtenerAsync(Detalle);
    }

    private RedirectToPageResult Volver(bool ok, string mensaje)
    {
        MensajeOk = ok;
        Mensaje = mensaje;
        return RedirectToPage("/Carrito", pageHandler: "");
    }

    private RedirectToPageResult VolverAEntrega() =>
        RedirectToPage("/Carrito", pageHandler: "", routeValues: null, fragment: "entrega");
}
