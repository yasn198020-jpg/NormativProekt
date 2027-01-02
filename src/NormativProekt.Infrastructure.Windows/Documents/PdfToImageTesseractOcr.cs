using PDFtoImage;
using System.Runtime.Versioning;
using SkiaSharp;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Pix;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Infrastructure.Windows.Documents;

/// <summary>
/// Renders only requested PDF pages with PDFium and recognizes them offline with
/// Tesseract LSTM. A single engine instance is reused for the whole page batch.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class PdfToImageTesseractOcr : IPdfPageOcr
{
    public const string EngineName = "Tesseract OCR";
    private readonly string _dataPath;

    public PdfToImageTesseractOcr(string? dataPath = null)
    {
        _dataPath = string.IsNullOrWhiteSpace(dataPath)
            ? Path.Combine(AppContext.BaseDirectory, "tessdata")
            : Path.GetFullPath(dataPath);
    }

    public Task<PdfOcrBatchResult> RecognizePagesAsync(
        Stream pdfContent,
        IReadOnlyList<int> pageIndexes,
        int dpi,
        string languages,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pdfContent);
        ArgumentNullException.ThrowIfNull(pageIndexes);
        ArgumentException.ThrowIfNullOrWhiteSpace(languages);

        if (!pdfContent.CanRead || !pdfContent.CanSeek)
            throw new ArgumentException("OCR requires a readable, seekable PDF stream.", nameof(pdfContent));
        if (dpi is < 150 or > 600)
            throw new ArgumentOutOfRangeException(nameof(dpi));
        if (pageIndexes.Count == 0)
            throw new ArgumentException("At least one page must be selected for OCR.", nameof(pageIndexes));
        if (pageIndexes.Any(index => index < 0) || pageIndexes.Distinct().Count() != pageIndexes.Count)
            throw new ArgumentException("Page indexes must be unique non-negative zero-based indexes.", nameof(pageIndexes));

        cancellationToken.ThrowIfCancellationRequested();
        var originalPosition = pdfContent.Position;
        try
        {
            using var engine = new Engine(_dataPath, languages.Trim(), EngineMode.LstmOnly);
            var results = new List<PdfOcrPageResult>(pageIndexes.Count);

            foreach (var pageIndex in pageIndexes)
            {
                cancellationToken.ThrowIfCancellationRequested();
                pdfContent.Position = 0;

                using var bitmap = Conversion.ToImage(
                    pdfContent,
                    new Index(pageIndex),
                    leaveOpen: true,
                    options: new RenderOptions(Dpi: dpi, Grayscale: true, UseTiling: true));

                using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100)
                    ?? throw new InvalidDataException("PDFium could not encode the rendered page as PNG.");
                var imageBytes = encoded.ToArray();

                using var image = Image.LoadFromMemory(imageBytes);
                string recognizedText;
                float confidence;
                using (var page = engine.Process(image))
                {
                    recognizedText = page.Text ?? string.Empty;
                    confidence = page.MeanConfidence;
                }

                results.Add(new PdfOcrPageResult(pageIndex, recognizedText, confidence));
                engine.ClearAdaptiveClassifier();
            }

            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new PdfOcrBatchResult(
                EngineName,
                engine.Version,
                languages.Trim(),
                dpi,
                results.AsReadOnly()));
        }
        finally
        {
            pdfContent.Position = originalPosition;
        }
    }
}
