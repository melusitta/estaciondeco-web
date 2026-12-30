using System.ComponentModel.DataAnnotations;
using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace EstacionDeco.Web.Pages.Admin;

public class RetiroModel(TiendaContext db) : PageModel
{
    public class DatosRetiro
    {
        [Required(ErrorMessage = "Escribí un nombre.")]
        [StringLength(80, ErrorMessage = "Usá hasta 80 caracteres.")]
        public string Nombre { get; set; } = "";

        [Required(ErrorMessage = "Escribí dónde queda.")]
        [StringLength(200, ErrorMessage = "Usá hasta 200 caracteres.")]
        public string Direccion { get; set; } = "";

        [Required(ErrorMessage = "Escribí los días y horarios.")]
        [StringLength(200, ErrorMessage = "Usá hasta 200 caracteres.")]
        public string Horario { get; set; } = "";

        public bool Activo { get; set; } = true;
    }

    // Sin id crea un lugar; con id edita el que ya existe.
    [BindProperty(SupportsGet = true)]
    public int? Id { get; set; }

    [BindProperty]
    public DatosRetiro Datos { get; set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        if (Id is null) return Page();

        var punto = await db.PuntosRetiro.FindAsync(Id);
        if (punto is null) return NotFound();

        Datos = new DatosRetiro
        {
            Nombre = punto.Nombre, Direccion = punto.Direccion, Horario = punto.Horario, Activo = punto.Activo
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var (nombre, direccion, horario) = (Datos.Nombre.Trim(), Datos.Direccion.Trim(), Datos.Horario.Trim());
        if (Id is null)
        {
            db.PuntosRetiro.Add(new PuntoRetiro
            {
                Nombre = nombre, Direccion = direccion, Horario = horario, Activo = Datos.Activo
            });
        }
        else
        {
            var punto = await db.PuntosRetiro.FindAsync(Id);
            if (punto is null) return NotFound();
            (punto.Nombre, punto.Direccion, punto.Horario, punto.Activo) = (nombre, direccion, horario, Datos.Activo);
        }
        await db.SaveChangesAsync();

        TempData["Mensaje"] = $"Se guardó \"{nombre}\".";
        TempData["MensajeOk"] = true;
        return RedirectToPage("/Admin/Retiros");
    }
}
