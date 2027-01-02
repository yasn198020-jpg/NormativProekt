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
        Guid? id = null,
        Uri? acquisitionUri = null,
        DocumentAcquisitionTransport? transport = null,
        string? sourceCode = null)
    {
        if (editionId == Guid.Empty)
        {
            throw new ArgumentException("Edition identifier cannot be empty.", nameof(editionId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(locator);
        if (sourceCode is not null && string.IsNullOrWhiteSpace(sourceCode))
            throw new ArgumentException("Source code cannot be empty or whitespace.", nameof(sourceCode));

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

        if ((acquisitionUri is null) != (transport is null))
        {
            throw new ArgumentException("Acquisition URI and transport must be provided together.");
        }

        if (acquisitionUri is not null)
        {
            if (!acquisitionUri.IsAbsoluteUri)
            {
                throw new ArgumentException("Acquisition URI must be absolute.", nameof(acquisitionUri));
            }

            var expectedScheme = transport switch
            {
                DocumentAcquisitionTransport.Https => Uri.UriSchemeHttps,
                DocumentAcquisitionTransport.Http => Uri.UriSchemeHttp,
                _ => throw new ArgumentOutOfRangeException(nameof(transport))
            };

            if (!string.Equals(acquisitionUri.Scheme, expectedScheme, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("The acquisition transport does not match the acquisition URI scheme.", nameof(transport));
            }
        }

        EditionId = editionId;
        Locator = locator.Trim();
        SourceCode = sourceCode?.Trim();
        SourceType = sourceType;
        RetrievedAtUtc = retrievedAt.ToUniversalTime();
        VerificationStatus = verificationStatus;
        AcquisitionUri = acquisitionUri;
        Transport = transport;
    }

    public Guid Id { get; }

    public Guid EditionId { get; }

    public string Locator { get; }

    /// <summary>Stable technical connector code. Null for legacy provenance created before provider identity was stored.</summary>
    public string? SourceCode { get; }

    public DocumentSourceType SourceType { get; }

    public DateTimeOffset RetrievedAtUtc { get; }

    public string? ContentSha256 { get; }

    public SourceVerificationStatus VerificationStatus { get; }

    public Uri? AcquisitionUri { get; }

    public DocumentAcquisitionTransport? Transport { get; }

    public bool IsUnprotectedTransport => Transport == DocumentAcquisitionTransport.Http;

    public bool RequiresManualVerification =>
        IsUnprotectedTransport && VerificationStatus != SourceVerificationStatus.Verified;
}

public enum DocumentAcquisitionTransport
{
    Http = 1,
    Https = 2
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
