namespace NormativProekt.Core.Domain.Documents;

/// <summary>
/// Immutable metadata for one downloaded PDF candidate. Candidate artifacts are not archived originals.
/// </summary>
public sealed class DocumentCandidateArtifact
{
    public DocumentCandidateArtifact(Guid candidateId, DateTimeOffset createdAtUtc, string originalFileName,
        string mediaType, long length, string sha256, Uri sourceUri, DocumentAcquisitionTransport transport,
        Guid? id = null)
    {
        if (candidateId == Guid.Empty) throw new ArgumentException("Candidate identifier cannot be empty.", nameof(candidateId));
        if (createdAtUtc == default) throw new ArgumentOutOfRangeException(nameof(createdAtUtc));
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaType);
        if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
        if (sha256 is null || sha256.Length != 64 || sha256.Any(c => !Uri.IsHexDigit(c)))
            throw new ArgumentException("SHA-256 must contain exactly 64 hexadecimal characters.", nameof(sha256));
        ArgumentNullException.ThrowIfNull(sourceUri);
        if (!sourceUri.IsAbsoluteUri || sourceUri.Scheme is not ("http" or "https"))
            throw new ArgumentException("Source URI must be an absolute HTTP(S) URI.", nameof(sourceUri));
        if (!Enum.IsDefined(transport)) throw new ArgumentOutOfRangeException(nameof(transport));
        var expectedScheme = transport == DocumentAcquisitionTransport.Https ? Uri.UriSchemeHttps : Uri.UriSchemeHttp;
        if (!string.Equals(sourceUri.Scheme, expectedScheme, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Source URI scheme does not match acquisition transport.", nameof(sourceUri));
        if (id == Guid.Empty) throw new ArgumentException("Artifact identifier cannot be empty.", nameof(id));

        Id = id ?? Guid.NewGuid();
        CandidateId = candidateId;
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        OriginalFileName = Path.GetFileName(originalFileName.Trim());
        MediaType = mediaType.Trim();
        Length = length;
        Sha256 = sha256.ToLowerInvariant();
        SourceUri = sourceUri;
        Transport = transport;
    }

    public Guid Id { get; }
    public Guid CandidateId { get; }
    public DateTimeOffset CreatedAtUtc { get; }
    public string OriginalFileName { get; }
    public string MediaType { get; }
    public long Length { get; }
    public string Sha256 { get; }
    public Uri SourceUri { get; }
    public DocumentAcquisitionTransport Transport { get; }
}
