using NormativProekt.Core.Domain.Documents;
namespace NormativProekt.Core.Contracts;
public interface IDocumentCandidateInspectionRepository
{
    Task AddAsync(DocumentCandidateInspection inspection, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DocumentCandidateInspection>> GetByCandidateAsync(Guid candidateId, int pageSize = 50, int offset = 0, CancellationToken cancellationToken = default);
}
