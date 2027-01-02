namespace NormativProekt.Core.Domain.Documents;

/// <summary>
/// Metadata declared by the PDF itself. Values are preserved as supplied by the
/// document; they are descriptive claims, not verified legal or bibliographic facts.
/// </summary>
public sealed record PdfDocumentMetadata(
    string? Title,
    string? Author,
    string? Subject,
    string? Keywords,
    string? Creator,
    string? Producer,
    string? CreationDate,
    string? ModifiedDate,
    bool IsEncrypted,
    double PdfVersion,
    string? XmpMetadataXml);

/// <summary>
/// Immutable result of extracting selectable text from a PDF. Page boundaries are
/// preserved in Text using a form-feed separator; the source PDF is never modified.
/// </summary>
public sealed class PdfTextExtractionResult
{
    public PdfTextExtractionResult(
        PdfTextExtractionStatus status,
        IReadOnlyList<string> pageTexts,
        string extractor,
        string? diagnostic = null,
        PdfDocumentMetadata? metadata = null,
        PdfOcrMetadata? ocrMetadata = null)
    {
        ArgumentNullException.ThrowIfNull(pageTexts);
        ArgumentException.ThrowIfNullOrWhiteSpace(extractor);

        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status));
        if (pageTexts.Any(page => page is null))
            throw new ArgumentException("Page text entries cannot be null.", nameof(pageTexts));

        Status = status;
        PageTexts = Array.AsReadOnly(pageTexts.ToArray());
        PageCount = PageTexts.Count;
        Extractor = extractor.Trim();
        Diagnostic = string.IsNullOrWhiteSpace(diagnostic) ? null : diagnostic.Trim();
        Metadata = metadata;
        ValidateOcrMetadata(ocrMetadata, PageCount);
        OcrMetadata = ocrMetadata;
        Text = string.Join("\n\f\n", PageTexts);
        // Preserve the full extracted-text length (including page separators) when text exists,
        // but do not count separators as characters when every page is empty or whitespace.
        CharacterCount = string.IsNullOrWhiteSpace(Text) ? 0 : Text.Length;

        if (status == PdfTextExtractionStatus.Succeeded && string.IsNullOrWhiteSpace(Text))
            throw new ArgumentException("A successful extraction must contain text.", nameof(pageTexts));
        if (status is PdfTextExtractionStatus.NoTextLayer or PdfTextExtractionStatus.Failed &&
            !string.IsNullOrWhiteSpace(Text))
            throw new ArgumentException("A result without successful extraction cannot contain extracted text.", nameof(pageTexts));
    }

    private static void ValidateOcrMetadata(PdfOcrMetadata? metadata, int pageCount)
    {
        if (metadata is null)
            return;

        ArgumentException.ThrowIfNullOrWhiteSpace(metadata.Engine);
        ArgumentException.ThrowIfNullOrWhiteSpace(metadata.EngineVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(metadata.Languages);
        if (metadata.Dpi is < 150 or > 600)
            throw new ArgumentOutOfRangeException(nameof(metadata), "OCR DPI must be between 150 and 600.");
        ArgumentNullException.ThrowIfNull(metadata.Pages);

        var indexes = new HashSet<int>();
        foreach (var page in metadata.Pages)
        {
            if (page is null ||
                page.PageIndex < 0 ||
                page.PageIndex >= pageCount ||
                !indexes.Add(page.PageIndex) ||
                (page.MeanConfidence.HasValue &&
                 (float.IsNaN(page.MeanConfidence.Value) || float.IsInfinity(page.MeanConfidence.Value))))
                throw new ArgumentException("OCR page metadata contains an invalid or duplicate page index or confidence.", nameof(metadata));
        }
    }

    public PdfTextExtractionStatus Status { get; }
    public IReadOnlyList<string> PageTexts { get; }
    public int PageCount { get; }
    public string Text { get; }
    public int CharacterCount { get; }
    public string Extractor { get; }
    public string? Diagnostic { get; }
    public PdfDocumentMetadata? Metadata { get; }
    public PdfOcrMetadata? OcrMetadata { get; }
}

public enum PdfTextExtractionStatus
{
    Succeeded = 1,
    NoTextLayer = 2,
    Failed = 3
}
