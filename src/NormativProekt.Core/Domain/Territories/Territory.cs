namespace NormativProekt.Core.Domain.Territories;

/// <summary>
/// Identifies a geographic or administrative territory without embedding
/// country-specific hierarchy or legal precedence rules.
/// </summary>
public sealed class Territory
{
    public Territory(
        string name,
        TerritoryType type,
        Guid? parentTerritoryId = null,
        string? codeSystem = null,
        string? code = null,
        Guid? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Territory identifier cannot be empty.", nameof(id));
        }

        if (parentTerritoryId == Guid.Empty || parentTerritoryId == Id)
        {
            throw new ArgumentException("Parent territory identifier is invalid.", nameof(parentTerritoryId));
        }

        if (string.IsNullOrWhiteSpace(codeSystem) != string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("Code system and code must either both be provided or both be omitted.");
        }

        Name = name.Trim();
        Type = type;
        ParentTerritoryId = parentTerritoryId;
        CodeSystem = NormalizeOptional(codeSystem);
        Code = NormalizeOptional(code);
    }

    public Guid Id { get; }

    public string Name { get; }

    public TerritoryType Type { get; }

    public Guid? ParentTerritoryId { get; }

    /// <summary>
    /// Identifies the registry or classification that defines Code.
    /// </summary>
    public string? CodeSystem { get; }

    public string? Code { get; }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public enum TerritoryType
{
    Country = 1,
    AdministrativeRegion = 2,
    Municipality = 3,
    Settlement = 4,
    PlanningArea = 5,
    Other = 6
}
