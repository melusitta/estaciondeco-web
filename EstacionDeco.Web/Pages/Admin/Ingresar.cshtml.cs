using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace EstacionDeco.Web.Pages.Admin;

public class IngresarModel(SignInManager<IdentityUser> ingreso, ILogger<IngresarModel> logger) : PageModel
{
    [BindProperty]
    [Required(ErrorMessage = "Escribí el email.")]
    public string Email { get; set; } = "";

    [BindProperty]
    [Required(ErrorMessage = "Escribí la contraseña.")]
    public string Clave { get; set; } = "";

    [BindProperty]
    public bool Recordar { get; set; }

    // La página del panel que se quiso abrir antes de ingresar.
    [BindProperty(SupportsGet = true)]
    public string? Volver { get; set; }

    public IActionResult OnGet() =>
        User.Identity?.IsAuthenticated == true ? RedirectToPage("/Admin/Index") : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var resultado = await ingreso.PasswordSignInAsync(Email.Trim(), Clave, Recordar, lockoutOnFailure: true);
        if (resultado.Succeeded)
        {
            // Solo direcciones de esta tienda: evita que un enlace tramposo mande a otro sitio.
            return Url.IsLocalUrl(Volver) ? LocalRedirect(Volver) : RedirectToPage("/Admin/Index");
        }

        if (resultado.IsLockedOut) logger.LogWarning("Cuenta del panel bloqueada por intentos fallidos.");

        // El mismo mensaje en todos los casos: no revela si el email existe ni si está bloqueado.
        ModelState.AddModelError("", "No pudimos ingresar. Revisá el email y la contraseña. " +
            "Después de 5 intentos fallidos hay que esperar 10 minutos.");
        return Page();
    }

    public async Task<IActionResult> OnPostSalirAsync()
    {
        await ingreso.SignOutAsync();
        return RedirectToPage("/Admin/Ingresar", pageHandler: "");
    }
}
