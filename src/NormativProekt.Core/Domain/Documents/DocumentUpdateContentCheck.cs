namespace NormativProekt.Core.Domain.Documents;

/// <summary>Immutable result of checking a discovered publication's downloaded bytes against an archived original.</summary>
public sealed class DocumentUpdateContentCheck
{
    public DocumentUpdateContentCheck(
        Guid candidateId,
        DateTimeOffset checkedAtUtc,
        DocumentUpdateContentCheckStatus status,
        long? candidateLength = null,
        string? candidateSha256 = null,
        Guid? baselineEditionId = null,
        Guid? baselineFileId = null,
        long? baselineLength = null,
        string? baselineSha256 = null,
        Uri? acquisitionUri = null,
        DocumentAcquisitionTransport? transport = null,
        string? diagnostic = null,
        Guid? id = null)
    {
        if (candidateId == Guid.Empty || id == Guid.Empty || baselineEditionId == Guid.Empty || baselineFileId == Guid.Empty)
            throw new ArgumentException("Identifiers cannot be empty.");
        if (checkedAtUtc == default) throw new ArgumentOutOfRangeException(nameof(checkedAtUtc));
        if (!Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(status));
        if (candidateLength is < 0 || baselineLength is < 0) throw new ArgumentOutOfRangeException(nameof(candidateLength));
        ValidateHash(candidateSha256, nameof(candidateSha256));
        ValidateHash(baselineSha256, nameof(baselineSha256));
        if ((acquisitionUri is null) != (transport is null))
            throw new ArgumentException("Acquisition URI and transport must be provided together.");
        if (acquisitionUri is not null)
        {
            var scheme = transport switch
            {
                DocumentAcquisitionTransport.Https => Uri.UriSchemeHttps,
                DocumentAcquisitionTransport.Http => Uri.UriSchemeHttp,
                _ => throw new ArgumentOutOfRangeException(nameof(transport))
            };
            if (!acquisitionUri.IsAbsoluteUri || !string.Equals(acquisitionUri.Scheme, scheme, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Acquisition URI scheme does not match transport.", nameof(acquisitionUri));
        }
        Id = id ?? Guid.NewGuid();
        CandidateId = candidateId;
        CheckedAtUtc = checkedAtUtc.ToUniversalTime();
        Status = status;
        CandidateLength = candidateLength;
        CandidateSha256 = candidateSha256?.ToLowerInvariant();
        BaselineEditionId = baselineEditionId;
        BaselineFileId = baselineFileId;
        BaselineLength = baselineLength;
        BaselineSha256 = baselineSha256?.ToLowerInvariant();
        AcquisitionUri = acquisitionUri;
        Transport = transport;
        Diagnostic = diagnostic;
    }

    private static void ValidateHash(string? value, string name)
    {
        if (value is not null && (value.Length != 64 || !value.All(Uri.IsHexDigit)))
            throw new ArgumentException("SHA-256 must contain exactly 64 hexadecimal characters.", name);
    }

    public Guid Id { get; }
    public Guid CandidateId { get; }
    public DateTimeOffset CheckedAtUtc { get; }
    public DocumentUpdateContentCheckStatus Status { get; }
    public long? CandidateLength { get; }
    public string? CandidateSha256 { get; }
    public Guid? BaselineEditionId { get; }
    public Guid? BaselineFileId { get; }
    public long? BaselineLength { get; }
    public string? BaselineSha256 { get; }
    public Uri? AcquisitionUri { get; }
    public DocumentAcquisitionTransport? Transport { get; }
    public string? Diagnostic { get; }
    public bool RequiresManualVerification => Transport == DocumentAcquisitionTransport.Http;
}

public enum DocumentUpdateContentCheckStatus
{
    DownloadedWithoutBaseline = 1,
    IdenticalToArchivedOriginal = 2,
    DifferentFromArchivedOriginal = 3,
    BaselineUnavailable = 4,
    BaselineIntegrityFailed = 5,
    DownloadFailed = 6,
    InvalidDownload = 7
}
