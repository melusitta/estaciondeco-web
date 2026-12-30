using System.Text;
using EstacionDeco.Web.Panel;
using SkiaSharp;

namespace EstacionDeco.Tests;

public class FotosServiceTests
{
    [Fact]
    public void Achica_la_foto_y_la_guarda_como_jpg()
    {
        var resultado = FotosService.Procesar(Imagen(3000, 1500, SKEncodedImageFormat.Png));

        using var codec = SKCodec.Create(new MemoryStream(resultado));
        Assert.Equal(SKEncodedImageFormat.Jpeg, codec.EncodedFormat);
        Assert.Equal(1200, codec.Info.Width);
        Assert.Equal(600, codec.Info.Height);
    }

    [Fact]
    public void Endereza_la_foto_del_celular_y_borra_sus_datos_ocultos()
    {
        // Mitad izquierda roja y mitad derecha azul, con la nota "girar 90° a la derecha".
        var original = ConExif(Imagen(400, 200, SKEncodedImageFormat.Jpeg), orientacion: 6);
        Assert.Contains("GPSSECRETO", Encoding.Latin1.GetString(original));

        var resultado = FotosService.Procesar(original);

        Assert.DoesNotContain("GPSSECRETO", Encoding.Latin1.GetString(resultado));
        Assert.DoesNotContain("Exif", Encoding.Latin1.GetString(resultado));
        using var foto = SKBitmap.Decode(resultado);
        Assert.Equal((200, 400), (foto.Width, foto.Height));
        Assert.True(foto.GetPixel(100, 50).Red > 200);    // la izquierda quedó arriba
        Assert.True(foto.GetPixel(100, 350).Blue > 200);  // y la derecha, abajo
    }

    [Fact]
    public void Rechaza_lo_que_no_es_una_foto()
    {
        Assert.Throws<FotoInvalidaException>(() => FotosService.Procesar([]));
        Assert.Throws<FotoInvalidaException>(() => FotosService.Procesar("<script>alert(1)</script>"u8.ToArray()));
        Assert.Throws<FotoInvalidaException>(() => FotosService.Procesar(
            "<svg xmlns='http://www.w3.org/2000/svg'><script>alert(1)</script></svg>"u8.ToArray()));
    }

    [Fact]
    public void Rechaza_una_foto_cortada()
    {
        var entera = Imagen(400, 200, SKEncodedImageFormat.Png);
        Assert.Throws<FotoInvalidaException>(() => FotosService.Procesar(entera[..(entera.Length / 2)]));
    }

    public static byte[] Imagen(int ancho, int alto, SKEncodedImageFormat formato)
    {
        using var lienzo = SKSurface.Create(new SKImageInfo(ancho, alto));
        lienzo.Canvas.Clear(SKColors.Red);
        using var azul = new SKPaint { Color = SKColors.Blue };
        lienzo.Canvas.DrawRect(ancho / 2f, 0, ancho / 2f, alto, azul);
        using var imagen = lienzo.Snapshot();
        using var datos = imagen.Encode(formato, 95);
        return datos.ToArray();
    }

    // Agrega a mano un bloque EXIF como el que escriben las cámaras.
    private static byte[] ConExif(byte[] jpg, byte orientacion)
    {
        byte[] exif =
        [
            .. "Exif\0\0"u8, .. "II*\0"u8, 8, 0, 0, 0,                 // encabezado
            1, 0, 0x12, 0x01, 3, 0, 1, 0, 0, 0, orientacion, 0, 0, 0,  // orientación
            0, 0, 0, 0, .. "GPSSECRETO"u8
        ];
        var largo = exif.Length + 2;
        return [.. jpg[..2], 0xFF, 0xE1, (byte)(largo >> 8), (byte)largo, .. exif, .. jpg[2..]];
    }
}
