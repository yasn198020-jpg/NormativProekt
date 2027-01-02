namespace NormativProekt.Core.Domain.Documents;

/// <summary>
/// Immutable, append-only result of comparing extracted text from a discovered publication
/// with the latest successful extraction from its exact archived edition.
/// </summary>
public sealed class DocumentUpdateTextComparison
{
    public DocumentUpdateTextComparison(
        Guid candidateId,
        DateTimeOffset comparedAtUtc,
        DocumentUpdateTextComparisonStatus status,
        Guid? baselineEditionId = null,
        Guid? baselineOriginalFileId = null,
        Guid? baselineTextFileId = null,
        string? baselineTextSha256 = null,
        string? candidateTextSha256 = null,
        int? baselinePageCount = null,
        int? candidatePageCount = null,
        string? candidateExtractor = null,
        IEnumerable<DocumentTextDiffSegment>? segments = null,
        Uri? acquisitionUri = null,
        DocumentAcquisitionTransport? transport = null,
        string? diagnostic = null,
        Guid? id = null)
    {
        if (candidateId == Guid.Empty || id == Guid.Empty ||
            baselineEditionId == Guid.Empty || baselineOriginalFileId == Guid.Empty || baselineTextFileId == Guid.Empty)
            throw new ArgumentException("Identifiers cannot be empty.");
        if (comparedAtUtc == default)
            throw new ArgumentOutOfRangeException(nameof(comparedAtUtc));
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status));
        if (baselinePageCount is < 0 || candidatePageCount is < 0)
            throw new ArgumentOutOfRangeException(nameof(baselinePageCount));
        ValidateHash(baselineTextSha256, nameof(baselineTextSha256));
        ValidateHash(candidateTextSha256, nameof(candidateTextSha256));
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
            if (!acquisitionUri.IsAbsoluteUri ||
                !string.Equals(acquisitionUri.Scheme, scheme, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Acquisition URI scheme does not match transport.", nameof(acquisitionUri));
        }

        var copy = (segments ?? []).ToArray();
        if (copy.Any(segment => segment is null))
            throw new ArgumentException("Diff segments cannot contain null entries.", nameof(segments));
        if (status != DocumentUpdateTextComparisonStatus.Compared && copy.Length != 0)
            throw new ArgumentException("Only a completed comparison may contain diff segments.", nameof(segments));
        if (status == DocumentUpdateTextComparisonStatus.Compared &&
            (baselineEditionId is null || baselineOriginalFileId is null || baselineTextFileId is null ||
             baselineTextSha256 is null || candidateTextSha256 is null ||
             baselinePageCount is null || candidatePageCount is null || string.IsNullOrWhiteSpace(candidateExtractor)))
            throw new ArgumentException("A completed comparison must include the exact baseline files, both text fingerprints and extraction metadata.");

        Id = id ?? Guid.NewGuid();
        CandidateId = candidateId;
        ComparedAtUtc = comparedAtUtc.ToUniversalTime();
        Status = status;
        BaselineEditionId = baselineEditionId;
        BaselineOriginalFileId = baselineOriginalFileId;
        BaselineTextFileId = baselineTextFileId;
        BaselineTextSha256 = baselineTextSha256?.ToLowerInvariant();
        CandidateTextSha256 = candidateTextSha256?.ToLowerInvariant();
        BaselinePageCount = baselinePageCount;
        CandidatePageCount = candidatePageCount;
        CandidateExtractor = string.IsNullOrWhiteSpace(candidateExtractor) ? null : candidateExtractor.Trim();
        Segments = Array.AsReadOnly(copy);
        AcquisitionUri = acquisitionUri;
        Transport = transport;
        Diagnostic = string.IsNullOrWhiteSpace(diagnostic) ? null : diagnostic.Trim();
    }

    private static void ValidateHash(string? value, string name)
    {
        if (value is not null && (value.Length != 64 || !value.All(Uri.IsHexDigit)))
            throw new ArgumentException("SHA-256 must contain exactly 64 hexadecimal characters.", name);
    }

    public Guid Id { get; }
    public Guid CandidateId { get; }
    public DateTimeOffset ComparedAtUtc { get; }
    public DocumentUpdateTextComparisonStatus Status { get; }
    public Guid? BaselineEditionId { get; }
    public Guid? BaselineOriginalFileId { get; }
    public Guid? BaselineTextFileId { get; }
    public string? BaselineTextSha256 { get; }
    public string? CandidateTextSha256 { get; }
    public int? BaselinePageCount { get; }
    public int? CandidatePageCount { get; }
    public string? CandidateExtractor { get; }
    public IReadOnlyList<DocumentTextDiffSegment> Segments { get; }
    public Uri? AcquisitionUri { get; }
    public DocumentAcquisitionTransport? Transport { get; }
    public string? Diagnostic { get; }
    public bool RequiresManualVerification => Transport == DocumentAcquisitionTransport.Http;
    public int AddedFragmentCount => Segments.Count(segment => segment.Kind == DocumentTextDiffKind.Added);
    public int RemovedFragmentCount => Segments.Count(segment => segment.Kind == DocumentTextDiffKind.Removed);
    public int ChangedFragmentCount => Segments.Count(segment => segment.Kind == DocumentTextDiffKind.Changed);
}

public enum DocumentUpdateTextComparisonStatus
{
    Compared = 1,
    BaselineUnavailable = 2,
    BaselineIntegrityFailed = 3,
    BaselineTextUnavailable = 4,
    BaselineTextIntegrityFailed = 5,
    DownloadFailed = 6,
    InvalidDownload = 7,
    ExtractionFailed = 8,
    NoTextLayer = 9,
    DiffLimitExceeded = 10
}
