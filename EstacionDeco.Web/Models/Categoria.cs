using System.ComponentModel.DataAnnotations;

namespace EstacionDeco.Web.Models;

// Cada propiedad de esta clase es una columna de la tabla Categorias.
public class Categoria
{
    public int Id { get; set; }

    [MaxLength(60)]
    public required string Nombre { get; set; }

    // Texto legible para la URL: /catalogo/velas
    [MaxLength(80)]
    public required string Slug { get; set; }

    // Posición en el menú (1 aparece primero).
    public int Orden { get; set; }

    // Relación: una categoría tiene muchos productos.
    public List<Producto> Productos { get; set; } = [];
}
