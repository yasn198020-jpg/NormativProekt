using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Contracts;

/// <summary>Append-only catalog of downloaded PDF candidate artifacts.</summary>
public interface IDocumentCandidateArtifactRepository
{
    Task AddAsync(DocumentCandidateArtifact artifact, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DocumentCandidateArtifact>> GetByCandidateAsync(
        Guid candidateId, int pageSize = 50, int offset = 0, CancellationToken cancellationToken = default);
    Task<DocumentCandidateArtifact?> GetByIdAsync(Guid artifactId, CancellationToken cancellationToken = default);
}
