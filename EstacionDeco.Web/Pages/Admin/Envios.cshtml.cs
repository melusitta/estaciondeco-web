using EstacionDeco.Web.Data;
using EstacionDeco.Web.Envios;
using EstacionDeco.Web.Models;
using EstacionDeco.Web.Panel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Pages.Admin;

public class EnviosModel(TiendaContext db, ICotizador cotizador) : PageModel
{
    // Es texto porque el formato argentino se interpreta en Precio.TryLeer. Vacío = sin envío gratis.
    [BindProperty]
    public string? GratisDesde { get; set; }

    public ICotizador Cotizador => cotizador;
    public List<Producto> SinMedidas { get; private set; } = [];

    public async Task OnGetAsync()
    {
        await CargarAsync();
        var monto = await db.AjustesEnvio.Select(a => a.GratisDesde).FirstOrDefaultAsync();
        GratisDesde = monto is null ? null : Precio.Escribir(monto.Value);
    }

    public async Task<IActionResult> OnPostAsync()
    {
        decimal? monto = null;
        if (!string.IsNullOrWhiteSpace(GratisDesde))
        {
            if (!Precio.TryLeer(GratisDesde, out var leido))
            {
                ModelState.AddModelError(nameof(GratisDesde), "Escribilo como 50.000, o dejalo vacío para no ofrecerlo.");
                await CargarAsync();
                return Page();
            }
            monto = leido;
        }

        var ajustes = await db.AjustesEnvio.FirstOrDefaultAsync();
        if (ajustes is null) db.AjustesEnvio.Add(ajustes = new AjustesEnvio());
        ajustes.GratisDesde = monto;
        await db.SaveChangesAsync();

        TempData["Mensaje"] = monto is null ? "El envío gratis quedó apagado." : $"Envío gratis desde {monto.Value.ToString("C")}.";
        return RedirectToPage("/Admin/Envios");
    }

    private async Task CargarAsync() =>
        SinMedidas = await db.Productos.AsNoTracking()
            .Where(p => p.Activo && (p.PesoGramos == null || p.LargoCm == null || p.AnchoCm == null || p.AltoCm == null))
            .OrderBy(p => p.Nombre)
            .ToListAsync();
}
