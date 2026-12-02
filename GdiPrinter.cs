using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Runtime.InteropServices;

namespace LivrePrintAgent;

/// <summary>
/// Imprime uma imagem pelo driver da impressora (o mesmo caminho gráfico do navegador), em vez de mandar bytes
/// ESC/POS crus. Serve para drivers que ficam lentos e picotados com RAW.
/// </summary>
public static class GdiPrinter
{
    private const float HundredthsInchPerMm = 100f / 25.4f;

    /// <param name="packedBits">1 bit por ponto (1 = preto), linhas de (width / 8) bytes, bit mais alto à esquerda.</param>
    /// <param name="contentWidthMm">Largura que a imagem ocupa no papel.</param>
    /// <param name="paperWidthMm">Largura da bobina.</param>
    public static void PrintImage(string printerName, byte[] packedBits, int width, int height, float contentWidthMm, float paperWidthMm, string documentName = "Livre Core")
    {
        using var bitmap = ToBitmap(packedBits, width, height);

        using var document = new PrintDocument();
        document.PrinterSettings.PrinterName = printerName;

        if (!document.PrinterSettings.IsValid)
        {
            throw new PrinterNotFoundException(printerName);
        }

        var drawWidth = contentWidthMm * HundredthsInchPerMm;
        var drawHeight = drawWidth * height / width;
        var paperWidth = (int)Math.Round(paperWidthMm * HundredthsInchPerMm);

        document.DocumentName = documentName;
        document.OriginAtMargins = false;
        document.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
        // Papel do tamanho do conteúdo: impressoras de bobina cortam ao fim da página.
        document.DefaultPageSettings.PaperSize = new PaperSize("Livre Core", paperWidth, (int)Math.Ceiling(drawHeight) + 1);

        document.PrintPage += (_, e) =>
        {
            var graphics = e.Graphics!;
            graphics.PageUnit = GraphicsUnit.Display; // 1/100 de polegada
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.SmoothingMode = SmoothingMode.None;

            // O ponto (0,0) do desenho é o canto da área imprimível (que o driver define, e pode ser menor ou
            // diferente da bobina). Centraliza nela e, se o conteúdo for maior, reduz para caber (senão corta).
            var area = e.PageSettings.PrintableArea;
            var areaWidth = area.Width > 0 ? area.Width : paperWidth;
            var width = Math.Min(drawWidth, areaWidth);
            var heightScaled = width * bitmap.Height / bitmap.Width;
            var x = (areaWidth - width) / 2f;

            Log.Info($"Área do driver: papel {e.PageBounds.Width}x{e.PageBounds.Height}, imprimível {area.Width}x{area.Height} (1/100 pol.), imagem {width:0}x{heightScaled:0}, x={x:0}");

            graphics.DrawImage(bitmap, new RectangleF(x, 0, width, heightScaled));
            e.HasMorePages = false;
        };

        document.Print();
    }

    private static Bitmap ToBitmap(byte[] packedBits, int width, int height)
    {
        var bytesPerRow = (width + 7) / 8;

        if (width <= 0 || height <= 0 || packedBits.Length < bytesPerRow * height)
        {
            throw new InvalidOperationException("Imagem inválida.");
        }

        var bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb);
        var area = new Rectangle(0, 0, width, height);
        var locked = bitmap.LockBits(area, ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);

        try
        {
            var row = new byte[Math.Abs(locked.Stride)];

            for (var y = 0; y < height; y++)
            {
                Array.Fill(row, (byte)255);

                for (var x = 0; x < width; x++)
                {
                    if ((packedBits[y * bytesPerRow + (x >> 3)] & (0x80 >> (x & 7))) != 0)
                    {
                        row[x * 3] = row[x * 3 + 1] = row[x * 3 + 2] = 0;
                    }
                }

                Marshal.Copy(row, 0, locked.Scan0 + y * locked.Stride, row.Length);
            }
        }
        finally
        {
            bitmap.UnlockBits(locked);
        }

        return bitmap;
    }
}
