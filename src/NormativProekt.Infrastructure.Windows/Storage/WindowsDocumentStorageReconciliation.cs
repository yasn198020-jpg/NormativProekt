using System.Security.Cryptography;
using System.Text.Json;
using NormativProekt.Core.Contracts;
using NormativProekt.Infrastructure.Windows.Persistence;

namespace NormativProekt.Infrastructure.Windows.Storage;

/// <summary>
/// Describes a physical document payload that has no corresponding catalog row.
/// Metadata is optional because a process can stop after publishing the payload
/// but before publishing its metadata index.
/// </summary>
public sealed record UncatalogedDocumentFile(
    Guid Id,
    Guid EditionId,
    StoredDocumentFileKind Kind,
    long ActualLength,
    string ActualSha256,
    StoredDocumentFile? Metadata);

/// <summary>
/// Finds document payloads that exist in the file store but are not registered
/// in stored_document_files. The operation is read-only and never deletes files.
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

    public async Task<IReadOnlyList<UncatalogedDocumentFile>> FindUncatalogedFilesAsync(
        CancellationToken cancellationToken = default)
    {
        var catalogedIds = new HashSet<Guid>();
        await using (var connection = await _database.OpenConnectionAsync(cancellationToken))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT id FROM stored_document_files;";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Guid.TryParse(reader.GetString(0), out var id))
                    catalogedIds.Add(id);
                else
                    throw new InvalidDataException("The document catalog contains an invalid stored-file identifier.");
            }
        }

        if (!Directory.Exists(_paths.OriginalsDirectory) &&
            !Directory.Exists(_paths.DerivedDirectory))
            return Array.Empty<UncatalogedDocumentFile>();

        var metadataById = await ReadMetadataIndexAsync(cancellationToken);
        var result = new List<UncatalogedDocumentFile>();

        foreach (var (root, kind) in new[]
                 {
                     (_paths.OriginalsDirectory, StoredDocumentFileKind.Original),
                     (_paths.DerivedDirectory, StoredDocumentFileKind.Derived)
                 })
        {
            if (!Directory.Exists(root))
                continue;

            foreach (var contentPath in Directory.EnumerateFiles(root, "*.bin", SearchOption.AllDirectories))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var idText = Path.GetFileNameWithoutExtension(contentPath);
                if (!Guid.TryParseExact(idText, "N", out var fileId))
                    continue;

                if (catalogedIds.Contains(fileId))
                    continue;

                var editionDirectory = Directory.GetParent(contentPath);
                if (editionDirectory is null ||
                    !Guid.TryParseExact(editionDirectory.Name, "N", out var editionId))
                    continue;

                var (length, sha256) = await CalculateFileFingerprintAsync(contentPath, cancellationToken);
                metadataById.TryGetValue(fileId, out var metadata);

                // Do not trust a metadata index that points at a different payload.
                if (metadata is not null &&
                    (metadata.EditionId != editionId || metadata.Kind != kind))
                    throw new InvalidDataException(
                        $"Metadata for stored file '{fileId:N}' does not match its physical location.");

                result.Add(new UncatalogedDocumentFile(
                    fileId,
                    editionId,
                    kind,
                    length,
                    sha256,
                    metadata));
            }
        }

        return result
            .OrderBy(item => item.EditionId)
            .ThenBy(item => item.Id)
            .ToArray();
    }

    private async Task<Dictionary<Guid, StoredDocumentFile>> ReadMetadataIndexAsync(
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, StoredDocumentFile>();
        if (!Directory.Exists(_paths.MetadataDirectory))
            return result;

        foreach (var metadataPath in Directory.EnumerateFiles(
                     _paths.MetadataDirectory, "*.json", SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var stream = new FileStream(
                metadataPath, FileMode.Open, FileAccess.Read, FileShare.Read,
                81920, FileOptions.Asynchronous | FileOptions.SequentialScan);

            StoredDocumentFile? metadata;
            try
            {
                metadata = await JsonSerializer.DeserializeAsync<StoredDocumentFile>(
                    stream, cancellationToken: cancellationToken);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException(
                    $"File storage metadata '{Path.GetFileName(metadataPath)}' is corrupted.", exception);
            }

            if (metadata is null)
                throw new InvalidDataException(
                    $"File storage metadata '{Path.GetFileName(metadataPath)}' is empty.");

            if (!result.TryAdd(metadata.Id, metadata))
                throw new InvalidDataException(
                    $"Duplicate metadata exists for stored file '{metadata.Id:N}'.");
        }

        return result;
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
