using System.Globalization;
using System.Text.RegularExpressions;

namespace EstacionDeco.Web.Envios;

public static partial class CodigoPostal
{
    // Acepta 1865 y también el formato largo, B1865ABC.
    [GeneratedRegex(@"^[A-Z]?([1-9][0-9]{3})([A-Z]{3})?$", RegexOptions.CultureInvariant)]
    private static partial Regex Formato();

    // Devuelve los cuatro números, o null si no es un código postal.
    public static string? Leer(string? texto)
    {
        var partes = Formato().Match((texto ?? "").Trim().ToUpperInvariant());
        return partes.Success ? partes.Groups[1].Value : null;
    }
}

public static class Provincias
{
    // Las letras que usa Correo Argentino.
    public static readonly IReadOnlyDictionary<string, string> Todas = new Dictionary<string, string>
    {
        ["B"] = "Buenos Aires", ["C"] = "Ciudad de Buenos Aires", ["K"] = "Catamarca", ["H"] = "Chaco",
        ["U"] = "Chubut", ["X"] = "Córdoba", ["W"] = "Corrientes", ["E"] = "Entre Ríos", ["P"] = "Formosa",
        ["Y"] = "Jujuy", ["L"] = "La Pampa", ["F"] = "La Rioja", ["M"] = "Mendoza", ["N"] = "Misiones",
        ["Q"] = "Neuquén", ["R"] = "Río Negro", ["A"] = "Salta", ["J"] = "San Juan", ["D"] = "San Luis",
        ["Z"] = "Santa Cruz", ["S"] = "Santa Fe", ["G"] = "Santiago del Estero", ["V"] = "Tierra del Fuego",
        ["T"] = "Tucumán"
    };

    public static string Nombre(string? letra) => letra is not null && Todas.TryGetValue(letra, out var nombre) ? nombre : "";
}

public static class DiasHabiles
{
    private static readonly CultureInfo Argentina = CultureInfo.GetCultureInfo("es-AR");

    // Saltea sábados y domingos. No conoce los feriados: por eso la fecha se muestra como estimada.
    public static DateOnly Sumar(DateOnly desde, int dias)
    {
        var fecha = desde;
        while (dias > 0)
        {
            fecha = fecha.AddDays(1);
            if (fecha.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) dias--;
        }
        return fecha;
    }

    // "entre el martes 05/01 y el viernes 08/01"
    public static string Rango(DateOnly hoy, int minimo, int maximo) =>
        $"entre el {Texto(Sumar(hoy, minimo))} y el {Texto(Sumar(hoy, maximo))}";

    private static string Texto(DateOnly fecha) => fecha.ToString("dddd dd/MM", Argentina);
}
