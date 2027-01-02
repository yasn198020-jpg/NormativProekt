using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Contracts;

/// <summary>Reads the latest successful extracted-text artifact for an exact archived original.</summary>
public interface IDocumentTextExtractionRepository
{
    Task<ArchivedPdfTextExtraction?> GetLatestSuccessfulAsync(
        Guid originalFileId,
        CancellationToken cancellationToken = default);
}
