using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Infrastructure.Windows.Documents;

/// <summary>
/// Coordinates immutable file storage with transactional catalog persistence.
/// Filesystem and SQLite cannot share one atomic transaction; if catalog persistence
/// fails, the exception exposes the already stored file metadata for reconciliation.
/// </summary>
public sealed class DocumentArchiveService
{
    private readonly IFileStorage _fileStorage;
    private readonly IDocumentAcquisitionRepository _repository;

    public DocumentArchiveService(IFileStorage fileStorage, IDocumentAcquisitionRepository repository)
    {
        ArgumentNullException.ThrowIfNull(fileStorage);
        ArgumentNullException.ThrowIfNull(repository);
        _fileStorage = fileStorage;
        _repository = repository;
    }

    public async Task<StoredDocumentFile> StoreOriginalAsync(
        NormativeDocument document,
        DocumentEdition edition,
        RegulatoryDocumentSourceInfo sourceInfo,
        RegulatoryDocumentReference reference,
        RegulatoryDocumentDownload download,
        DateTimeOffset retrievedAtUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(edition);
        ArgumentNullException.ThrowIfNull(sourceInfo);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(download);

        if (!string.Equals(reference.SourceCode, sourceInfo.Code, StringComparison.Ordinal))
            throw new ArgumentException("The document reference belongs to a different source.", nameof(reference));
        if (edition.DocumentId != document.Id)
            throw new ArgumentException("The edition does not belong to the supplied document.", nameof(edition));

        var storedFile = await _fileStorage.StoreOriginalAsync(
            edition.Id, download.FileName, download.MediaType, download.Content, cancellationToken);

        if (download.ContentLength is not null && download.ContentLength.Value != storedFile.Length)
            throw new DocumentArchivePersistenceException(
                storedFile,
                "The downloaded byte length does not match the provider's declared content length.",
                new InvalidDataException("Downloaded content length mismatch."));

        var source = new DocumentSource(
            edition.Id, reference.Locator, sourceInfo.SourceType, retrievedAtUtc,
            storedFile.Sha256, SourceVerificationStatus.PendingReview,
            acquisitionUri: download.SourceUri, transport: download.Transport);

        try
        {
            await _repository.SaveAcquiredEditionAsync(document, edition, source, storedFile, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new DocumentArchivePersistenceException(
                storedFile,
                "The original file was stored, but its catalog metadata could not be committed. The file is preserved and requires reconciliation.",
                exception);
        }

        return storedFile;
    }
}

/// <summary>File bytes were stored, but the catalog could not be committed. StoredFile identifies the file for reconciliation.</summary>
public sealed class DocumentArchivePersistenceException : Exception
{
    public DocumentArchivePersistenceException(StoredDocumentFile storedFile, string message, Exception innerException)
        : base(message, innerException)
    {
        ArgumentNullException.ThrowIfNull(storedFile);
        StoredFile = storedFile;
    }

    public StoredDocumentFile StoredFile { get; }
}
