using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Contracts;

/// <summary>
/// Persists the catalog records created when an original document edition is acquired.
/// Implementations write document, edition, source provenance and file metadata in one database transaction.
/// </summary>
public interface IDocumentAcquisitionRepository
{
    Task SaveAcquiredEditionAsync(
        NormativeDocument document,
        DocumentEdition edition,
        DocumentSource source,
        StoredDocumentFile originalFile,
        CancellationToken cancellationToken = default);
}
