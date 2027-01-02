using System.Security.Cryptography;
using System.Text.Json;
using NormativProekt.Core.Contracts;
using NormativProekt.Infrastructure.Windows.Persistence;

namespace NormativProekt.Infrastructure.Windows.Storage;

public sealed record UncatalogedDocumentFile(
    Guid Id,
    Guid EditionId,
    StoredDocumentFileKind Kind,
    long ActualLength,
    string ActualSha256,
    StoredDocumentFile? Metadata);

public enum DocumentStorageIssueKind
{
    UnexpectedPayloadPath,
    TemporaryPayloadArtifact,
    UnexpectedMetadataFile,
    InvalidMetadataFileName,
    CorruptedMetadata,
    EmptyMetadata,
    MetadataFileNameMismatch,
    DuplicateMetadata,
    MetadataWithoutPayload,
    PayloadWithoutMetadata,
    PayloadPathMismatch,
    PayloadIntegrityMismatch,
    CatalogEntryWithoutMetadata,
    CatalogMetadataMismatch,
    UnreadablePayload,
    UnreadableMetadata
}

public sealed record DocumentStorageIssue(
    DocumentStorageIssueKind Kind,
    string Path,
    string Description,
    Guid? FileId = null,
    Guid? EditionId = null);

public sealed record DocumentStorageReconciliationReport(
    IReadOnlyList<UncatalogedDocumentFile> UncatalogedFiles,
    IReadOnlyList<DocumentStorageIssue> Issues);

/// <summary>
/// Performs a read-only comparison of document payloads, JSON metadata and SQLite
/// file records. Findings are diagnostic only; this service never changes stored data.
/// </summary>
public sealed class WindowsDocumentStorageReconciliation
{
    private readonly WindowsStoragePaths _paths;
    private readonly WindowsSqliteDatabase _database;

    public WindowsDocumentStorageReconciliation(
        WindowsStoragePaths paths,
        WindowsSqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(database);
        _paths = paths;
        _database = database;
    }

    /// <summary>
    /// Backward-compatible view of recoverable candidates. Use InspectAsync to
    /// receive anomalies that require manual review as well.
    /// </summary>
    public async Task<IReadOnlyList<UncatalogedDocumentFile>> FindUncatalogedFilesAsync(
        CancellationToken cancellationToken = default)
    {
        var report = await InspectAsync(cancellationToken);
        return report.UncatalogedFiles;
    }

    public async Task<DocumentStorageReconciliationReport> InspectAsync(
        CancellationToken cancellationToken = default)
    {
        var catalogedFiles = await ReadCatalogedFilesAsync(cancellationToken);
        var catalogedIds = catalogedFiles.Keys.ToHashSet();
        var issues = new List<DocumentStorageIssue>();
        var candidates = new List<UncatalogedDocumentFile>();
        var unusableMetadataIds = new HashSet<Guid>();
        var metadataById = await ReadMetadataIndexAsync(
            issues, unusableMetadataIds, cancellationToken);

        InspectMetadataWithoutPayload(metadataById, issues, cancellationToken);
        InspectCatalogMetadata(catalogedFiles, metadataById, issues, cancellationToken);

        foreach (var (root, kind) in new[]
                 {
                     (_paths.OriginalsDirectory, StoredDocumentFileKind.Original),
                     (_paths.DerivedDirectory, StoredDocumentFileKind.Derived)
                 })
        {
            if (!Directory.Exists(root))
                continue;

            foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var name = Path.GetFileName(path);

                if (name.Equals(".original.lock", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(new DocumentStorageIssue(
                        DocumentStorageIssueKind.TemporaryPayloadArtifact,
                        path,
                        "Обнаружен временный файл, оставшийся в каталоге хранилища."));
                    continue;
                }

                if (!TryParsePayloadPath(root, path, out var editionId, out var fileId))
                {
                    issues.Add(new DocumentStorageIssue(
                        DocumentStorageIssueKind.UnexpectedPayloadPath,
                        path,
                        "Файл находится не по ожидаемому пути <редакция GUID>/<файл GUID>.bin."));
                    continue;
                }

                (long Length, string Sha256) fingerprint;
                try
                {
                    fingerprint = await CalculateFileFingerprintAsync(path, cancellationToken);
                }
                catch (Exception exception) when (
                    exception is IOException or UnauthorizedAccessException)
                {
                    issues.Add(new DocumentStorageIssue(
                        DocumentStorageIssueKind.UnreadablePayload,
                        path,
                        $"Не удалось прочитать файл: {exception.Message}",
                        fileId,
                        editionId));
                    continue;
                }

                metadataById.TryGetValue(fileId, out var metadata);
                if (metadata is null || unusableMetadataIds.Contains(fileId))
                {
                    issues.Add(new DocumentStorageIssue(
                        DocumentStorageIssueKind.PayloadWithoutMetadata,
                        path,
                        "Для физического файла не найден корректный JSON-файл метаданных.",
                        fileId,
                        editionId));

                    if (!catalogedIds.Contains(fileId))
                    {
                        candidates.Add(new UncatalogedDocumentFile(
                            fileId, editionId, kind,
                            fingerprint.Length, fingerprint.Sha256, null));
                    }

                    continue;
                }

                var expectedPath = TryGetExpectedContentPath(metadata);
                if (metadata.Id != fileId ||
                    metadata.EditionId != editionId ||
                    metadata.Kind != kind ||
                    expectedPath is null ||
                    !Path.GetFullPath(expectedPath).Equals(
                        Path.GetFullPath(path),
                        StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(new DocumentStorageIssue(
                        DocumentStorageIssueKind.PayloadPathMismatch,
                        path,
                        "Путь физического файла не соответствует идентификаторам и типу из JSON-метаданных.",
                        fileId,
                        editionId));
                    continue;
                }

                var integrityMatches =
                    fingerprint.Length == metadata.Length &&
                    string.Equals(fingerprint.Sha256, metadata.Sha256, StringComparison.Ordinal);

                if (!integrityMatches)
                {
                    issues.Add(new DocumentStorageIssue(
                        DocumentStorageIssueKind.PayloadIntegrityMismatch,
                        path,
                        "Фактические длина или SHA-256 не совпадают с JSON-метаданными.",
                        fileId,
                        editionId));
                    continue;
                }

                if (!catalogedIds.Contains(fileId))
                {
                    candidates.Add(new UncatalogedDocumentFile(
                        fileId,
                        editionId,
                        kind,
                        fingerprint.Length,
                        fingerprint.Sha256,
                        metadata));
                }
            }
        }

        foreach (var catalogedId in catalogedIds)
        {
            if (!metadataById.ContainsKey(catalogedId))
            {
                issues.Add(new DocumentStorageIssue(
                    DocumentStorageIssueKind.CatalogEntryWithoutMetadata,
                    _paths.MetadataDirectory,
                    "В SQLite есть запись файла, но корректные JSON-метаданные не найдены.",
                    catalogedId));
            }
        }

        return new DocumentStorageReconciliationReport(
            candidates.OrderBy(item => item.EditionId).ThenBy(item => item.Id).ToArray(),
            issues.OrderBy(item => item.Kind).ThenBy(item => item.Path, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    private sealed record CatalogedDocumentFile(
        Guid Id,
        Guid EditionId,
        int Kind,
        string FileName,
        string MediaType,
        long Length,
        string Sha256,
        string StoredAtUtc);

    private async Task<Dictionary<Guid, CatalogedDocumentFile>> ReadCatalogedFilesAsync(
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, CatalogedDocumentFile>();
        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, edition_id, kind, file_name, media_type, length, sha256, stored_at_utc
            FROM stored_document_files;
            """;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Guid.TryParse(reader.GetString(0), out var id) ||
                !Guid.TryParse(reader.GetString(1), out var editionId))
                throw new InvalidDataException(
                    "The document catalog contains an invalid stored-file or edition identifier.");

            result.Add(id, new CatalogedDocumentFile(
                id,
                editionId,
                reader.GetInt32(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetInt64(5),
                reader.GetString(6),
                reader.GetString(7)));
        }

        return result;
    }

    private static void InspectCatalogMetadata(
        IReadOnlyDictionary<Guid, CatalogedDocumentFile> catalogedFiles,
        IReadOnlyDictionary<Guid, StoredDocumentFile> metadataById,
        List<DocumentStorageIssue> issues,
        CancellationToken cancellationToken)
    {
        foreach (var (fileId, cataloged) in catalogedFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!metadataById.TryGetValue(fileId, out var metadata))
                continue;

            var timestampMatches =
                DateTimeOffset.TryParse(
                    cataloged.StoredAtUtc,
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind,
                    out var catalogedTimestamp) &&
                catalogedTimestamp == metadata.StoredAtUtc;

            if (cataloged.EditionId != metadata.EditionId ||
                cataloged.Kind != (int)metadata.Kind ||
                !string.Equals(cataloged.FileName, metadata.FileName, StringComparison.Ordinal) ||
                !string.Equals(cataloged.MediaType, metadata.MediaType, StringComparison.Ordinal) ||
                cataloged.Length != metadata.Length ||
                !string.Equals(cataloged.Sha256, metadata.Sha256, StringComparison.Ordinal) ||
                !timestampMatches)
            {
                issues.Add(new DocumentStorageIssue(
                    DocumentStorageIssueKind.CatalogMetadataMismatch,
                    fileId.ToString("N"),
                    "Запись stored_document_files в SQLite не совпадает с JSON-метаданными.",
                    fileId,
                    metadata.EditionId));
            }
        }
    }

    private async Task<Dictionary<Guid, StoredDocumentFile>> ReadMetadataIndexAsync(
        List<DocumentStorageIssue> issues,
        HashSet<Guid> unusableMetadataIds,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, StoredDocumentFile>();
        var seenMetadataIds = new HashSet<Guid>();
        if (!Directory.Exists(_paths.MetadataDirectory))
            return result;

        foreach (var path in Directory.EnumerateFiles(
                     _paths.MetadataDirectory, "*", SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = Path.GetFileName(path);

            if (!name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                issues.Add(new DocumentStorageIssue(
                    name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)
                        ? DocumentStorageIssueKind.TemporaryPayloadArtifact
                        : DocumentStorageIssueKind.UnexpectedMetadataFile,
                    path,
                    "В каталоге JSON-метаданных найден файл неожиданного типа."));
                continue;
            }

            var stem = Path.GetFileNameWithoutExtension(name);
            var hasFileNameId = Guid.TryParseExact(stem, "N", out var fileNameId);
            if (!hasFileNameId)
            {
                issues.Add(new DocumentStorageIssue(
                    DocumentStorageIssueKind.InvalidMetadataFileName,
                    path,
                    "Имя JSON-файла метаданных не содержит GUID в формате N."));
            }

            StoredDocumentFile? metadata;
            try
            {
                await using var stream = new FileStream(
                    path, FileMode.Open, FileAccess.Read, FileShare.Read,
                    81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
                metadata = await JsonSerializer.DeserializeAsync<StoredDocumentFile>(
                    stream, cancellationToken: cancellationToken);
            }
            catch (JsonException exception)
            {
                issues.Add(new DocumentStorageIssue(
                    DocumentStorageIssueKind.CorruptedMetadata,
                    path,
                    $"JSON метаданных повреждён: {exception.Message}",
                    hasFileNameId ? fileNameId : null));
                if (hasFileNameId)
                    unusableMetadataIds.Add(fileNameId);
                continue;
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException)
            {
                issues.Add(new DocumentStorageIssue(
                    DocumentStorageIssueKind.UnreadableMetadata,
                    path,
                    $"Не удалось прочитать метаданные: {exception.Message}",
                    hasFileNameId ? fileNameId : null));
                if (hasFileNameId)
                    unusableMetadataIds.Add(fileNameId);
                continue;
            }

            if (metadata is null)
            {
                issues.Add(new DocumentStorageIssue(
                    DocumentStorageIssueKind.EmptyMetadata,
                    path,
                    "JSON-файл не содержит объекта метаданных.",
                    hasFileNameId ? fileNameId : null));
                if (hasFileNameId)
                    unusableMetadataIds.Add(fileNameId);
                continue;
            }

            if (!seenMetadataIds.Add(metadata.Id))
            {
                issues.Add(new DocumentStorageIssue(
                    DocumentStorageIssueKind.DuplicateMetadata,
                    path,
                    "Несколько JSON-файлов содержат один и тот же идентификатор файла.",
                    metadata.Id,
                    metadata.EditionId));
                result.Remove(metadata.Id);
                unusableMetadataIds.Add(metadata.Id);
                continue;
            }

            if (!hasFileNameId || metadata.Id != fileNameId)
            {
                issues.Add(new DocumentStorageIssue(
                    DocumentStorageIssueKind.MetadataFileNameMismatch,
                    path,
                    "GUID в имени JSON-файла не совпадает с идентификатором внутри метаданных.",
                    metadata.Id,
                    metadata.EditionId));
                unusableMetadataIds.Add(metadata.Id);
                if (hasFileNameId)
                    unusableMetadataIds.Add(fileNameId);
                continue;
            }

            if (!Enum.IsDefined(metadata.Kind) || metadata.Id == Guid.Empty ||
                metadata.EditionId == Guid.Empty)
            {
                issues.Add(new DocumentStorageIssue(
                    DocumentStorageIssueKind.CorruptedMetadata,
                    path,
                    "Метаданные содержат пустые идентификаторы или неизвестный тип файла.",
                    metadata.Id,
                    metadata.EditionId));
                unusableMetadataIds.Add(metadata.Id);
                continue;
            }

            if (unusableMetadataIds.Contains(metadata.Id))
                continue;

            if (!result.TryAdd(metadata.Id, metadata))
            {
                issues.Add(new DocumentStorageIssue(
                    DocumentStorageIssueKind.DuplicateMetadata,
                    path,
                    "Несколько JSON-файлов содержат один и тот же идентификатор файла.",
                    metadata.Id,
                    metadata.EditionId));
                result.Remove(metadata.Id);
                unusableMetadataIds.Add(metadata.Id);
            }
        }

        return result;
    }

    private void InspectMetadataWithoutPayload(
        IReadOnlyDictionary<Guid, StoredDocumentFile> metadataById,
        List<DocumentStorageIssue> issues,
        CancellationToken cancellationToken)
    {
        foreach (var metadata in metadataById.Values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var expectedPath = TryGetExpectedContentPath(metadata);
            if (expectedPath is null || !File.Exists(expectedPath))
            {
                issues.Add(new DocumentStorageIssue(
                    DocumentStorageIssueKind.MetadataWithoutPayload,
                    expectedPath ?? _paths.MetadataDirectory,
                    "JSON-метаданные существуют, но соответствующий физический файл не найден.",
                    metadata.Id,
                    metadata.EditionId));
            }
        }
    }

    private string? TryGetExpectedContentPath(StoredDocumentFile metadata)
    {
        try
        {
            var directory = _paths.GetEditionDirectory(metadata.Kind, metadata.EditionId);
            return Path.Combine(directory, $"{metadata.Id:N}.bin");
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static bool TryParsePayloadPath(
        string root,
        string path,
        out Guid editionId,
        out Guid fileId)
    {
        editionId = Guid.Empty;
        fileId = Guid.Empty;
        var relative = Path.GetRelativePath(root, path);
        var parts = relative.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length != 2 ||
            !Guid.TryParseExact(parts[0], "N", out editionId))
            return false;

        var fileName = parts[1];
        if (!fileName.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
            return false;

        return Guid.TryParseExact(Path.GetFileNameWithoutExtension(fileName), "N", out fileId);
    }

    private static async Task<(long Length, string Sha256)> CalculateFileFingerprintAsync(
        string path,
        CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read,
            81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        long length = 0;

        while (true)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(), cancellationToken);
            if (read == 0)
                break;
            hash.AppendData(buffer, 0, read);
            length = checked(length + read);
        }

        return (length, Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
    }
}
