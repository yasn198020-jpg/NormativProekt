using System.Xml.Linq;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace NormativProekt.Infrastructure.Windows.Documents;

/// <summary>
/// Reads selectable text and document-level metadata from PDF files using PdfPig.
/// XMP and Info Dictionary values are retained as source-declared metadata, not verified facts.
/// This component deliberately does not attempt OCR.
/// </summary>
public sealed class PdfPigTextExtractor : IPdfTextExtractor
{
    public const string ExtractorName = "PdfPig 0.1.16";

    public Task<PdfTextExtractionResult> ExtractAsync(
        Stream pdfContent,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pdfContent);
        if (!pdfContent.CanRead)
            throw new ArgumentException("The PDF stream must be readable.", nameof(pdfContent));

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            using var document = PdfDocument.Open(pdfContent);
            var information = document.Information;
            string? xmpXml = null;
            if (document.TryGetXmpMetadata(out var xmpMetadata))
                xmpXml = xmpMetadata.GetXDocument().ToString(SaveOptions.DisableFormatting);

            var metadata = new PdfDocumentMetadata(
                information.Title,
                information.Author,
                information.Subject,
                information.Keywords,
                information.Creator,
                information.Producer,
                information.CreationDate,
                information.ModifiedDate,
                document.IsEncrypted,
                document.Version,
                xmpXml);

            var pageTexts = new List<string>(document.NumberOfPages);
            foreach (var page in document.GetPages())
            {
                cancellationToken.ThrowIfCancellationRequested();
                pageTexts.Add(ContentOrderTextExtractor.GetText(page));
            }

            cancellationToken.ThrowIfCancellationRequested();

            var hasText = pageTexts.Any(page => !string.IsNullOrWhiteSpace(page));
            var result = new PdfTextExtractionResult(
                hasText ? PdfTextExtractionStatus.Succeeded : PdfTextExtractionStatus.NoTextLayer,
                pageTexts,
                ExtractorName,
                hasText
                    ? null
                    : "В PDF не обнаружен извлекаемый текстовый слой. Документ может быть сканом или содержать только изображения; OCR выполняется отдельным этапом.",
                metadata);

            return Task.FromResult(result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            var result = new PdfTextExtractionResult(
                PdfTextExtractionStatus.Failed,
                Array.Empty<string>(),
                ExtractorName,
                $"Не удалось разобрать или извлечь текст из PDF: {exception.GetType().Name}: {exception.Message}");
            return Task.FromResult(result);
        }
    }
}
