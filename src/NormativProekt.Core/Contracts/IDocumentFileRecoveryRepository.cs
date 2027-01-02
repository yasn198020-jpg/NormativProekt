namespace NormativProekt.Core.Contracts;

/// <summary>
/// Registers an already stored file in the catalog after physical integrity has been checked.
/// Implementations must not modify the physical file or its metadata.
/// </summary>
public interface IDocumentFileRecoveryRepository
{
    Task<DocumentFileRecoveryRegistrationResult> RegisterAsync(
        StoredDocumentFile file,
        CancellationToken cancellationToken = default);
}

public enum DocumentFileRecoveryRegistrationResult
{
    Registered = 1,
    EditionNotFound = 2,
    FileAlreadyRegistered = 3,
    OriginalAlreadyRegistered = 4
}
