using System.ComponentModel.DataAnnotations;
using EstacionDeco.Web.Carrito;
using EstacionDeco.Web.Envios;
using EstacionDeco.Web.Models;
using EstacionDeco.Web.Pagos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace EstacionDeco.Web.Pages;

public class FinalizarCompraModel(
    CarritoService carrito,
    EntregaService entregas,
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

    // Los largos de piso y departamento son los que acepta el correo.
    public class DatosDireccion
    {
        [Display(Name = "Calle")]
        [Required(ErrorMessage = "Escribí la calle.")]
        [StringLength(100, ErrorMessage = "Usá hasta 100 caracteres.")]
        public string Calle { get; set; } = "";

        [Display(Name = "Número")]
        [Required(ErrorMessage = "Escribí el número.")]
        [StringLength(10, ErrorMessage = "Usá hasta 10 caracteres.")]
        public string Numero { get; set; } = "";

        [Display(Name = "Piso (opcional)")]
        [StringLength(3, ErrorMessage = "Usá hasta 3 caracteres.")]
        public string? Piso { get; set; }

        [Display(Name = "Depto. (opcional)")]
        [StringLength(3, ErrorMessage = "Usá hasta 3 caracteres.")]
        public string? Departamento { get; set; }

        [Display(Name = "Localidad")]
        [Required(ErrorMessage = "Escribí la localidad.")]
        [StringLength(80, ErrorMessage = "Usá hasta 80 caracteres.")]
        public string Localidad { get; set; } = "";

        [Display(Name = "Provincia")]
        [Required(ErrorMessage = "Elegí la provincia.")]
        public string Provincia { get; set; } = "";
    }

    public DetalleCarrito Detalle { get; private set; } = null!;
    public Entregas Entregas { get; private set; } = null!;
    public OpcionEntrega Entrega { get; private set; } = null!;

    // [BindProperty] completa estos datos con lo que llega del formulario.
    [BindProperty]
    public DatosComprador Datos { get; set; } = new();

    // Con el nombre explícito, los errores siempre quedan bajo "Direccion", aunque no llegue ningún campo.
    [BindProperty(Name = nameof(Direccion))]
    public DatosDireccion Direccion { get; set; } = new();

    [BindProperty]
    public string? SucursalCodigo { get; set; }

    // La entrega que el comprador tenía en pantalla, por si la cambió en otra pestaña.
    [BindProperty]
    public string? EntregaVista { get; set; }

    // El total que el comprador tenía en pantalla. No se usa para cobrar:
    // solo para avisarle si cambió un precio mientras completaba sus datos.
    [BindProperty]
    public long CentavosVistos { get; set; }

    public decimal Total => Detalle.Total + Entrega.Precio;
    public long CentavosActuales => (long)Math.Round(Total * 100m);
    public string EntregaActual => Entrega.Tipo == TipoEntrega.Retiro ? Entrega.Id : $"{Entregas.CodigoPostal}.{Entrega.Id}";

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CargarAsync()) return VolverAlCarrito();

        if (Entregas.SucursalesDe(Entrega) is [var unica]) SucursalCodigo = unica.Codigo; // no hay nada que elegir
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CargarAsync()) return VolverAlCarrito();

        var sucursal = Entregas.SucursalesDe(Entrega).FirstOrDefault(s => s.Codigo == SucursalCodigo);
        if (Entrega.Tipo == TipoEntrega.Sucursal && sucursal is null)
        {
            ModelState.AddModelError(nameof(SucursalCodigo), "Elegí una sucursal.");
        }

        // La dirección se valida solo si va a domicilio, y ahí siempre, aunque el formulario llegue sin esos campos.
        ModelState.ClearValidationState(nameof(Direccion));
        if (Entrega.Tipo == TipoEntrega.Domicilio)
        {
            TryValidateModel(Direccion, nameof(Direccion));
            if (Direccion.Provincia is { Length: > 0 } provincia && !Provincias.Todas.ContainsKey(provincia))
            {
                ModelState.AddModelError("Direccion.Provincia", "Elegí la provincia.");
            }
        }
        else
        {
            foreach (var campo in ModelState.Keys.Where(k => k.StartsWith("Direccion")).ToList()) ModelState.Remove(campo);
        }

        if (EntregaVista != EntregaActual)
        {
            ModelState.AddModelError("", "Cambió la forma de entrega. Revisala antes de continuar.");
        }
        else if (CentavosVistos != CentavosActuales)
        {
            ModelState.AddModelError("", "El total cambió. Revisalo antes de continuar.");
        }
        if (!mercadoPago.Configurado)
        {
            logger.LogError("Falta MercadoPago:AccessToken en user-secrets.");
            ModelState.AddModelError("", "Los pagos no están disponibles en este momento.");
        }
        if (!ModelState.IsValid) return Mostrar();

        try
        {
            var pedido = await pedidos.CrearAsync(
                Detalle, Datos.Nombre.Trim(), Datos.Email.Trim(), Datos.Telefono.Trim(),
                Entrega.Retiro, CrearEnvio(sucursal));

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

    // Devuelve false si antes hay que pasar por el carrito.
    private async Task<bool> CargarAsync()
    {
        Detalle = await carrito.ObtenerAsync();
        if (Detalle.Lineas.Count == 0 || Detalle.Avisos.Count > 0) return false;

        // La opción se busca entre las que existen ahora, con su precio actual.
        Entregas = await entregas.ObtenerAsync(Detalle);
        if (Entregas.Elegida is null) return false;

        Entrega = Entregas.Elegida;
        return true;
    }

    // Devuelve null si se retira en persona.
    private PedidoEnvio? CrearEnvio(Sucursal? sucursal)
    {
        if (Entrega.Cotizacion is not { } cotizacion) return null;

        var envio = new PedidoEnvio
        {
            Tipo = Entrega.Tipo,
            Servicio = cotizacion.Servicio,
            Precio = Entrega.Precio,
            Costo = cotizacion.Precio,
            EsDePrueba = Entregas.EsDePrueba,
            Estimado = Entrega.Detalle,
            CodigoPostal = Entregas.CodigoPostal!,
            PesoGramos = Entregas.Paquete!.PesoGramos,
            LargoCm = Entregas.Paquete.LargoCm,
            AnchoCm = Entregas.Paquete.AnchoCm,
            AltoCm = Entregas.Paquete.AltoCm
        };
        if (Entrega.Tipo == TipoEntrega.Domicilio)
        {
            envio.Calle = Direccion.Calle.Trim();
            envio.Numero = Direccion.Numero.Trim();
            envio.Piso = Direccion.Piso?.Trim();
            envio.Departamento = Direccion.Departamento?.Trim();
            envio.Localidad = Direccion.Localidad.Trim();
            envio.Provincia = Direccion.Provincia;
        }
        else
        {
            envio.SucursalCodigo = sucursal!.Codigo;
            envio.SucursalNombre = sucursal.Nombre;
            envio.SucursalDireccion = sucursal.Direccion;
        }
        return envio;
    }

    private RedirectToPageResult VolverAlCarrito()
    {
        if (Detalle.Lineas.Count > 0 && Detalle.Avisos.Count == 0)
        {
            TempData["ErrorEntrega"] = "Elegí cómo querés recibir tu compra.";
            return RedirectToPage("/Carrito", pageHandler: "", routeValues: null, fragment: "entrega");
        }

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
        // Sin esto, el formulario volvería a mostrar los valores viejos en los campos ocultos.
        ModelState.SetModelValue(nameof(EntregaVista), EntregaActual, EntregaActual);
        ModelState.SetModelValue(nameof(CentavosVistos), CentavosActuales, CentavosActuales.ToString());
        return Page();
    }
}
