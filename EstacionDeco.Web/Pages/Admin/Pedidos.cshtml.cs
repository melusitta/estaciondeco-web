using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Pages.Admin;

public class PedidosModel(TiendaContext db) : PageModel
{
    private const int PorPagina = 30;

    // Lo que va en la URL y lo que se lee en el botón.
    public static readonly (string? Valor, string Texto)[] Filtros =
    [
        (null, "Todos"),
        ("entregar", "Para entregar"),
        ("revisar", "Para revisar"),
        ("Pagado", "Pagados"),
        ("Pendiente", "Pendientes"),
        ("Rechazado", "Rechazados"),
        ("Cancelado", "Cancelados"),
        ("Reembolsado", "Reembolsados"),
        ("EnDisputa", "En disputa")
    ];

    [BindProperty(SupportsGet = true)]
    public string? Filtro { get; set; }

    [BindProperty(SupportsGet = true)]
    public int Pagina { get; set; } = 1;

    public List<Pedido> Pedidos { get; private set; } = [];
    public bool HayMas { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (Filtros.All(f => f.Valor != Filtro)) return NotFound();
        Pagina = Math.Clamp(Pagina, 1, 100_000);

        var consulta = db.Pedidos.AsNoTracking().Include(p => p.Items).Include(p => p.Envio).AsQueryable();
        if (Filtro == "entregar")
        {
            consulta = consulta.Where(p => p.Estado == EstadoPedido.Pagado && p.EntregadoUtc == null);
        }
        else if (Filtro == "revisar")
        {
            consulta = consulta.Where(p => p.Revision != null && !p.RevisionResuelta);
        }
        else if (Filtro is not null)
        {
            var estado = Enum.Parse<EstadoPedido>(Filtro);
            consulta = consulta.Where(p => p.Estado == estado);
        }

        // Pide uno de más, solo para saber si hay otra página.
        Pedidos = await consulta
            .OrderByDescending(p => p.Id)
            .Skip((Pagina - 1) * PorPagina)
            .Take(PorPagina + 1)
            .ToListAsync();
        HayMas = Pedidos.Count > PorPagina;
        if (HayMas) Pedidos.RemoveAt(PorPagina);
        return Page();
    }
}
