namespace NormativProekt.Core.Contracts;

/// <summary>Storage for immutable downloaded publication candidates, separate from archived originals.</summary>
public interface ICandidatePdfStorage
{
    Task<string> StoreAsync(Guid candidateId, Guid artifactId, Stream content, CancellationToken cancellationToken = default);
    Task<Stream> OpenReadAsync(Guid candidateId, Guid artifactId, CancellationToken cancellationToken = default);
    Task DeleteUnregisteredAsync(Guid candidateId, Guid artifactId, CancellationToken cancellationToken = default);\n    Task<bool> VerifyIntegrityAsync(Guid candidateId, Guid artifactId, long expectedLength, string expectedSha256, CancellationToken cancellationToken = default);
}
