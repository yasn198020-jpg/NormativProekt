using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Contracts;

/// <summary>Append-only history of extracted-text comparisons for publication candidates.</summary>
public interface IDocumentUpdateTextComparisonRepository
{
    Task AddAsync(DocumentUpdateTextComparison comparison, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DocumentUpdateTextComparison>> GetByCandidateAsync(
        Guid candidateId,
        int pageSize = 50,
        int offset = 0,
        CancellationToken cancellationToken = default);
}
