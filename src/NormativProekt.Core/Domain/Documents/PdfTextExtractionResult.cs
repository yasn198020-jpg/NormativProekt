namespace NormativProekt.Core.Domain.Documents;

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
        string? diagnostic = null)
    {
        ArgumentNullException.ThrowIfNull(pageTexts);
        ArgumentException.ThrowIfNullOrWhiteSpace(extractor);

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        if (pageTexts.Any(page => page is null))
        {
            throw new ArgumentException("Page text entries cannot be null.", nameof(pageTexts));
        }

        Status = status;
        PageTexts = Array.AsReadOnly(pageTexts.ToArray());
        PageCount = PageTexts.Count;
        Extractor = extractor.Trim();
        Diagnostic = string.IsNullOrWhiteSpace(diagnostic) ? null : diagnostic.Trim();
        Text = string.Join("\n\f\n", PageTexts);
        CharacterCount = Text.Length;

        if (status == PdfTextExtractionStatus.Succeeded && string.IsNullOrWhiteSpace(Text))
        {
            throw new ArgumentException("A successful extraction must contain text.", nameof(pageTexts));
        }

        if (status is PdfTextExtractionStatus.NoTextLayer or PdfTextExtractionStatus.Failed &&
            !string.IsNullOrWhiteSpace(Text))
        {
            throw new ArgumentException("A result without successful extraction cannot contain extracted text.", nameof(pageTexts));
        }
    }

    public PdfTextExtractionStatus Status { get; }

    public IReadOnlyList<string> PageTexts { get; }

    public int PageCount { get; }

    public string Text { get; }

    public int CharacterCount { get; }

    public string Extractor { get; }

    public string? Diagnostic { get; }
}

public enum PdfTextExtractionStatus
{
    Succeeded = 1,
    NoTextLayer = 2,
    Failed = 3
}
