using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace EstacionDeco.Web.Panel;

public static partial class Precio
{
    public const decimal Maximo = 99_999_999m;

    private static readonly CultureInfo Argentina = CultureInfo.GetCultureInfo("es-AR");

    // Acepta 12500 / 12.500 / 12500,5 / 12.500,50 / $ 12.500
    // Rechaza 12500.50 o 12.50: no se sabe si el punto separa miles o centavos.
    [GeneratedRegex(@"^(\d{1,3}(\.\d{3})+|\d+)(,\d{1,2})?$", RegexOptions.CultureInvariant)]
    private static partial Regex Formato();

    public static bool TryLeer(string? texto, out decimal precio)
    {
        precio = 0;
        var limpio = (texto ?? "").Trim().TrimStart('$').Trim();
        return Formato().IsMatch(limpio)
            && decimal.TryParse(limpio.Replace(".", "").Replace(',', '.'),
                NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out precio)
            && precio is > 0 and <= Maximo;
    }

    public static string Escribir(decimal precio) => precio.ToString("#,##0.00", Argentina);
}

public static class Slug
{
    // "Vela de soja: Ñandú" → "vela-de-soja-nandu"
    public static string Crear(string nombre, string siVacio)
    {
        var slug = new StringBuilder();

        // FormD separa cada letra de su tilde, y así la tilde se puede descartar.
        foreach (var c in nombre.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(c)) slug.Append(c);
            else if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            else if (slug.Length > 0 && slug[^1] != '-') slug.Append('-');
        }

        var texto = slug.ToString().Trim('-');
        return texto.Length == 0 ? siVacio : texto;
    }

    // Si ya está en uso, prueba con -2, -3...
    public static async Task<string> UnicoAsync(string slug, Func<string, Task<bool>> existe)
    {
        var candidato = slug;
        for (var n = 2; await existe(candidato); n++) candidato = $"{slug}-{n}";
        return candidato;
    }
}

public static class Hora
{
    private static readonly TimeZoneInfo Zona = TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires");

    // Qué día es en Argentina, aunque el servidor esté en otro país.
    public static DateOnly Hoy() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zona));

    // La base guarda la hora universal (UTC); en pantalla va la de Argentina.
    public static string Argentina(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zona)
            .ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
}
