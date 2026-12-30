using System.ComponentModel.DataAnnotations;
using EstacionDeco.Web.Carrito;
using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using EstacionDeco.Web.Pagos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Pages;

public class FinalizarCompraModel(
    TiendaContext db,
    CarritoService carrito,
    PedidoService pedidos,
    MercadoPagoClient mercadoPago,
    ILogger<FinalizarCompraModel> logger) : PageModel
{
    public class DatosComprador
    {
        [Display(Name = "Nombre y apellido")]
        [Required(ErrorMessage = "Escribí tu nombre y apellido.")]
        [StringLength(100, ErrorMessage = "Usá hasta 100 caracteres.")]
        public string Nombre { get; set; } = "";

        [Display(Name = "Email")]
        [Required(ErrorMessage = "Escribí tu email.")]
        [EmailAddress(ErrorMessage = "Revisá el email.")]
        [StringLength(128, ErrorMessage = "Usá hasta 128 caracteres.")]
        public string Email { get; set; } = "";

        [Display(Name = "Teléfono")]
        [Required(ErrorMessage = "Escribí un teléfono de contacto.")]
        [StringLength(30, MinimumLength = 6, ErrorMessage = "Revisá el teléfono.")]
        public string Telefono { get; set; } = "";
    }

    public DetalleCarrito Detalle { get; private set; } = null!;
    public List<PuntoRetiro> Retiros { get; private set; } = [];

    // [BindProperty] completa estos datos con lo que llega del formulario.
    [BindProperty]
    public DatosComprador Datos { get; set; } = new();

    [BindProperty]
    public int? RetiroId { get; set; }

    // El total que el comprador tenía en pantalla. No se usa para cobrar:
    // solo para avisarle si cambió un precio mientras completaba sus datos.
    [BindProperty]
    public long CentavosVistos { get; set; }

    public long CentavosActuales => (long)Math.Round(Detalle.Total * 100m);

    public async Task<IActionResult> OnGetAsync()
    {
        await CargarAsync();
        if (HayQueRevisarCarrito()) return VolverAlCarrito();

        if (Retiros.Count == 1) RetiroId = Retiros[0].Id; // no hay nada que elegir
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await CargarAsync();
        if (HayQueRevisarCarrito()) return VolverAlCarrito();

        // Se busca entre los visibles: un id inventado o de un lugar oculto no sirve.
        var retiro = Retiros.FirstOrDefault(r => r.Id == RetiroId);
        if (retiro is null)
        {
            ModelState.AddModelError(nameof(RetiroId), RetiroId is null
                ? "Elegí dónde retirar."
                : "Ese lugar ya no está disponible. Elegí otro.");
        }

        if (CentavosVistos != CentavosActuales)
        {
            ModelState.AddModelError("", "El total cambió. Revisalo antes de continuar.");
        }
        if (!mercadoPago.Configurado)
        {
            logger.LogError("Falta MercadoPago:AccessToken en user-secrets.");
            ModelState.AddModelError("", "Los pagos no están disponibles en este momento.");
        }
        if (!ModelState.IsValid || retiro is null) return Mostrar();

        try
        {
            var pedido = await pedidos.CrearAsync(
                Detalle, Datos.Nombre.Trim(), Datos.Email.Trim(), Datos.Telefono.Trim(), retiro);

            // Recuerda qué pedido salió de este carrito, para vaciarlo cuando se confirme el pago.
            Response.Cookies.Append(PedidoModel.CookiePedido, pedido.Codigo, new CookieOptions
            {
                MaxAge = TimeSpan.FromDays(14),
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                IsEssential = true
            });

            return Redirect(pedido.CheckoutUrl!);
        }
        catch (MercadoPagoException ex)
        {
            logger.LogError(ex, "No se pudo iniciar el pago.");
            ModelState.AddModelError("", "No pudimos conectar con Mercado Pago. No se te cobró nada: probá de nuevo en unos minutos.");
            return Mostrar();
        }
    }

    private async Task CargarAsync()
    {
        Detalle = await carrito.ObtenerAsync();
        Retiros = await db.PuntosRetiro.AsNoTracking().Where(p => p.Activo).OrderBy(p => p.Id).ToListAsync();
    }

    private bool HayQueRevisarCarrito() => Detalle.Lineas.Count == 0 || Detalle.Avisos.Count > 0;

    private RedirectToPageResult VolverAlCarrito()
    {
        // La página del carrito lee estos mismos nombres con [TempData].
        if (Detalle.Avisos.Count > 0)
        {
            TempData["Mensaje"] = string.Join(" ", Detalle.Avisos);
            TempData["MensajeOk"] = false;
        }
        return RedirectToPage("/Carrito");
    }

    private PageResult Mostrar()
    {
        // Sin esto, el formulario volvería a mostrar el total viejo en el campo oculto.
        ModelState.SetModelValue(nameof(CentavosVistos), CentavosActuales, CentavosActuales.ToString());
        return Page();
    }
}
