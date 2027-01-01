namespace NormativProekt.Core.Domain.Documents;

/// <summary>
/// Identifies a precise structural location within one immutable document edition.
/// The locator is a human-readable citation such as a clause, table or appendix reference.
/// Extracted provision text is stored separately from this identity.
/// </summary>
public sealed class DocumentProvision
{
    public DocumentProvision(
        Guid editionId,
        string locator,
        string? heading = null,
        Guid? id = null)
    {
        if (editionId == Guid.Empty)
        {
            throw new ArgumentException("Edition identifier cannot be empty.", nameof(editionId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(locator);

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Provision identifier cannot be empty.", nameof(id));
        }

        EditionId = editionId;
        Locator = locator.Trim();
        Heading = string.IsNullOrWhiteSpace(heading) ? null : heading.Trim();
    }

    public Guid Id { get; }

    public Guid EditionId { get; }

    /// <summary>
    /// Exact citation within the edition, for example "8.112" or "таблица 8.16".
    /// </summary>
    public string Locator { get; }

    /// <summary>
    /// Optional heading associated with the structural location.
    /// </summary>
    public string? Heading { get; }
}
