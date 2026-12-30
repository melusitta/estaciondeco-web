using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Pages.Admin;

public class RetirosModel(TiendaContext db) : PageModel
{
    public List<PuntoRetiro> Puntos { get; private set; } = [];

    public async Task OnGetAsync() =>
        Puntos = await db.PuntosRetiro.AsNoTracking().OrderBy(p => p.Id).ToListAsync();
}
