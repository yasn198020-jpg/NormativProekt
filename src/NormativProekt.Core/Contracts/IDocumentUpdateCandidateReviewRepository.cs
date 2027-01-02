using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Contracts;

/// <summary>
/// Append-only manual decisions that associate a discovered publication with an archived edition.
/// A confirmation records a human decision; it does not certify legal validity or applicability.
/// </summary>
public interface IDocumentUpdateCandidateReviewRepository
{
    Task<DocumentUpdateCandidate?> GetByIdAsync(Guid candidateId, CancellationToken cancellationToken = default);

    /// <summary>Returns false if this candidate already has a recorded manual decision.</summary>
    Task<bool> ConfirmKnownEditionAsync(Guid candidateId, Guid editionId, DateTimeOffset confirmedAtUtc,
        CancellationToken cancellationToken = default);
}
