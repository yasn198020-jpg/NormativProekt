using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Services.Documents;

/// <summary>
/// Classifies a discovered publication against the local catalog without modifying it.
/// A matching designation produces a review suggestion only. Titles are never used as
/// identity keys. Exact provider matching is deferred until provider codes are persisted
/// with document-source provenance; a locator by itself is not globally unique.
/// </summary>
public static class DocumentUpdateCandidateClassifier
{
    public static DocumentUpdateCandidate Classify(
        RegulatoryDocumentSearchHit hit,
        IEnumerable<DocumentCatalogEntry> catalog,
        DateTimeOffset detectedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(hit);
        ArgumentNullException.ThrowIfNull(catalog);

        var entries = catalog.ToArray();
        if (entries.Any(entry => entry is null))
        {
            throw new ArgumentException("The catalog cannot contain null entries.", nameof(catalog));
        }

        if (string.IsNullOrWhiteSpace(hit.Designation))
        {
            return NewDocument(hit, detectedAtUtc);
        }

        var matchingDocumentIds = entries
            .Where(entry => string.Equals(
                entry.Document.Designation.Trim(),
                hit.Designation.Trim(),
                StringComparison.OrdinalIgnoreCase))
            .Select(entry => entry.Document.Id)
            .Distinct()
            .ToArray();

        return matchingDocumentIds.Length switch
        {
            0 => NewDocument(hit, detectedAtUtc),
            1 => new DocumentUpdateCandidate(
                hit.Reference,
                hit.Title,
                hit.Designation,
                detectedAtUtc,
                DocumentUpdateCandidateKind.PossibleNewEdition,
                suggestedDocumentId: matchingDocumentIds[0]),
            _ => new DocumentUpdateCandidate(
                hit.Reference,
                hit.Title,
                hit.Designation,
                detectedAtUtc,
                DocumentUpdateCandidateKind.AmbiguousMatch)
        };
    }

    private static DocumentUpdateCandidate NewDocument(
        RegulatoryDocumentSearchHit hit,
        DateTimeOffset detectedAtUtc) =>
        new(
            hit.Reference,
            hit.Title,
            hit.Designation,
            detectedAtUtc,
            DocumentUpdateCandidateKind.NewDocument);
}
