namespace NormativProekt.Core.Domain.Documents;

/// <summary>
/// Describes where an edition was obtained and whether that source was checked.
/// Locator is intentionally opaque: it may be a URL, registry identifier or
/// another stable source reference.
/// </summary>
public sealed class DocumentSource
{
    public DocumentSource(
        Guid editionId,
        string locator,
        DocumentSourceType sourceType,
        DateTimeOffset retrievedAt,
        string? contentSha256 = null,
        SourceVerificationStatus verificationStatus = SourceVerificationStatus.PendingReview,
        Guid? id = null)
    {
        if (editionId == Guid.Empty)
        {
            throw new ArgumentException("Edition identifier cannot be empty.", nameof(editionId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(locator);

        if (retrievedAt == default)
        {
            throw new ArgumentOutOfRangeException(nameof(retrievedAt));
        }

        if (!Enum.IsDefined(sourceType))
        {
            throw new ArgumentOutOfRangeException(nameof(sourceType));
        }

        if (!Enum.IsDefined(verificationStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(verificationStatus));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Source identifier cannot be empty.", nameof(id));
        }

        if (contentSha256 is not null)
        {
            if (contentSha256.Length != 64 || !contentSha256.All(Uri.IsHexDigit))
            {
                throw new ArgumentException("SHA-256 must contain exactly 64 hexadecimal characters.", nameof(contentSha256));
            }

            ContentSha256 = contentSha256.ToLowerInvariant();
        }

        EditionId = editionId;
        Locator = locator.Trim();
        SourceType = sourceType;
        RetrievedAtUtc = retrievedAt.ToUniversalTime();
        VerificationStatus = verificationStatus;
    }

    public Guid Id { get; }

    public Guid EditionId { get; }

    public string Locator { get; }

    public DocumentSourceType SourceType { get; }

    public DateTimeOffset RetrievedAtUtc { get; }

    public string? ContentSha256 { get; }

    public SourceVerificationStatus VerificationStatus { get; }
}

public enum DocumentSourceType
{
    Official = 1,
    ProfessionalReferenceSystem = 2,
    UserProvided = 3,
    Other = 4
}

public enum SourceVerificationStatus
{
    PendingReview = 1,
    Verified = 2,
    Rejected = 3
}
