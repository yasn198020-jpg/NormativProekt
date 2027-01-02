using System.Buffers;
using System.Security.Cryptography;
using System.Text.Json;
using NormativProekt.Core.Contracts;

namespace NormativProekt.Infrastructure.Windows.Storage;

/// <summary>
/// File-system implementation of the platform-independent document file storage contract.
/// File bytes and a small metadata index are persisted under the Windows local data root.
/// </summary>
public sealed class WindowsFileStorage : IFileStorage
{
    private const int BufferSize = 81_920;

    private static readonly JsonSerializerOptions MetadataJsonOptions = new()
    {
        WriteIndented = false
    };

    private readonly WindowsStoragePaths _paths;

    public WindowsFileStorage(WindowsStoragePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;
    }

    public Task<StoredDocumentFile> StoreOriginalAsync(
        Guid editionId,
        string fileName,
        string mediaType,
        Stream content,
        CancellationToken cancellationToken = default) =>
        StoreAsync(
            editionId,
            StoredDocumentFileKind.Original,
            fileName,
            mediaType,
            content,
            cancellationToken);

    public Task<StoredDocumentFile> StoreDerivedAsync(
        Guid editionId,
        string fileName,
        string mediaType,
        Stream content,
        CancellationToken cancellationToken = default) =>
        StoreAsync(
            editionId,
            StoredDocumentFileKind.Derived,
            fileName,
            mediaType,
            content,
            cancellationToken);

    public async Task<StoredDocumentFile?> GetMetadataAsync(
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (fileId == Guid.Empty)
        {
            return null;
        }

        var metadataPath = GetMetadataPath(fileId);
        if (!File.Exists(metadataPath))
        {
            return null;
        }

        await using var metadataStream = new FileStream(
            metadataPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        var metadata = await JsonSerializer.DeserializeAsync<StoredDocumentFile>(
            metadataStream,
            MetadataJsonOptions,
            cancellationToken);

        if (metadata is null || metadata.Id != fileId)
        {
            throw new InvalidDataException(
                $"Stored file metadata '{fileId:N}' is invalid.");
        }

        return metadata;
    }

    public async Task<Stream> OpenReadAsync(
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        var metadata = await GetMetadataAsync(fileId, cancellationToken);
        if (metadata is null)
        {
            throw new FileNotFoundException(
                $"Stored document file '{fileId:N}' was not found.");
        }

        var filePath = GetContentPath(metadata);
        return new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
    }

    public async Task<bool> VerifyIntegrityAsync(
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        var metadata = await GetMetadataAsync(fileId, cancellationToken);
        if (metadata is null)
        {
            return false;
        }

        var contentPath = GetContentPath(metadata);
        if (!File.Exists(contentPath))
        {
            return false;
        }

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        long length = 0;

        try
        {
            await using var input = new FileStream(
                contentPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                BufferSize,
                FileOptions.Asynchronous | FileOptions.SequentialScan);

            while (true)
            {
                var bytesRead = await input.ReadAsync(
                    buffer.AsMemory(0, BufferSize),
                    cancellationToken);
                if (bytesRead == 0)
                {
                    break;
                }

                hash.AppendData(buffer, 0, bytesRead);
                length = checked(length + bytesRead);
            }
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }

        var actualSha256 = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
        return length == metadata.Length &&
               string.Equals(actualSha256, metadata.Sha256, StringComparison.Ordinal);
    }

    private async Task<StoredDocumentFile> StoreAsync(
        Guid editionId,
        StoredDocumentFileKind kind,
        string fileName,
        string mediaType,
        Stream content,
        CancellationToken cancellationToken)
    {
        ValidateInput(editionId, fileName, mediaType, content);
        cancellationToken.ThrowIfCancellationRequested();

        _paths.EnsureFileStorageDirectories();

        var editionDirectory = _paths.GetEditionDirectory(kind, editionId);
        Directory.CreateDirectory(editionDirectory);

        FileStream? editionLock = null;
        if (kind == StoredDocumentFileKind.Original)
        {
            // A persistent lock file is opened with FileShare.None. The OS releases
            // the exclusive handle on process termination, including an abnormal exit.
            editionLock = new FileStream(
                Path.Combine(editionDirectory, ".original.lock"),
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None,
                1,
                FileOptions.Asynchronous);
        }

        await using var heldEditionLock = editionLock;

        if (kind == StoredDocumentFileKind.Original &&
            await HasOriginalForEditionAsync(editionId, cancellationToken))
        {
            throw new InvalidOperationException(
                $"An original file is already stored for edition '{editionId:D}'.");
        }

        var fileId = Guid.NewGuid();
        var contentPath = Path.Combine(editionDirectory, $"{fileId:N}.bin");
        var metadataPath = GetMetadataPath(fileId);
        var contentTemporaryPath = Path.Combine(
            editionDirectory,
            $".{fileId:N}.{Guid.NewGuid():N}.tmp");
        var metadataTemporaryPath = Path.Combine(
            _paths.MetadataDirectory,
            $".{fileId:N}.{Guid.NewGuid():N}.tmp");

        var contentWasMoved = false;
        try
        {
            var (length, sha256) = await WriteContentAndCalculateHashAsync(
                content,
                contentTemporaryPath,
                cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(contentTemporaryPath, contentPath, overwrite: false);
            contentWasMoved = true;

            var metadata = new StoredDocumentFile(
                fileId,
                editionId,
                kind,
                fileName,
                mediaType,
                length,
                sha256,
                DateTimeOffset.UtcNow);

            await WriteMetadataAsync(
                metadata,
                metadataTemporaryPath,
                cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(metadataTemporaryPath, metadataPath, overwrite: false);

            return metadata;
        }
        catch
        {
            TryDelete(contentTemporaryPath);
            TryDelete(metadataTemporaryPath);

            // If publishing the metadata index failed, do not leave a payload that
            // appears to be a successfully stored document.
            if (contentWasMoved && !File.Exists(metadataPath))
            {
                TryDelete(contentPath);
            }

            throw;
        }
    }

    private async Task<(long Length, string Sha256)> WriteContentAndCalculateHashAsync(
        Stream content,
        string temporaryPath,
        CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        long length = 0;

        try
        {
            await using var output = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                BufferSize,
                FileOptions.Asynchronous | FileOptions.WriteThrough);

            while (true)
            {
                var bytesRead = await content.ReadAsync(
                    buffer.AsMemory(0, BufferSize),
                    cancellationToken);

                if (bytesRead == 0)
                {
                    break;
                }

                await output.WriteAsync(
                    buffer.AsMemory(0, bytesRead),
                    cancellationToken);

                hash.AppendData(buffer, 0, bytesRead);
                length = checked(length + bytesRead);
            }

            await output.FlushAsync(cancellationToken);
            output.Flush(flushToDisk: true);

            return (length, Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private static async Task WriteMetadataAsync(
        StoredDocumentFile metadata,
        string temporaryPath,
        CancellationToken cancellationToken)
    {
        await using var output = new FileStream(
            temporaryPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.WriteThrough);

        await JsonSerializer.SerializeAsync(
            output,
            metadata,
            MetadataJsonOptions,
            cancellationToken);

        await output.FlushAsync(cancellationToken);
        output.Flush(flushToDisk: true);
    }

    private async Task<bool> HasOriginalForEditionAsync(
        Guid editionId,
        CancellationToken cancellationToken)
    {
        foreach (var metadataPath in Directory.EnumerateFiles(
                     _paths.MetadataDirectory,
                     "*.json",
                     SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();

            await using var stream = new FileStream(
                metadataPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                BufferSize,
                FileOptions.Asynchronous | FileOptions.SequentialScan);

            StoredDocumentFile? metadata;
            try
            {
                metadata = await JsonSerializer.DeserializeAsync<StoredDocumentFile>(
                    stream,
                    MetadataJsonOptions,
                    cancellationToken);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException(
                    $"File storage metadata '{metadataPath}' is corrupted.",
                    exception);
            }

            if (metadata is null)
            {
                throw new InvalidDataException(
                    $"File storage metadata '{metadataPath}' is empty.");
            }

            if (metadata.EditionId == editionId &&
                metadata.Kind == StoredDocumentFileKind.Original)
            {
                return true;
            }
        }

        return false;
    }

    private string GetMetadataPath(Guid fileId) =>
        Path.Combine(_paths.MetadataDirectory, $"{fileId:N}.json");

    private string GetContentPath(StoredDocumentFile metadata)
    {
        var editionDirectory = _paths.GetEditionDirectory(
            metadata.Kind,
            metadata.EditionId);

        return Path.Combine(editionDirectory, $"{metadata.Id:N}.bin");
    }

    private static void ValidateInput(
        Guid editionId,
        string fileName,
        string mediaType,
        Stream content)
    {
        if (editionId == Guid.Empty)
        {
            throw new ArgumentException(
                "Edition identifier cannot be empty.",
                nameof(editionId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (fileName.IndexOfAny(['/', '\\']) >= 0 ||
            fileName is "." or "..")
        {
            throw new ArgumentException(
                "File name must not contain a directory path.",
                nameof(fileName));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(mediaType);
        ArgumentNullException.ThrowIfNull(content);

        if (!content.CanRead)
        {
            throw new ArgumentException(
                "Input stream must be readable.",
                nameof(content));
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Preserve the original storage exception. Orphan cleanup can be handled
            // by a dedicated maintenance operation in a later stage.
        }
    }
}
