using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Contracts;

/// <summary>
/// Persists discovered publication candidates for later manual review.
/// Implementations must not create or modify normative documents or editions.
/// </summary>
public interface IDocumentUpdateCandidateRepository
{
    /// <summary>
    /// Adds a candidate. Returns false when the exact provider code and locator
    /// have already been recorded; an existing candidate is never overwritten.
    /// </summary>
    Task<bool> AddAsync(
        DocumentUpdateCandidate candidate,
        CancellationToken cancellationToken = default);

    /// <summary>Returns pending candidates in detection order using zero-based paging.</summary>
    Task<IReadOnlyList<DocumentUpdateCandidate>> GetPendingAsync(
        int pageSize = 50,
        int offset = 0,
        CancellationToken cancellationToken = default);
}
