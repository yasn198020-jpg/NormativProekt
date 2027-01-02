using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Services.Documents;

/// <summary>
/// Searches one configured regulatory source and records discovered publications as
/// review candidates. It never downloads files or creates normative documents/editions.
/// </summary>
public sealed class DocumentUpdateCandidateScanService
{
    private readonly IRegulatoryDocumentSource _source;
    private readonly IDocumentCatalogRepository _catalog;
    private readonly IDocumentUpdateCandidateRepository _candidates;

    public DocumentUpdateCandidateScanService(
        IRegulatoryDocumentSource source,
        IDocumentCatalogRepository catalog,
        IDocumentUpdateCandidateRepository candidates)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(candidates);
        _source = source;
        _catalog = catalog;
        _candidates = candidates;
    }

    public async Task<DocumentUpdateCandidateScanResult> ScanAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);

        var catalogEntries = await ReadCatalogAsync(cancellationToken);
        var detectedAtUtc = DateTimeOffset.UtcNow;
        var seenTokens = new HashSet<string>(StringComparer.Ordinal);
        string? continuationToken = null;
        var scanned = 0;
        var added = 0;
        var duplicates = 0;

        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = await _source.SearchAsync(
                new RegulatoryDocumentSearchRequest(query, 200, continuationToken),
                cancellationToken);

            foreach (var hit in page.Items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!string.Equals(hit.Reference.SourceCode, _source.Info.Code, StringComparison.Ordinal))
                {
                    throw new InvalidDataException(
                        $"Source '{_source.Info.Code}' returned a reference for '{hit.Reference.SourceCode}'.");
                }

                var candidate = DocumentUpdateCandidateClassifier.Classify(
                    hit, catalogEntries, detectedAtUtc);
                scanned++;

                if (await _candidates.AddAsync(candidate, cancellationToken))
                    added++;
                else
                    duplicates++;
            }

            continuationToken = page.ContinuationToken;
            if (continuationToken is not null && !seenTokens.Add(continuationToken))
            {
                throw new InvalidDataException(
                    $"Source '{_source.Info.Code}' repeated a continuation token; scanning was stopped to avoid an infinite loop.");
            }
        }
        while (continuationToken is not null);

        return new DocumentUpdateCandidateScanResult(scanned, added, duplicates);
    }

    private async Task<IReadOnlyList<DocumentCatalogEntry>> ReadCatalogAsync(
        CancellationToken cancellationToken)
    {
        const int pageSize = 200;
        var entries = new List<DocumentCatalogEntry>();
        var offset = 0;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = await _catalog.SearchAsync(
                query: null,
                pageSize: pageSize,
                offset: offset,
                cancellationToken: cancellationToken);
            entries.AddRange(page);

            if (page.Count < pageSize)
                return entries.AsReadOnly();

            offset = checked(offset + page.Count);
        }
    }
}

/// <summary>Summary of one completed source scan.</summary>
public sealed record DocumentUpdateCandidateScanResult(
    int PublicationsScanned,
    int CandidatesAdded,
    int ExistingCandidatesSkipped);
