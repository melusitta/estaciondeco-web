using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace EstacionDeco.Web.Pages.Admin;

public class ClaveModel(UserManager<IdentityUser> usuarios, SignInManager<IdentityUser> ingreso) : PageModel
{
    [BindProperty]
    [Required(ErrorMessage = "Escribí la contraseña actual.")]
    public string Actual { get; set; } = "";

    [BindProperty]
    [Required(ErrorMessage = "Escribí la contraseña nueva.")]
    public string Nueva { get; set; } = "";

    [BindProperty]
    [Compare(nameof(Nueva), ErrorMessage = "Las dos contraseñas nuevas no coinciden.")]
    public string Repetida { get; set; } = "";

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var usuario = await usuarios.GetUserAsync(User);
        if (usuario is null) return Challenge();

        var resultado = await usuarios.ChangePasswordAsync(usuario, Actual, Nueva);
        if (!resultado.Succeeded)
        {
            foreach (var error in resultado.Errors) ModelState.AddModelError("", error.Description);
            return Page();
        }

        await ingreso.RefreshSignInAsync(usuario); // mantiene abierta esta sesión
        TempData["Mensaje"] = "Contraseña cambiada.";
        return RedirectToPage("/Admin/Index");
    }
}
