namespace NormativProekt.Core.Domain.Documents;

/// <summary>
/// Identifies a normative document independently from its individual editions.
/// </summary>
public sealed class NormativeDocument
{
    public NormativeDocument(string designation, string title, Guid? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(designation);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Document identifier cannot be empty.", nameof(id));
        }

        Designation = designation.Trim();
        Title = title.Trim();
    }

    public Guid Id { get; }

    /// <summary>
    /// Official designation, for example an act number or a standards identifier.
    /// </summary>
    public string Designation { get; }

    public string Title { get; }
}
