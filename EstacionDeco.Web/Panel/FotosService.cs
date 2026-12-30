using SkiaSharp;

namespace EstacionDeco.Web.Panel;

public class FotoInvalidaException(string mensaje) : Exception(mensaje);

// Recibe la foto original y guarda una versión nueva, más chica.
// Al dibujarla de nuevo se pierden los datos ocultos del archivo, como la ubicación GPS.
public class FotosService
{
    public const string RutaWeb = "/fotos";
    public const long PesoMaximo = 10 * 1024 * 1024;

    private const int LadoMaximo = 1200;
    private const long PixelesMaximos = 120_000_000;

    // Decodificar una foto ocupa mucha memoria: se procesa una por vez.
    private readonly SemaphoreSlim _turno = new(1);

    public string Carpeta { get; }

    public FotosService(IConfiguration config, IWebHostEnvironment entorno)
    {
        Carpeta = Path.GetFullPath(Path.Combine(entorno.ContentRootPath, config["Fotos:Carpeta"] ?? "App_Data/fotos"));
        Directory.CreateDirectory(Carpeta);
    }

    // Devuelve la dirección para mostrarla, por ejemplo "/fotos/3f2a....jpg".
    public async Task<string> GuardarAsync(IFormFile archivo)
    {
        if (archivo.Length > PesoMaximo) throw new FotoInvalidaException("La foto pesa más de 10 MB.");

        using var memoria = new MemoryStream();
        await archivo.CopyToAsync(memoria);

        byte[] jpg;
        await _turno.WaitAsync();
        try { jpg = Procesar(memoria.ToArray()); }
        finally { _turno.Release(); }

        // El nombre lo elige el servidor: nunca se usa el que mandó el navegador.
        var nombre = $"{Guid.NewGuid():N}.jpg";
        await File.WriteAllBytesAsync(Path.Combine(Carpeta, nombre), jpg);
        return $"{RutaWeb}/{nombre}";
    }

    // Solo borra fotos cargadas desde el panel, no los dibujos de ejemplo.
    public void Eliminar(string? url)
    {
        if (url is null || !url.StartsWith(RutaWeb + "/", StringComparison.Ordinal)) return;
        File.Delete(Path.Combine(Carpeta, Path.GetFileName(url)));
    }

    public static byte[] Procesar(byte[] original)
    {
        // Mira el contenido real del archivo, no su nombre ni su extensión.
        using var datos = SKData.CreateCopy(original);
        using var codec = SKCodec.Create(datos);
        if (codec?.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
        {
            throw new FotoInvalidaException("El archivo tiene que ser una foto JPG, PNG o WebP.");
        }
        if ((long)codec.Info.Width * codec.Info.Height > PixelesMaximos)
        {
            throw new FotoInvalidaException("La foto es demasiado grande.");
        }

        // Los JPG se pueden abrir ya reducidos, lo que ahorra memoria.
        var mayor = Math.Max(codec.Info.Width, codec.Info.Height);
        var tamano = codec.GetScaledDimensions(Math.Min(1f, 2f * LadoMaximo / mayor));

        using var foto = new SKBitmap(new SKImageInfo(tamano.Width, tamano.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        if (codec.GetPixels(foto.Info, foto.GetPixels()) != SKCodecResult.Success)
        {
            throw new FotoInvalidaException("No se pudo leer la foto. Puede estar dañada.");
        }

        // El celular guarda la foto acostada y anota cómo girarla. Como esa nota se pierde, la giramos acá.
        var (giro, seAcuesta) = Orientar(codec.EncodedOrigin, foto.Width, foto.Height);
        var ancho = seAcuesta ? foto.Height : foto.Width;
        var alto = seAcuesta ? foto.Width : foto.Height;
        var escala = Math.Min(1f, (float)LadoMaximo / Math.Max(ancho, alto));

        using var lienzo = SKSurface.Create(new SKImageInfo(
            Math.Max(1, (int)Math.Round(ancho * escala)), Math.Max(1, (int)Math.Round(alto * escala))));
        lienzo.Canvas.Clear(SKColors.White); // fondo para los PNG transparentes
        lienzo.Canvas.Scale(escala);
        lienzo.Canvas.Concat(giro);
        using var imagen = SKImage.FromBitmap(foto);
        lienzo.Canvas.DrawImage(imagen, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));

        using var resultado = lienzo.Snapshot();
        using var jpg = resultado.Encode(SKEncodedImageFormat.Jpeg, 85);
        return jpg.ToArray();
    }

    // Matriz: x' = a·x + b·y + c   /   y' = d·x + e·y + f
    private static (SKMatrix Giro, bool SeAcuesta) Orientar(SKEncodedOrigin origen, int w, int h) => origen switch
    {
        SKEncodedOrigin.TopRight => (Matriz(-1, 0, w, 0, 1, 0), false),
        SKEncodedOrigin.BottomRight => (Matriz(-1, 0, w, 0, -1, h), false),
        SKEncodedOrigin.BottomLeft => (Matriz(1, 0, 0, 0, -1, h), false),
        SKEncodedOrigin.LeftTop => (Matriz(0, 1, 0, 1, 0, 0), true),
        SKEncodedOrigin.RightTop => (Matriz(0, -1, h, 1, 0, 0), true),
        SKEncodedOrigin.RightBottom => (Matriz(0, -1, h, -1, 0, w), true),
        SKEncodedOrigin.LeftBottom => (Matriz(0, 1, 0, -1, 0, w), true),
        _ => (SKMatrix.Identity, false)
    };

    private static SKMatrix Matriz(float a, float b, float c, float d, float e, float f) => new(a, b, c, d, e, f, 0, 0, 1);
}
