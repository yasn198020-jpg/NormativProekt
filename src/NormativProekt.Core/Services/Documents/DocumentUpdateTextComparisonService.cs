using System.Security.Cryptography;
using System.Text;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Services.Documents;

/// <summary>
/// Compares text extracted from a newly downloaded publication with the latest successful
/// extraction of the exact archived original. It never archives or replaces candidate bytes,
/// changes document relationships, or determines legal applicability.
/// </summary>
public sealed class DocumentUpdateTextComparisonService
{
    private readonly IRegulatoryDocumentSource _source;
    private readonly IDocumentCatalogRepository _catalog;
    private readonly IFileStorage _files;
    private readonly IDocumentTextExtractionRepository _textExtractions;
    private readonly IPdfTextExtractor _extractor;
    private readonly IDocumentUpdateTextComparisonRepository _comparisons;

    public DocumentUpdateTextComparisonService(
        IRegulatoryDocumentSource source,
        IDocumentCatalogRepository catalog,
        IFileStorage files,
        IDocumentTextExtractionRepository textExtractions,
        IPdfTextExtractor extractor,
        IDocumentUpdateTextComparisonRepository comparisons)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(textExtractions);
        ArgumentNullException.ThrowIfNull(extractor);
        ArgumentNullException.ThrowIfNull(comparisons);
        _source = source;
        _catalog = catalog;
        _files = files;
        _textExtractions = textExtractions;
        _extractor = extractor;
        _comparisons = comparisons;
    }

    public async Task<DocumentUpdateTextComparison> CompareAsync(
        DocumentUpdateCandidate candidate,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (!string.Equals(candidate.Reference.SourceCode, _source.Info.Code, StringComparison.Ordinal))
            throw new ArgumentException("The candidate belongs to a different source connector.", nameof(candidate));

        var comparedAt = DateTimeOffset.UtcNow;
        if (candidate.KnownEditionId is not { } editionId)
            return await SaveAsync(new DocumentUpdateTextComparison(candidate.Id, comparedAt,
                DocumentUpdateTextComparisonStatus.BaselineUnavailable,
                diagnostic: "The candidate has no confirmed archived-edition relationship; text comparison was not attempted."), cancellationToken);

        var entry = await FindEditionAsync(editionId, cancellationToken);
        var original = entry?.OriginalFile;
        if (entry is null || original is null)
            return await SaveAsync(new DocumentUpdateTextComparison(candidate.Id, comparedAt,
                DocumentUpdateTextComparisonStatus.BaselineUnavailable, baselineEditionId: editionId,
                diagnostic: "The confirmed edition or its archived original PDF is unavailable."), cancellationToken);

        if (!await VerifyAsync(original.Id, cancellationToken))
            return await SaveAsync(new DocumentUpdateTextComparison(candidate.Id, comparedAt,
                DocumentUpdateTextComparisonStatus.BaselineIntegrityFailed, editionId, original.Id,
                diagnostic: "The archived original failed its length/SHA-256 integrity check."), cancellationToken);

        var archivedExtraction = await _textExtractions.GetLatestSuccessfulAsync(original.Id, cancellationToken);
        if (archivedExtraction is null || archivedExtraction.OriginalFileId != original.Id ||
            !string.Equals(archivedExtraction.OriginalSha256, original.Sha256, StringComparison.Ordinal))
            return await SaveAsync(new DocumentUpdateTextComparison(candidate.Id, comparedAt,
                DocumentUpdateTextComparisonStatus.BaselineTextUnavailable, editionId, original.Id,
                diagnostic: "No successful text extraction is registered for the current archived original."), cancellationToken);

        var baselineTextFile = archivedExtraction.DerivedFile;
        if (baselineTextFile.EditionId != editionId || !await VerifyAsync(baselineTextFile.Id, cancellationToken))
            return await SaveAsync(new DocumentUpdateTextComparison(candidate.Id, comparedAt,
                DocumentUpdateTextComparisonStatus.BaselineTextIntegrityFailed, editionId, original.Id,
                baselineTextFile.Id, diagnostic: "The archived extracted-text artifact failed its integrity or edition check."), cancellationToken);

        string baselineText;
        try
        {
            await using var baselineStream = await _files.OpenReadAsync(baselineTextFile.Id, cancellationToken);
            using var reader = new StreamReader(baselineStream, new UTF8Encoding(false, true),
                detectEncodingFromByteOrderMarks: true, bufferSize: 1024, leaveOpen: true);
            baselineText = await reader.ReadToEndAsync(cancellationToken);
            if (baselineText.Length != archivedExtraction.CharacterCount)
                throw new InvalidDataException("The extracted-text character count does not match its catalog metadata.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            return await SaveAsync(new DocumentUpdateTextComparison(candidate.Id, comparedAt,
                DocumentUpdateTextComparisonStatus.BaselineTextIntegrityFailed, editionId, original.Id,
                baselineTextFile.Id, diagnostic: $"Archived extracted text could not be read: {exception.GetType().Name}: {exception.Message}"), cancellationToken);
        }

        RegulatoryDocumentDownload download;
        try
        {
            download = await _source.DownloadAsync(candidate.Reference, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            return await SaveAsync(new DocumentUpdateTextComparison(candidate.Id, comparedAt,
                DocumentUpdateTextComparisonStatus.DownloadFailed, editionId, original.Id, baselineTextFile.Id,
                diagnostic: $"{exception.GetType().Name}: {exception.Message}"), cancellationToken);
        }

        PdfTextExtractionResult extraction;
        try
        {
            await using (download.Content)
            {
                if (!string.Equals(download.MediaType, "application/pdf", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(Path.GetExtension(download.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
                    return await SaveAsync(new DocumentUpdateTextComparison(candidate.Id, comparedAt,
                        DocumentUpdateTextComparisonStatus.InvalidDownload, editionId, original.Id, baselineTextFile.Id,
                        acquisitionUri: download.SourceUri, transport: download.Transport,
                        diagnostic: "The provider download is not identified as a PDF."), cancellationToken);

                if (download.ContentLength is not null && download.Content.CanSeek &&
                    (download.Content.Length - download.Content.Position) != download.ContentLength.Value)
                    return await SaveAsync(new DocumentUpdateTextComparison(candidate.Id, comparedAt,
                        DocumentUpdateTextComparisonStatus.InvalidDownload, editionId, original.Id, baselineTextFile.Id,
                        acquisitionUri: download.SourceUri, transport: download.Transport,
                        diagnostic: "Downloaded byte length does not match the provider-declared content length."), cancellationToken);

                extraction = await _extractor.ExtractAsync(download.Content, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            return await SaveAsync(new DocumentUpdateTextComparison(candidate.Id, comparedAt,
                DocumentUpdateTextComparisonStatus.ExtractionFailed, editionId, original.Id, baselineTextFile.Id,
                acquisitionUri: download.SourceUri, transport: download.Transport,
                diagnostic: $"Candidate PDF could not be extracted: {exception.GetType().Name}: {exception.Message}"), cancellationToken);
        }

        if (extraction.Status != PdfTextExtractionStatus.Succeeded)
        {
            var status = extraction.Status == PdfTextExtractionStatus.NoTextLayer
                ? DocumentUpdateTextComparisonStatus.NoTextLayer
                : DocumentUpdateTextComparisonStatus.ExtractionFailed;
            return await SaveAsync(new DocumentUpdateTextComparison(candidate.Id, comparedAt, status,
                editionId, original.Id, baselineTextFile.Id,
                candidatePageCount: extraction.PageCount, candidateExtractor: extraction.Extractor,
                acquisitionUri: download.SourceUri, transport: download.Transport,
                diagnostic: extraction.Diagnostic ?? "The candidate PDF did not yield usable text."), cancellationToken);
        }

        var diff = DocumentTextDiffEngine.Compare(baselineText, extraction.Text);
        var baselineHash = HashText(baselineText);
        var candidateHash = HashText(extraction.Text);
        var result = diff.Completed
            ? new DocumentUpdateTextComparison(candidate.Id, comparedAt, DocumentUpdateTextComparisonStatus.Compared,
                editionId, original.Id, baselineTextFile.Id, baselineHash, candidateHash,
                archivedExtraction.PageCount, extraction.PageCount, extraction.Extractor, diff.Segments,
                download.SourceUri, download.Transport)
            : new DocumentUpdateTextComparison(candidate.Id, comparedAt, DocumentUpdateTextComparisonStatus.DiffLimitExceeded,
                editionId, original.Id, baselineTextFile.Id, baselineHash, candidateHash,
                archivedExtraction.PageCount, extraction.PageCount, extraction.Extractor,
                acquisitionUri: download.SourceUri, transport: download.Transport,
                diagnostic: "The changed text region exceeds the safe line-diff matrix limit; no partial diff was stored.");
        return await SaveAsync(result, cancellationToken);
    }

    private async Task<DocumentCatalogEntry?> FindEditionAsync(Guid editionId, CancellationToken cancellationToken)
    {
        const int pageSize = 200;
        for (var offset = 0; ; offset = checked(offset + pageSize))
        {
            var page = await _catalog.SearchAsync(null, pageSize, offset, cancellationToken);
            var match = page.FirstOrDefault(item => item.Edition.Id == editionId);
            if (match is not null || page.Count < pageSize)
                return match;
        }
    }

    private async Task<bool> VerifyAsync(Guid fileId, CancellationToken cancellationToken)
    {
        try { return await _files.VerifyIntegrityAsync(fileId, cancellationToken); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch { return false; }
    }

    private async Task<DocumentUpdateTextComparison> SaveAsync(
        DocumentUpdateTextComparison result, CancellationToken cancellationToken)
    {
        await _comparisons.AddAsync(result, cancellationToken);
        return result;
    }

    private static string HashText(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
}
