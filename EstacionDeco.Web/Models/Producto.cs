using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EstacionDeco.Web.Models;

public record Medidas(int PesoGramos, int LargoCm, int AnchoCm, int AltoCm);

public class Producto
{
    public int Id { get; set; }

    [MaxLength(120)]
    public required string Nombre { get; set; }

    // Texto legible para la URL: /producto/vela-de-soja-vainilla
    [MaxLength(140)]
    public required string Slug { get; set; }

    [MaxLength(2000)]
    public required string Descripcion { get; set; }

    // En pesos. TiendaContext lo guarda en la base como centavos enteros.
    public decimal Precio { get; set; }

    public int Stock { get; set; }

    // Ruta dentro de wwwroot, por ejemplo "/img/productos/vela.svg".
    [MaxLength(300)]
    public string? ImagenUrl { get; set; }

    // false = oculto en la tienda, sin borrarlo de la base.
    public bool Activo { get; set; } = true;

    // true = aparece en la página de inicio.
    public bool Destacado { get; set; }

    // Con el producto ya embalado. Sin estos datos no se puede cotizar el envío.
    public int? PesoGramos { get; set; }
    public int? LargoCm { get; set; }
    public int? AnchoCm { get; set; }
    public int? AltoCm { get; set; }

    // Las cuatro juntas, o null si falta alguna.
    [NotMapped]
    public Medidas? Medidas
    {
        get => PesoGramos is { } peso && LargoCm is { } largo && AnchoCm is { } ancho && AltoCm is { } alto
            ? new Medidas(peso, largo, ancho, alto)
            : null;
        set => (PesoGramos, LargoCm, AnchoCm, AltoCm) = (value?.PesoGramos, value?.LargoCm, value?.AnchoCm, value?.AltoCm);
    }

    // Clave foránea: a qué categoría pertenece.
    public int CategoriaId { get; set; }
    public Categoria Categoria { get; set; } = null!;

    // Se calcula en C#; como no tiene "set", EF no crea una columna.
    public bool HayStock => Stock > 0;
}
