using System.Runtime.Versioning;
using PDFtoImage;
using SkiaSharp;

namespace NormativProekt.Infrastructure.Windows.Documents;

/// <summary>Read-only PDF page renderer. The caller must verify the artifact before invoking it.</summary>
[SupportedOSPlatform("windows")]
public sealed class CandidatePdfPageRenderer
{
    public byte[] RenderPage(Stream pdf, int zeroBasedPage)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        if (!pdf.CanRead || !pdf.CanSeek) throw new ArgumentException("PDF stream must be readable and seekable.", nameof(pdf));
        if (zeroBasedPage < 0) throw new ArgumentOutOfRangeException(nameof(zeroBasedPage));
        pdf.Position = 0;
        using var bitmap = Conversion.ToImage(pdf, new Index(zeroBasedPage), leaveOpen: true,
            options: new RenderOptions(Dpi: 110, Grayscale: false, UseTiling: true));
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 95)
            ?? throw new InvalidDataException("PDF page could not be encoded.");
        return encoded.ToArray();
    }
}
