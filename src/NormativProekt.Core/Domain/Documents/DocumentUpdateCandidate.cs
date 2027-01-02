using NormativProekt.Core.Contracts;

namespace NormativProekt.Core.Domain.Documents;

/// <summary>
/// A publication discovered at an external source. It is a review candidate only:
/// creating this value never creates or links a document edition.
/// </summary>
public sealed class DocumentUpdateCandidate
{
    public DocumentUpdateCandidate(
        RegulatoryDocumentReference reference,
        string title,
        string? designation,
        DateTimeOffset detectedAtUtc,
        DocumentUpdateCandidateKind kind,
        Guid? suggestedDocumentId = null,
        Guid? knownEditionId = null)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        if (designation is not null && string.IsNullOrWhiteSpace(designation))
        {
            throw new ArgumentException("Designation cannot be empty or whitespace.", nameof(designation));
        }

        if (detectedAtUtc == default)
        {
            throw new ArgumentOutOfRangeException(nameof(detectedAtUtc));
        }

        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (suggestedDocumentId == Guid.Empty || knownEditionId == Guid.Empty)
        {
            throw new ArgumentException("Optional document and edition identifiers cannot be empty.");
        }

        if (kind == DocumentUpdateCandidateKind.PossibleNewEdition && suggestedDocumentId is null)
        {
            throw new ArgumentException("A possible new edition must identify the document that needs review.", nameof(suggestedDocumentId));
        }

        if (kind != DocumentUpdateCandidateKind.PossibleNewEdition && suggestedDocumentId is not null)
        {
            throw new ArgumentException("Only a possible new edition may contain a suggested document identifier.", nameof(suggestedDocumentId));
        }

        if ((kind == DocumentUpdateCandidateKind.KnownPublication) != (knownEditionId is not null))
        {
            throw new ArgumentException("Only a known publication must identify its already archived edition.", nameof(knownEditionId));
        }

        Reference = reference;
        Title = title.Trim();
        Designation = string.IsNullOrWhiteSpace(designation) ? null : designation.Trim();
        DetectedAtUtc = detectedAtUtc.ToUniversalTime();
        Kind = kind;
        SuggestedDocumentId = suggestedDocumentId;
        KnownEditionId = knownEditionId;
    }

    public RegulatoryDocumentReference Reference { get; }

    public string Title { get; }

    public string? Designation { get; }

    public DateTimeOffset DetectedAtUtc { get; }

    public DocumentUpdateCandidateKind Kind { get; }

    /// <summary>
    /// A non-binding suggestion. It does not establish that the publication is an edition
    /// of this document; a user must confirm the relationship.
    /// </summary>
    public Guid? SuggestedDocumentId { get; }

    /// <summary>
    /// Set only when the exact provider code and locator already occur in the catalog.
    /// This does not establish that the remote content has remained unchanged.
    /// </summary>
    public Guid? KnownEditionId { get; }
}

public enum DocumentUpdateCandidateKind
{
    NewDocument = 1,
    PossibleNewEdition = 2,
    AmbiguousMatch = 3,
    KnownPublication = 4
}
