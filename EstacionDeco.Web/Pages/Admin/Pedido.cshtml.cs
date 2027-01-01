using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using EstacionDeco.Web.Pagos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Pages.Admin;

// Acá no hay forma de marcar un pedido como pagado: eso solo lo hace PedidoService,
// después de consultar a Mercado Pago.
public class PedidoModel(TiendaContext db, PedidoService pedidos, ILogger<PedidoModel> logger) : PageModel
{
    public Pedido Pedido { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var pedido = await db.Pedidos.AsNoTracking().Include(p => p.Items).Include(p => p.Envio).FirstOrDefaultAsync(p => p.Id == id);
        if (pedido is null) return NotFound();

        Pedido = pedido;
        return Page();
    }

    // Cada acción actualiza solo su columna, para no pisar un aviso de pago que llegue al mismo tiempo.
    public async Task<IActionResult> OnPostEntregaAsync(int id, bool entregado)
    {
        DateTime? fecha = entregado ? DateTime.UtcNow : null;
        var cambios = await db.Pedidos
            .Where(p => p.Id == id && (!entregado || p.Estado == EstadoPedido.Pagado))
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.EntregadoUtc, fecha));

        return cambios == 0
            ? Volver(id, "Solo se puede entregar un pedido pagado.", ok: false)
            : Volver(id, entregado ? "Marcado como entregado." : "Marcado como no entregado.");
    }

    public async Task<IActionResult> OnPostListoAsync(int id, bool listo)
    {
        DateTime? fecha = listo ? DateTime.UtcNow : null;
        var cambios = await db.Pedidos
            .Where(p => p.Id == id && p.Estado == EstadoPedido.Pagado && p.EntregadoUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.ListoUtc, fecha));

        return cambios == 0
            ? Volver(id, "Solo se puede preparar un pedido pagado y sin entregar.", ok: false)
            : Volver(id, listo ? "Listo. Acordate de avisarle a quien compró." : "Se deshizo el cambio.");
    }

    public async Task<IActionResult> OnPostRevisadoAsync(int id)
    {
        await db.Pedidos.Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.RevisionResuelta, true));
        return Volver(id, "Marcado como resuelto.");
    }

    public async Task<IActionResult> OnPostNotaAsync(int id, string? nota)
    {
        nota = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim();
        if (nota?.Length > 1000) return Volver(id, "La nota puede tener hasta 1000 caracteres.", ok: false);

        await db.Pedidos.Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.NotaInterna, nota));
        return Volver(id, "Nota guardada.");
    }

    // Por si se perdió un aviso: vuelve a preguntar cómo está el pago.
    public async Task<IActionResult> OnPostConsultarAsync(int id)
    {
        var orden = await db.Pedidos.Where(p => p.Id == id).Select(p => p.OrdenMercadoPagoId).FirstOrDefaultAsync();
        if (orden is null) return Volver(id, "Este pedido no llegó a tener una orden en Mercado Pago.", ok: false);

        try
        {
            return await pedidos.ActualizarAsync(orden)
                ? Volver(id, "Estado actualizado con Mercado Pago.")
                : Volver(id, "Mercado Pago no encontró esta orden.", ok: false);
        }
        catch (MercadoPagoException ex)
        {
            logger.LogWarning(ex, "No se pudo consultar el pedido {Id}.", id);
            return Volver(id, "No pudimos conectar con Mercado Pago. Probá de nuevo en unos minutos.", ok: false);
        }
    }

    private RedirectToPageResult Volver(int id, string mensaje, bool ok = true)
    {
        TempData["Mensaje"] = mensaje;
        TempData["MensajeOk"] = ok;
        return RedirectToPage("/Admin/Pedido", pageHandler: "", new { id });
    }
}
