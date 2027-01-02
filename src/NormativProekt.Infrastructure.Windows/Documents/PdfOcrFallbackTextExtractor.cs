using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Infrastructure.Windows.Documents;

/// <summary>
/// Keeps selectable text and runs OCR only for pages without a text layer.
/// This supports mixed PDFs without rasterizing pages that already have text.
/// </summary>
public sealed class PdfOcrFallbackTextExtractor : IPdfTextExtractor
{
    private readonly IPdfTextExtractor _textExtractor;
    private readonly IPdfPageOcr _pageOcr;
    private readonly int _dpi;
    private readonly string _languages;

    public PdfOcrFallbackTextExtractor(
        IPdfTextExtractor textExtractor,
        IPdfPageOcr pageOcr,
        int dpi = 300,
        string languages = "rus")
    {
        ArgumentNullException.ThrowIfNull(textExtractor);
        ArgumentNullException.ThrowIfNull(pageOcr);
        if (dpi is < 150 or > 600)
            throw new ArgumentOutOfRangeException(nameof(dpi), "OCR DPI must be between 150 and 600.");
        ArgumentException.ThrowIfNullOrWhiteSpace(languages);

        _textExtractor = textExtractor;
        _pageOcr = pageOcr;
        _dpi = dpi;
        _languages = languages.Trim();
    }

    public async Task<PdfTextExtractionResult> ExtractAsync(
        Stream pdfContent,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pdfContent);
        cancellationToken.ThrowIfCancellationRequested();

        var initialPosition = pdfContent.CanSeek ? pdfContent.Position : 0L;
        var textResult = await _textExtractor.ExtractAsync(pdfContent, cancellationToken);
        if (textResult.Status == PdfTextExtractionStatus.Failed)
            return textResult;

        var missingPages = textResult.PageTexts
            .Select((text, index) => (text, index))
            .Where(item => string.IsNullOrWhiteSpace(item.text))
            .Select(item => item.index)
            .ToArray();

        if (missingPages.Length == 0)
            return textResult;

        if (!pdfContent.CanSeek)
        {
            var diagnostic = "OCR для страниц без текстового слоя не выполнен: входной PDF-поток не поддерживает перемещение.";
            return BuildOcrFailure(textResult, missingPages, diagnostic);
        }

        try
        {
            pdfContent.Position = initialPosition;
            var batch = await _pageOcr.RecognizePagesAsync(
                pdfContent, missingPages, _dpi, _languages, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            ValidateBatch(batch, missingPages, textResult.PageCount);

            var pageTexts = textResult.PageTexts
                .Select(text => string.IsNullOrWhiteSpace(text) ? string.Empty : text)
                .ToArray();
            foreach (var page in batch.Pages)
            {
                if (!string.IsNullOrWhiteSpace(page.Text))
                    pageTexts[page.PageIndex] = page.Text.Trim();
            }

            var ocrMetadata = new PdfOcrMetadata(
                batch.Engine,
                batch.EngineVersion,
                batch.Languages,
                batch.Dpi,
                batch.Pages
                    .OrderBy(page => page.PageIndex)
                    .Select(page => new PdfOcrPageMetadata(
                        page.PageIndex,
                        page.MeanConfidence,
                        null))
                    .ToArray());

            var hasText = pageTexts.Any(page => !string.IsNullOrWhiteSpace(page));
            return new PdfTextExtractionResult(
                hasText ? PdfTextExtractionStatus.Succeeded : PdfTextExtractionStatus.NoTextLayer,
                pageTexts,
                $"{textResult.Extractor}; {batch.Engine} {batch.EngineVersion}",
                hasText
                    ? null
                    : "В PDF не найден текстовый слой, а OCR не распознал текст на обработанных страницах.",
                textResult.Metadata,
                ocrMetadata);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return BuildOcrFailure(
                textResult,
                missingPages,
                $"OCR не удалось выполнить: {exception.GetType().Name}: {exception.Message}");
        }
        finally
        {
            if (pdfContent.CanSeek)
                pdfContent.Position = initialPosition;
        }
    }

    private PdfTextExtractionResult BuildOcrFailure(
        PdfTextExtractionResult textResult,
        IReadOnlyList<int> pageIndexes,
        string diagnostic)
    {
        var hasSelectableText = textResult.PageTexts.Any(page => !string.IsNullOrWhiteSpace(page));
        var pageMetadata = pageIndexes
            .Select(index => new PdfOcrPageMetadata(index, null, diagnostic))
            .ToArray();
        var ocrMetadata = new PdfOcrMetadata(
            "Tesseract OCR",
            "unavailable",
            _languages,
            _dpi,
            pageMetadata,
            diagnostic);

        return new PdfTextExtractionResult(
            hasSelectableText ? PdfTextExtractionStatus.Succeeded : PdfTextExtractionStatus.Failed,
            textResult.PageTexts
                .Select(page => string.IsNullOrWhiteSpace(page) ? string.Empty : page)
                .ToArray(),
            $"{textResult.Extractor}; Tesseract OCR",
            diagnostic,
            textResult.Metadata,
            ocrMetadata);
    }

    private static void ValidateBatch(
        PdfOcrBatchResult batch,
        IReadOnlyList<int> expectedPages,
        int pageCount)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentException.ThrowIfNullOrWhiteSpace(batch.Engine);
        ArgumentException.ThrowIfNullOrWhiteSpace(batch.EngineVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(batch.Languages);
        if (batch.Dpi is < 150 or > 600)
            throw new InvalidDataException("The OCR engine returned an invalid rendering DPI.");
        if (batch.Pages is null || batch.Pages.Count != expectedPages.Count)
            throw new InvalidDataException("The OCR engine did not return exactly one result for every requested page.");

        var returnedIndexes = new HashSet<int>();
        foreach (var page in batch.Pages)
        {
            if (page is null ||
                page.PageIndex < 0 ||
                page.PageIndex >= pageCount ||
                !expectedPages.Contains(page.PageIndex) ||
                !returnedIndexes.Add(page.PageIndex) ||
                page.Text is null ||
                float.IsNaN(page.MeanConfidence) ||
                float.IsInfinity(page.MeanConfidence))
                throw new InvalidDataException("The OCR engine returned invalid or duplicate page results.");
        }
    }
}
