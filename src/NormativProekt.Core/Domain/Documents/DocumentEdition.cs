namespace NormativProekt.Core.Domain.Documents;

/// <summary>
/// An immutable identity for one edition of a normative document.
/// Calendar dates are kept separately; no legal precedence is inferred here.
/// </summary>
public sealed class DocumentEdition
{
    public DocumentEdition(
        Guid documentId,
        string? editionLabel = null,
        DateOnly? adoptedOn = null,
        DateOnly? publishedOn = null,
        DateOnly? effectiveFrom = null,
        DateOnly? ceasedOn = null,
        Guid? id = null)
    {
        if (documentId == Guid.Empty)
        {
            throw new ArgumentException("Document identifier cannot be empty.", nameof(documentId));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Edition identifier cannot be empty.", nameof(id));
        }

        if (id.HasValue && id.Value == documentId)
        {
            throw new ArgumentException("Edition and document identifiers must be different.", nameof(id));
        }

        DocumentId = documentId;
        EditionLabel = string.IsNullOrWhiteSpace(editionLabel) ? null : editionLabel.Trim();
        AdoptedOn = adoptedOn;
        PublishedOn = publishedOn;
        EffectiveFrom = effectiveFrom;
        CeasedOn = ceasedOn;
    }

    public Guid Id { get; }

    public Guid DocumentId { get; }

    /// <summary>
    /// Human-readable edition identifier, when known.
    /// </summary>
    public string? EditionLabel { get; }

    public DateOnly? AdoptedOn { get; }

    public DateOnly? PublishedOn { get; }

    public DateOnly? EffectiveFrom { get; }

    public DateOnly? CeasedOn { get; }
}
