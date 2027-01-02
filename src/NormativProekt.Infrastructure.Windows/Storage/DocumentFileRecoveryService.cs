using NormativProekt.Core.Contracts;

namespace NormativProekt.Infrastructure.Windows.Storage;

public enum DocumentFileRecoveryStatus
{
    Recovered = 1,
    RequiresReview = 2,
    EditionNotFound = 3,
    AlreadyRegistered = 4,
    OriginalAlreadyRegistered = 5
}

public sealed record DocumentFileRecoveryResult(
    Guid FileId,
    DocumentFileRecoveryStatus Status,
    string Reason);

/// <summary>
/// Performs a fresh metadata and byte-integrity check before registering an orphan file.
/// No file or metadata is created, replaced, or deleted by this service.
/// </summary>
public sealed class DocumentFileRecoveryService
{
    private readonly IFileStorage _fileStorage;
    private readonly IDocumentFileRecoveryRepository _repository;

    public DocumentFileRecoveryService(
        IFileStorage fileStorage,
        IDocumentFileRecoveryRepository repository)
    {
        ArgumentNullException.ThrowIfNull(fileStorage);
        ArgumentNullException.ThrowIfNull(repository);
        _fileStorage = fileStorage;
        _repository = repository;
    }

    public async Task<DocumentFileRecoveryResult> RecoverAsync(
        UncatalogedDocumentFile candidate,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        if (candidate.Metadata is null)
            return Result(candidate, DocumentFileRecoveryStatus.RequiresReview,
                "Отсутствуют метаданные файла. Автоматическое восстановление невозможно.");

        var metadata = await _fileStorage.GetMetadataAsync(candidate.Id, cancellationToken);
        if (metadata is null || metadata != candidate.Metadata ||
            metadata.Id != candidate.Id ||
            metadata.EditionId != candidate.EditionId ||
            metadata.Kind != candidate.Kind)
            return Result(candidate, DocumentFileRecoveryStatus.RequiresReview,
                "Метаданные изменились или не соответствуют найденному файлу. Требуется ручная проверка.");

        if (metadata.Length != candidate.ActualLength ||
            !string.Equals(metadata.Sha256, candidate.ActualSha256, StringComparison.Ordinal))
            return Result(candidate, DocumentFileRecoveryStatus.RequiresReview,
                "Размер или SHA-256 файла не совпадает с метаданными. Регистрация запрещена.");

        if (!await _fileStorage.VerifyIntegrityAsync(candidate.Id, cancellationToken))
            return Result(candidate, DocumentFileRecoveryStatus.RequiresReview,
                "Повторная проверка целостности не пройдена. Регистрация запрещена.");

        var registration = await _repository.RegisterAsync(metadata, cancellationToken);
        return registration switch
        {
            DocumentFileRecoveryRegistrationResult.Registered =>
                Result(candidate, DocumentFileRecoveryStatus.Recovered,
                    "Запись файла восстановлена в локальном каталоге."),
            DocumentFileRecoveryRegistrationResult.EditionNotFound =>
                Result(candidate, DocumentFileRecoveryStatus.EditionNotFound,
                    "Редакция документа отсутствует в каталоге. Сначала требуется ручное восстановление редакции."),
            DocumentFileRecoveryRegistrationResult.FileAlreadyRegistered =>
                Result(candidate, DocumentFileRecoveryStatus.AlreadyRegistered,
                    "Файл уже зарегистрирован в каталоге."),
            DocumentFileRecoveryRegistrationResult.OriginalAlreadyRegistered =>
                Result(candidate, DocumentFileRecoveryStatus.OriginalAlreadyRegistered,
                    "Для этой редакции уже зарегистрирован оригинал."),
            _ => throw new ArgumentOutOfRangeException(nameof(registration))
        };
    }

    private static DocumentFileRecoveryResult Result(
        UncatalogedDocumentFile candidate,
        DocumentFileRecoveryStatus status,
        string reason) => new(candidate.Id, status, reason);
}
