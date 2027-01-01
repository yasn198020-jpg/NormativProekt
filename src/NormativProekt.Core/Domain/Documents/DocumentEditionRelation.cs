namespace NormativProekt.Core.Domain.Documents;

/// <summary>
/// Describes a documented relationship from one edition to another.
/// Direction: SourceEditionId contains or establishes the relation to TargetEditionId.
/// </summary>
public sealed class DocumentEditionRelation
{
    public DocumentEditionRelation(
        Guid sourceEditionId,
        Guid targetEditionId,
        DocumentEditionRelationType relationType,
        Guid? sourceProvisionId = null,
        Guid? id = null)
    {
        if (sourceEditionId == Guid.Empty || targetEditionId == Guid.Empty
            || sourceProvisionId == Guid.Empty)
        {
            throw new ArgumentException("Edition and provision references must be non-empty identifiers.");
        }

        if (sourceEditionId == targetEditionId)
        {
            throw new ArgumentException("An edition cannot be related to itself.");
        }

        if (!Enum.IsDefined(relationType))
        {
            throw new ArgumentOutOfRangeException(nameof(relationType));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Relation identifier cannot be empty.", nameof(id));
        }

        SourceEditionId = sourceEditionId;
        TargetEditionId = targetEditionId;
        RelationType = relationType;
        SourceProvisionId = sourceProvisionId;
    }

    public Guid Id { get; }

    public Guid SourceEditionId { get; }

    public Guid TargetEditionId { get; }

    public DocumentEditionRelationType RelationType { get; }

    public Guid? SourceProvisionId { get; }
}

public enum DocumentEditionRelationType
{
    Amends = 1,
    Replaces = 2,
    Repeals = 3,
    Clarifies = 4,
    References = 5
}
