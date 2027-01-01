using EstacionDeco.Web.Carrito;
using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using EstacionDeco.Web.Pagos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Pages;

// El comprador vuelve a esta página después de pagar.
public class PedidoModel(
    TiendaContext db,
    PedidoService pedidos,
    CarritoService carrito,
    ILogger<PedidoModel> logger) : PageModel
{
    public const string CookiePedido = "pedido";

    public Pedido Pedido { get; private set; } = null!;

    // El pago ya empezó y falta que se acredite (por ejemplo, efectivo en Rapipago).
    public bool EsperandoAcreditacion =>
        Pedido.Estado == EstadoPedido.Pendiente && Pedido.DetallePago is not (null or "created");

    public async Task<IActionResult> OnGetAsync(string codigo)
    {
        var pedido = await BuscarAsync(codigo);
        if (pedido is null) return NotFound();

        // La URL trae "status=approved", pero cualquiera puede escribir eso: se ignora.
        // Si el aviso todavía no llegó, le preguntamos directamente a Mercado Pago.
        if (pedido.Estado is EstadoPedido.Pendiente or EstadoPedido.Rechazado && pedido.OrdenMercadoPagoId is not null)
        {
            try
            {
                await pedidos.ActualizarAsync(pedido.OrdenMercadoPagoId);
                pedido = (await BuscarAsync(codigo))!;
            }
            catch (MercadoPagoException ex)
            {
                logger.LogWarning(ex, "No se pudo verificar el pedido {Id}; sigue pendiente.", pedido.Id);
            }
        }

        // Vacía el carrito solo si es el que originó este pedido.
        if (pedido.Estado == EstadoPedido.Pagado && Request.Cookies[CookiePedido] == pedido.Codigo)
        {
            carrito.Vaciar();
            Response.Cookies.Delete(CookiePedido);
        }

        Pedido = pedido;
        return Page();
    }

    private Task<Pedido?> BuscarAsync(string codigo) =>
        db.Pedidos.AsNoTracking().Include(p => p.Items).Include(p => p.Envio).FirstOrDefaultAsync(p => p.Codigo == codigo);
}
