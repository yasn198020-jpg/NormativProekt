using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Contracts;

/// <summary>Append-only history of content checks for discovered publication candidates.</summary>
public interface IDocumentUpdateContentCheckRepository
{
    Task AddAsync(DocumentUpdateContentCheck check, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DocumentUpdateContentCheck>> GetByCandidateAsync(
        Guid candidateId, int pageSize = 50, int offset = 0, CancellationToken cancellationToken = default);
}
