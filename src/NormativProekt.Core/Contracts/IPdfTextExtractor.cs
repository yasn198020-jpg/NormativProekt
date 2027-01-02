using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Contracts;

/// <summary>
/// Extracts the existing selectable text layer from a PDF stream.
/// Implementations must not perform OCR or modify the source stream.
/// </summary>
public interface IPdfTextExtractor
{
    Task<PdfTextExtractionResult> ExtractAsync(
        Stream pdfContent,
        CancellationToken cancellationToken = default);
}
