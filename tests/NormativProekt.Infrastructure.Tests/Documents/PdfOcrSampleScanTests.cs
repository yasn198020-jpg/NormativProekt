using System.Globalization;
using System.Text;
using System.Runtime.Versioning;
using SkiaSharp;
using NormativProekt.Core.Domain.Documents;
using NormativProekt.Infrastructure.Windows.Documents;

namespace NormativProekt.Infrastructure.Tests.Documents;

[TestClass]
[SupportedOSPlatform("windows")]
public sealed class PdfOcrSampleScanTests
{
    [TestMethod]
    public async Task ExtractAsync_RecognizesRussianTextFromImageOnlyPdfPage()
    {
        var languageDataPath = Path.Combine(AppContext.BaseDirectory, "tessdata", "rus.traineddata");
        Assert.IsTrue(File.Exists(languageDataPath),
            $"Russian Tesseract language data was not copied to the test output: {languageDataPath}");

        var pdfBytes = CreateScannedPdf();
        await using var input = new MemoryStream(pdfBytes);
        var extractor = new PdfOcrFallbackTextExtractor(
            new PdfPigTextExtractor(),
            new PdfToImageTesseractOcr(),
            dpi: 300,
            languages: "rus");

        var result = await extractor.ExtractAsync(input);

        Assert.AreEqual(PdfTextExtractionStatus.Succeeded, result.Status, result.Diagnostic);
        Assert.AreEqual(1, result.PageCount);
        StringAssert.Contains(result.Text.ToLowerInvariant(), "норматив");
        Assert.IsNotNull(result.OcrMetadata);
        Assert.AreEqual("rus", result.OcrMetadata.Languages);
        Assert.AreEqual(300, result.OcrMetadata.Dpi);
        Assert.AreEqual(1, result.OcrMetadata.Pages.Count);
        Assert.IsTrue(result.OcrMetadata.Pages[0].MeanConfidence > 0);
        Assert.IsTrue(input.CanRead, "OCR must not dispose the caller-owned PDF stream.");
    }

    private static byte[] CreateScannedPdf()
    {
        const int imageWidth = 1275;
        const int imageHeight = 1650;
        using var bitmap = new SKBitmap(new SKImageInfo(
            imageWidth, imageHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            using var typeface = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold);
            using var paint = new SKPaint
            {
                Color = SKColors.Black,
                IsAntialias = true
            };
            using var titleFont = new SKFont(typeface, 76);
            using var headingFont = new SKFont(typeface, 64);
            using var bodyFont = new SKFont(typeface, 48);
            canvas.DrawText("ТЕСТОВЫЙ ДОКУМЕНТ", 90, 300, SKTextAlign.Left, titleFont, paint);
            canvas.DrawText("Нормативные требования", 90, 430, SKTextAlign.Left, headingFont, paint);
            canvas.DrawText("Проверка распознавания русского текста.", 90, 540, SKTextAlign.Left, bodyFont, paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, 96);
        var jpegBytes = jpeg.ToArray();

        var content = "q 612 0 0 792 0 0 cm /Im1 Do Q";
        var objects = new List<(int Id, byte[] Body)>
        {
            (1, Ascii("<< /Type /Catalog /Pages 2 0 R >>")),
            (2, Ascii("<< /Type /Pages /Kids [3 0 R] /Count 1 >>")),
            (3, Ascii("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /XObject << /Im1 4 0 R >> >> /Contents 5 0 R >>")),
            (4, Join(
                Ascii($"<< /Type /XObject /Subtype /Image /Width {imageWidth} /Height {imageHeight} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {jpegBytes.Length} >>\nstream\n"),
                jpegBytes,
                Ascii("\nendstream"))),
            (5, Ascii($"<< /Length {Encoding.ASCII.GetByteCount(content)} >>\nstream\n{content}\nendstream"))
        };

        using var output = new MemoryStream();
        Write(output, Ascii("%PDF-1.4\n"));
        var offsets = new long[objects.Count + 1];
        foreach (var item in objects.OrderBy(item => item.Id))
        {
            offsets[item.Id] = output.Position;
            Write(output, Ascii($"{item.Id.ToString(CultureInfo.InvariantCulture)} 0 obj\n"));
            Write(output, item.Body);
            Write(output, Ascii("\nendobj\n"));
        }

        var xrefOffset = output.Position;
        Write(output, Ascii($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n"));
        for (var id = 1; id <= objects.Count; id++)
            Write(output, Ascii($"{offsets[id].ToString("D10", CultureInfo.InvariantCulture)} 00000 n \n"));
        Write(output, Ascii($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset.ToString(CultureInfo.InvariantCulture)}\n%%EOF"));
        return output.ToArray();
    }

    private static byte[] Ascii(string value) => Encoding.ASCII.GetBytes(value);

    private static byte[] Join(params byte[][] arrays)
    {
        using var output = new MemoryStream();
        foreach (var array in arrays)
            Write(output, array);
        return output.ToArray();
    }

    private static void Write(Stream output, byte[] bytes) =>
        output.Write(bytes, 0, bytes.Length);
}
