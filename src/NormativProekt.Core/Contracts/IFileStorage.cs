namespace NormativProekt.Core.Contracts;

/// <summary>
/// Identifies the role of a file stored for a normative document edition.
/// </summary>
public enum StoredDocumentFileKind
{
    /// <summary>
    /// The unmodified source file obtained for the document edition.
    /// </summary>
    Original = 1,

    /// <summary>
    /// A file derived from the source edition, such as extracted or converted content.
    /// </summary>
    Derived = 2
}

/// <summary>
/// Immutable metadata for a file held by a platform-specific file store.
/// Physical storage paths are deliberately not exposed.
/// </summary>
public sealed record StoredDocumentFile
{
    public StoredDocumentFile(
        Guid id,
        Guid editionId,
        StoredDocumentFileKind kind,
        string fileName,
        string mediaType,
        long length,
        string sha256,
        DateTimeOffset storedAtUtc)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("File identifier cannot be empty.", nameof(id));
        }

        if (editionId == Guid.Empty)
        {
            throw new ArgumentException("Edition identifier cannot be empty.", nameof(editionId));
        }

        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (fileName.IndexOfAny(['/', '\\']) >= 0 || fileName is "." or "..")
        {
            throw new ArgumentException("File name must not contain a directory path.", nameof(fileName));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(mediaType);
        if (length < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sha256);
        if (sha256.Length != 64 || !sha256.All(Uri.IsHexDigit))
        {
            throw new ArgumentException("SHA-256 must contain exactly 64 hexadecimal characters.", nameof(sha256));
        }

        if (storedAtUtc == default)
        {
            throw new ArgumentOutOfRangeException(nameof(storedAtUtc));
        }

        Id = id;
        EditionId = editionId;
        Kind = kind;
        FileName = fileName.Trim();
        MediaType = mediaType.Trim();
        Length = length;
        Sha256 = sha256.ToLowerInvariant();
        StoredAtUtc = storedAtUtc.ToUniversalTime();
    }

    /// <summary>
    /// Stable identifier used to address the stored file without exposing its path.
    /// </summary>
    public Guid Id { get; }

    public Guid EditionId { get; }

    public StoredDocumentFileKind Kind { get; }

    /// <summary>
    /// Original display name only; this is not a storage path.
    /// </summary>
    public string FileName { get; }

    /// <summary>
    /// Media type supplied by the caller, for example application/pdf.
    /// </summary>
    public string MediaType { get; }

    /// <summary>
    /// File size in bytes.
    /// </summary>
    public long Length { get; }

    /// <summary>
    /// SHA-256 of the exact stored bytes, represented as 64 lowercase hexadecimal characters.
    /// </summary>
    public string Sha256 { get; }

    public DateTimeOffset StoredAtUtc { get; }
}

/// <summary>
/// Platform-independent contract for immutable document-file storage.
/// Implementations provide platform-specific physical storage.
/// </summary>
/// <remarks>
/// Stored files are append-only through this contract: an existing file is never replaced
/// and this contract exposes no delete operation. Implementations must preserve the exact
/// input bytes and calculate SHA-256 from the bytes actually stored.
/// The caller retains ownership of the input stream. The caller owns and must dispose
/// every stream returned by <see cref="OpenReadAsync"/>.
/// </remarks>
public interface IFileStorage
{
    /// <summary>
    /// Stores an original source file for one document edition.
    /// If an original is already stored for the edition, the implementation must reject
    /// the operation and preserve the existing file unchanged.
    /// </summary>
    Task<StoredDocumentFile> StoreOriginalAsync(
        Guid editionId,
        string fileName,
        string mediaType,
        Stream content,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores a derived file associated with one document edition.
    /// A new version is stored as a separate file rather than replacing an existing one.
    /// </summary>
    Task<StoredDocumentFile> StoreDerivedAsync(
        Guid editionId,
        string fileName,
        string mediaType,
        Stream content,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns metadata for a stored file, or null when the identifier is not found.
    /// </summary>
    Task<StoredDocumentFile?> GetMetadataAsync(
        Guid fileId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens a stored file for reading. The returned stream is owned by the caller.
    /// Implementations should throw <see cref="FileNotFoundException"/> when the file is absent.
    /// </summary>
    Task<Stream> OpenReadAsync(
        Guid fileId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Recalculates the stored byte length and SHA-256 and compares them with the
    /// immutable metadata recorded at acquisition time. Returns false when the file
    /// or its metadata is missing, or when the stored bytes do not match.
    /// Invalid metadata is reported as an exception rather than treated as a match.
    /// </summary>
    Task<bool> VerifyIntegrityAsync(
        Guid fileId,
        CancellationToken cancellationToken = default);
}
