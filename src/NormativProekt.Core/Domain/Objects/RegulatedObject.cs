namespace NormativProekt.Core.Domain.Objects;

/// <summary>
/// Identifies an object to which requirements may apply.
/// Specialized characteristics are stored separately.
/// </summary>
public sealed class RegulatedObject
{
    public RegulatedObject(
        string objectTypeCode,
        Guid territoryId,
        string? name = null,
        Guid? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(objectTypeCode);

        if (territoryId == Guid.Empty)
        {
            throw new ArgumentException("Territory identifier cannot be empty.", nameof(territoryId));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Object identifier cannot be empty.", nameof(id));
        }

        ObjectTypeCode = objectTypeCode.Trim();
        TerritoryId = territoryId;
        Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
    }

    public Guid Id { get; }

    public string ObjectTypeCode { get; }

    public Guid TerritoryId { get; }

    public string? Name { get; }
}
