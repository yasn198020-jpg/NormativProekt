using NormativProekt.Core.Contracts;

namespace NormativProekt.Core.Domain.Documents;

/// <summary>
/// Provenance for one successful text extraction from an archived original PDF.
/// The derived file remains separately stored and immutable.
/// </summary>
public sealed class ArchivedPdfTextExtraction
{
    public ArchivedPdfTextExtraction(
        Guid originalFileId,
        string originalSha256,
        StoredDocumentFile derivedFile,
        int pageCount,
        int characterCount,
        string extractor,
        DateTimeOffset extractedAtUtc)
    {
        if (originalFileId == Guid.Empty)
            throw new ArgumentException("Original file identifier cannot be empty.", nameof(originalFileId));
        ArgumentException.ThrowIfNullOrWhiteSpace(originalSha256);
        if (originalSha256.Length != 64 || !originalSha256.All(Uri.IsHexDigit))
            throw new ArgumentException("Original SHA-256 must contain exactly 64 hexadecimal characters.", nameof(originalSha256));
        ArgumentNullException.ThrowIfNull(derivedFile);
        if (derivedFile.Kind != StoredDocumentFileKind.Derived)
            throw new ArgumentException("The extracted text must be a derived file.", nameof(derivedFile));
        if (pageCount < 0 || characterCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(pageCount));
        ArgumentException.ThrowIfNullOrWhiteSpace(extractor);
        if (extractedAtUtc == default)
            throw new ArgumentOutOfRangeException(nameof(extractedAtUtc));

        OriginalFileId = originalFileId;
        OriginalSha256 = originalSha256.ToLowerInvariant();
        DerivedFile = derivedFile;
        PageCount = pageCount;
        CharacterCount = characterCount;
        Extractor = extractor.Trim();
        ExtractedAtUtc = extractedAtUtc.ToUniversalTime();
    }

    public Guid OriginalFileId { get; }
    public string OriginalSha256 { get; }
    public StoredDocumentFile DerivedFile { get; }
    public int PageCount { get; }
    public int CharacterCount { get; }
    public string Extractor { get; }
    public DateTimeOffset ExtractedAtUtc { get; }
}
