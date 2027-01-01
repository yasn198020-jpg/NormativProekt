using System.Security.Cryptography;
using System.Text;

namespace NormativProekt.Core.Domain.Documents;

/// <summary>
/// Stores one immutable text extraction or transcription of a document provision.
/// The original document and the provision identity remain separate.
/// </summary>
public sealed class DocumentProvisionContent
{
    public DocumentProvisionContent(
        Guid provisionId,
        string text,
        DocumentContentExtractionMethod extractionMethod,
        DateTimeOffset extractedAt,
        string? languageTag = null,
        string? extractor = null,
        ProvisionContentVerificationStatus verificationStatus = ProvisionContentVerificationStatus.PendingReview,
        int? pageNumber = null,
        Guid? id = null)
    {
        if (provisionId == Guid.Empty)
        {
            throw new ArgumentException("Provision identifier cannot be empty.", nameof(provisionId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        if (!Enum.IsDefined(extractionMethod))
        {
            throw new ArgumentOutOfRangeException(nameof(extractionMethod));
        }

        if (!Enum.IsDefined(verificationStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(verificationStatus));
        }

        if (extractedAt == default)
        {
            throw new ArgumentOutOfRangeException(nameof(extractedAt));
        }

        if (pageNumber is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageNumber));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Content identifier cannot be empty.", nameof(id));
        }

        ProvisionId = provisionId;
        Text = text;
        LanguageTag = NormalizeOptional(languageTag);
        Extractor = NormalizeOptional(extractor);
        ExtractionMethod = extractionMethod;
        ExtractedAtUtc = extractedAt.ToUniversalTime();
        VerificationStatus = verificationStatus;
        PageNumber = pageNumber;
        ContentSha256 = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    }

    public Guid Id { get; }

    public Guid ProvisionId { get; }

    /// <summary>
    /// Exact extracted or transcribed text. Whitespace is preserved.
    /// </summary>
    public string Text { get; }

    public string ContentSha256 { get; }

    public string? LanguageTag { get; }

    public DocumentContentExtractionMethod ExtractionMethod { get; }

    public string? Extractor { get; }

    public DateTimeOffset ExtractedAtUtc { get; }

    public ProvisionContentVerificationStatus VerificationStatus { get; }

    /// <summary>
    /// One-based page number in the source document, when the extraction maps to one page.
    /// </summary>
    public int? PageNumber { get; }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public enum DocumentContentExtractionMethod
{
    ManualTranscription = 1,
    PdfText = 2,
    OfficeDocumentText = 3,
    HtmlText = 4,
    OpticalCharacterRecognition = 5,
    Other = 6
}

public enum ProvisionContentVerificationStatus
{
    PendingReview = 1,
    Verified = 2,
    Rejected = 3
}
