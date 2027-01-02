namespace NormativProekt.Infrastructure.Windows.Storage;

public interface ICandidatePdfStorage
{
    Task<string> StoreAsync(Guid candidateId, Guid artifactId, Stream content, CancellationToken cancellationToken = default);
    Task<Stream> OpenReadAsync(Guid candidateId, Guid artifactId, CancellationToken cancellationToken = default);
    Task<bool> VerifyIntegrityAsync(Guid candidateId, Guid artifactId, long expectedLength, string expectedSha256, CancellationToken cancellationToken = default);
}
