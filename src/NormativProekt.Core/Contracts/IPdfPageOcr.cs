using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Contracts;

/// <summary>
/// Renders and recognizes selected pages of a PDF. Page indexes are zero-based.
/// The caller retains ownership of the PDF stream.
/// </summary>
public interface IPdfPageOcr
{
    Task<PdfOcrBatchResult> RecognizePagesAsync(
        Stream pdfContent,
        IReadOnlyList<int> pageIndexes,
        int dpi,
        string languages,
        CancellationToken cancellationToken = default);
}
