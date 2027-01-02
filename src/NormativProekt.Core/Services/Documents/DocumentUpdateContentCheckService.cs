using System.Buffers;
using System.Security.Cryptography;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Services.Documents;

/// <summary>
/// Downloads a discovered publication and compares its exact bytes with an archived original
/// only when the candidate has an unambiguous known-edition reference. It never archives,
/// replaces, links or legally verifies a document.
/// </summary>
public sealed class DocumentUpdateContentCheckService
{
    private readonly IRegulatoryDocumentSource _source;
    private readonly IDocumentCatalogRepository _catalog;
    private readonly IFileStorage _files;
    private readonly IDocumentUpdateContentCheckRepository _checks;
    private readonly IDocumentCandidateArtifactRepository? _artifacts;
    private readonly ICandidatePdfStorage? _candidateStorage;

    public DocumentUpdateContentCheckService(IRegulatoryDocumentSource source, IDocumentCatalogRepository catalog,
        IFileStorage files, IDocumentUpdateContentCheckRepository checks,
        IDocumentCandidateArtifactRepository? artifacts = null, ICandidatePdfStorage? candidateStorage = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(checks);
        _source = source;
        _catalog = catalog;
        _files = files;
        _checks = checks;
        if ((artifacts is null) != (candidateStorage is null))
            throw new ArgumentException("Candidate artifact repository and storage must be configured together.");
        _artifacts = artifacts;
        _candidateStorage = candidateStorage;
    }

    public async Task<DocumentUpdateContentCheck> CheckAsync(DocumentUpdateCandidate candidate,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (!string.Equals(candidate.Reference.SourceCode, _source.Info.Code, StringComparison.Ordinal))
            throw new ArgumentException("The candidate belongs to a different source connector.", nameof(candidate));

        var checkedAt = DateTimeOffset.UtcNow;
        DocumentCatalogEntry? baselineEntry = null;
        if (candidate.KnownEditionId is { } knownEditionId)
            baselineEntry = await FindEditionAsync(knownEditionId, cancellationToken);

        var baselineFile = baselineEntry?.OriginalFile;
        DocumentUpdateContentCheckStatus? baselineStatus = null;
        string? baselineDiagnostic = null;
        if (candidate.KnownEditionId is not null)
        {
            if (baselineEntry is null || baselineFile is null)
                baselineStatus = DocumentUpdateContentCheckStatus.BaselineUnavailable;
            else
            {
                try
                {
                    if (!await _files.VerifyIntegrityAsync(baselineFile.Id, cancellationToken))
                    {
                        baselineStatus = DocumentUpdateContentCheckStatus.BaselineIntegrityFailed;
                        baselineDiagnostic = "The archived original failed its stored length/SHA-256 integrity check; no equality conclusion was made.";
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch (Exception exception)
                {
                    baselineStatus = DocumentUpdateContentCheckStatus.BaselineIntegrityFailed;
                    baselineDiagnostic = $"Archived original integrity check failed: {exception.GetType().Name}: {exception.Message}";
                }
            }
        }

        Guid? artifactId = null;
        var artifactCataloged = false;
        RegulatoryDocumentDownload download;
        try
        {
            download = await _source.DownloadAsync(candidate.Reference, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            var failed = new DocumentUpdateContentCheck(candidate.Id, checkedAt,
                DocumentUpdateContentCheckStatus.DownloadFailed,
                baselineEditionId: baselineEntry?.Edition.Id, baselineFileId: baselineFile?.Id,
                baselineLength: baselineFile?.Length, baselineSha256: baselineFile?.Sha256,
                diagnostic: $"{exception.GetType().Name}: {exception.Message}");
            await _checks.AddAsync(failed, cancellationToken);
            return failed;
        }

        long length;
        string sha256;
        try
        {
            if (_artifacts is not null && _candidateStorage is not null)
            {
                var newArtifactId = Guid.NewGuid();
                artifactId = newArtifactId;
                await using (download.Content)
                {
                    await _candidateStorage.StoreAsync(candidate.Id, newArtifactId, download.Content, cancellationToken);
                }
                await using var saved = await _candidateStorage.OpenReadAsync(candidate.Id, newArtifactId, cancellationToken);
                var signature = new byte[5];
                var signatureRead = await saved.ReadAsync(signature.AsMemory(), cancellationToken);
                if (signatureRead != 5 || !signature.AsSpan().SequenceEqual("%PDF-"u8))
                    throw new InvalidDataException("Downloaded content does not have a PDF signature.");
                saved.Position = 0;
                (length, sha256) = await CalculateHashAsync(saved, cancellationToken);
                if (download.ContentLength is not null && download.ContentLength.Value != length)
                    throw new InvalidDataException("Downloaded byte length does not match the provider-declared content length.");
                if (download.SourceUri is null || download.Transport is null)
                    throw new InvalidDataException("The source connector did not provide acquisition URI and transport provenance.");
                var artifact = new DocumentCandidateArtifact(candidate.Id, checkedAt, download.FileName,
                    download.MediaType, length, sha256, download.SourceUri, download.Transport!.Value, newArtifactId);
                await _artifacts.AddAsync(artifact, cancellationToken);
                artifactCataloged = true;
            }
            else
            {
                await using (download.Content)
                    (length, sha256) = await CalculateHashAsync(download.Content, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (artifactId is { } pendingId && !artifactCataloged)
                await _candidateStorage!.DeleteUnregisteredAsync(candidate.Id, pendingId, CancellationToken.None);
            throw;
        }
        catch (Exception exception)
        {
            if (artifactId is { } pendingId && !artifactCataloged)
                await _candidateStorage!.DeleteUnregisteredAsync(candidate.Id, pendingId, CancellationToken.None);
            var failed = new DocumentUpdateContentCheck(candidate.Id, checkedAt,
                DocumentUpdateContentCheckStatus.DownloadFailed,
                baselineEditionId: baselineEntry?.Edition.Id, baselineFileId: baselineFile?.Id,
                baselineLength: baselineFile?.Length, baselineSha256: baselineFile?.Sha256,
                acquisitionUri: download.SourceUri, transport: download.Transport,
                diagnostic: $"Downloaded stream could not be read: {exception.GetType().Name}: {exception.Message}");
            await _checks.AddAsync(failed, cancellationToken);
            return failed;
        }

        if (download.ContentLength is not null && download.ContentLength.Value != length)
        {
            var invalid = new DocumentUpdateContentCheck(candidate.Id, checkedAt,
                DocumentUpdateContentCheckStatus.InvalidDownload, length, sha256,
                baselineEntry?.Edition.Id, baselineFile?.Id, baselineFile?.Length, baselineFile?.Sha256,
                download.SourceUri, download.Transport,
                "Downloaded byte length does not match the provider-declared content length.");
            await _checks.AddAsync(invalid, cancellationToken);
            return invalid;
        }

        var status = baselineStatus ?? (baselineFile is null
            ? DocumentUpdateContentCheckStatus.DownloadedWithoutBaseline
            : length == baselineFile.Length && string.Equals(sha256, baselineFile.Sha256, StringComparison.Ordinal)
                ? DocumentUpdateContentCheckStatus.IdenticalToArchivedOriginal
                : DocumentUpdateContentCheckStatus.DifferentFromArchivedOriginal);
        var result = new DocumentUpdateContentCheck(candidate.Id, checkedAt, status, length, sha256,
            baselineEntry?.Edition.Id, baselineFile?.Id, baselineFile?.Length, baselineFile?.Sha256,
            download.SourceUri, download.Transport, baselineDiagnostic ??
            (status == DocumentUpdateContentCheckStatus.BaselineUnavailable
                ? "No unambiguous archived original is available; downloaded bytes were fingerprinted only."
                : null));
        await _checks.AddAsync(result, cancellationToken);
        return result;
    }

    private async Task<DocumentCatalogEntry?> FindEditionAsync(Guid editionId, CancellationToken cancellationToken)
    {
        const int pageSize = 200;
        for (var offset = 0; ; offset = checked(offset + pageSize))
        {
            var page = await _catalog.SearchAsync(null, pageSize, offset, cancellationToken);
            var match = page.FirstOrDefault(entry => entry.Edition.Id == editionId);
            if (match is not null || page.Count < pageSize) return match;
        }
    }

    private static async Task<(long Length, string Sha256)> CalculateHashAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(81_920);
        long length = 0;
        try
        {
            while (true)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
                if (read == 0) break;
                hash.AppendData(buffer, 0, read);
                length = checked(length + read);
            }
            return (length, Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
        }
        finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
    }
}
