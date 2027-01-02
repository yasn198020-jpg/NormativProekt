using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Services.Documents;

/// <summary>
/// Records a user's explicit association between a publication candidate and an existing
/// archived edition. It never creates or modifies a document or edition.
/// </summary>
public sealed class DocumentUpdateCandidateReviewService
{
    private readonly IDocumentUpdateCandidateReviewRepository _reviews;
    private readonly IDocumentCatalogRepository _catalog;

    public DocumentUpdateCandidateReviewService(IDocumentUpdateCandidateReviewRepository reviews,
        IDocumentCatalogRepository catalog)
    {
        ArgumentNullException.ThrowIfNull(reviews);
        ArgumentNullException.ThrowIfNull(catalog);
        _reviews = reviews;
        _catalog = catalog;
    }

    public async Task<bool> ConfirmKnownEditionAsync(Guid candidateId, Guid editionId,
        CancellationToken cancellationToken = default)
    {
        if (candidateId == Guid.Empty) throw new ArgumentException("Candidate ID cannot be empty.", nameof(candidateId));
        if (editionId == Guid.Empty) throw new ArgumentException("Edition ID cannot be empty.", nameof(editionId));

        var candidate = await _reviews.GetByIdAsync(candidateId, cancellationToken)
            ?? throw new KeyNotFoundException("The publication candidate was not found.");
        if (candidate.Kind == DocumentUpdateCandidateKind.KnownPublication)
            return false;

        const int pageSize = 200;
        var found = false;
        for (var offset = 0; ; offset = checked(offset + pageSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = await _catalog.SearchAsync(null, pageSize, offset, cancellationToken);
            if (page.Any(entry => entry.Edition.Id == editionId))
            {
                found = true;
                break;
            }
            if (page.Count < pageSize) break;
        }

        if (!found)
            throw new ArgumentException("The selected edition does not exist in the local document catalog.", nameof(editionId));

        return await _reviews.ConfirmKnownEditionAsync(candidateId, editionId, DateTimeOffset.UtcNow, cancellationToken);
    }
}
