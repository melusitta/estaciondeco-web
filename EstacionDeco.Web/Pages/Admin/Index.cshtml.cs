using EstacionDeco.Web.Data;
using EstacionDeco.Web.Envios;
using EstacionDeco.Web.Models;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Pages.Admin;

public class IndexModel(TiendaContext db, ICotizador cotizador) : PageModel
{
    public int ParaRevisar { get; private set; }
    public int ParaEntregar { get; private set; }
    public int SinStock { get; private set; }
    public bool FaltaRetiro { get; private set; }

    public async Task OnGetAsync()
    {
        ParaRevisar = await db.Pedidos.CountAsync(p => p.Revision != null && !p.RevisionResuelta);
        ParaEntregar = await db.Pedidos.CountAsync(p => p.Estado == EstadoPedido.Pagado && p.EntregadoUtc == null);
        SinStock = await db.Productos.CountAsync(p => p.Activo && p.Stock == 0);
        FaltaRetiro = !cotizador.Disponible && !await db.PuntosRetiro.AnyAsync(p => p.Activo);
    }
}
