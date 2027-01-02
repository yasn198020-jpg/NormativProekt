using NormativProekt.Core.Contracts;
using System.Security.Cryptography;

namespace NormativProekt.Infrastructure.Windows.Storage;

/// <summary>Append-only file storage for unverified publication candidates, isolated from archived originals.</summary>
public sealed class WindowsCandidatePdfStorage : ICandidatePdfStorage
{
    private readonly WindowsStoragePaths _paths;
    public WindowsCandidatePdfStorage(WindowsStoragePaths paths) =>
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));

    public async Task<string> StoreAsync(Guid candidateId, Guid artifactId, Stream content, CancellationToken cancellationToken = default)
    {
        if (candidateId == Guid.Empty) throw new ArgumentException("Candidate identifier cannot be empty.", nameof(candidateId));
        if (artifactId == Guid.Empty) throw new ArgumentException("Artifact identifier cannot be empty.", nameof(artifactId));
        ArgumentNullException.ThrowIfNull(content);
        if (!content.CanRead) throw new ArgumentException("Content stream must be readable.", nameof(content));
        var directory = _paths.GetCandidateDirectory(candidateId);
        Directory.CreateDirectory(directory);
        var finalPath = _paths.GetCandidateArtifactPath(candidateId, artifactId);
        var temporaryPath = finalPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                81920, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await content.CopyToAsync(output, cancellationToken);
                await output.FlushAsync(cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, finalPath, overwrite: false);
            return finalPath;
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    public Task<Stream> OpenReadAsync(Guid candidateId, Guid artifactId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = _paths.GetCandidateArtifactPath(candidateId, artifactId);
        Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult(stream);
    }

    public Task DeleteUnregisteredAsync(Guid candidateId, Guid artifactId, CancellationToken cancellationToken = default)\n    {\n        cancellationToken.ThrowIfCancellationRequested();\n        var path = _paths.GetCandidateArtifactPath(candidateId, artifactId);\n        if (File.Exists(path)) File.Delete(path);\n        return Task.CompletedTask;\n    }\n\n    public async Task<bool> VerifyIntegrityAsync(Guid candidateId, Guid artifactId, long expectedLength,
        string expectedSha256, CancellationToken cancellationToken = default)
    {
        await using var stream = await OpenReadAsync(candidateId, artifactId, cancellationToken);
        if (stream.Length != expectedLength) return false;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        while (true)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(), cancellationToken);
            if (read == 0) break;
            hash.AppendData(buffer, 0, read);
        }
        return string.Equals(Convert.ToHexString(hash.GetHashAndReset()), expectedSha256, StringComparison.OrdinalIgnoreCase);
    }
}
