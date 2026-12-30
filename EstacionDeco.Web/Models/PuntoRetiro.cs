using System.ComponentModel.DataAnnotations;

namespace EstacionDeco.Web.Models;

// Un lugar público donde se entrega en persona, como la estación o el puesto de la plaza.
public class PuntoRetiro
{
    public int Id { get; set; }

    [MaxLength(80)]
    public required string Nombre { get; set; }

    [MaxLength(200)]
    public required string Direccion { get; set; }

    [MaxLength(200)]
    public required string Horario { get; set; }

    // Si es false, no se puede elegir en la tienda.
    public bool Activo { get; set; }
}
