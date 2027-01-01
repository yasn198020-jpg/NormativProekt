namespace NormativProekt.Core.Domain.Territories;

/// <summary>
/// Validates parent references and detects cycles in a supplied territory hierarchy.
/// </summary>
public sealed class TerritoryHierarchyValidator
{
    public TerritoryHierarchyValidationResult Validate(IEnumerable<Territory> territories)
    {
        ArgumentNullException.ThrowIfNull(territories);
        var items = territories.ToArray();
        var errors = new List<string>();

        if (items.Any(x => x is null))
        {
            errors.Add("Territory collection contains a null item.");
            return new TerritoryHierarchyValidationResult(errors);
        }

        var duplicateIds = items.GroupBy(x => x.Id).Where(x => x.Count() > 1).Select(x => x.Key).ToArray();
        if (duplicateIds.Length > 0)
        {
            errors.Add("Territory identifiers must be unique.");
            return new TerritoryHierarchyValidationResult(errors);
        }

        var map = items.ToDictionary(x => x.Id);
        foreach (var territory in items)
        {
            if (territory.ParentTerritoryId.HasValue && !map.ContainsKey(territory.ParentTerritoryId.Value))
            {
                errors.Add($"Parent territory '{territory.ParentTerritoryId}' was not found.");
            }
        }

        var completed = new HashSet<Guid>();
        foreach (var territory in items)
        {
            var active = new HashSet<Guid>();
            var currentId = territory.Id;
            while (map.TryGetValue(currentId, out var current) && current.ParentTerritoryId.HasValue)
            {
                if (completed.Contains(currentId)) break;
                if (!active.Add(currentId))
                {
                    errors.Add($"Territory hierarchy contains a cycle involving '{currentId}'.");
                    break;
                }

                currentId = current.ParentTerritoryId.Value;
            }

            completed.UnionWith(active);
        }

        return new TerritoryHierarchyValidationResult(errors);
    }
}

public sealed class TerritoryHierarchyValidationResult
{
    public TerritoryHierarchyValidationResult(IEnumerable<string> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        var items = errors.ToArray();
        if (items.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Validation errors cannot be empty.", nameof(errors));
        }

        Errors = Array.AsReadOnly(items);
    }

    public bool IsValid => Errors.Count == 0;

    public IReadOnlyList<string> Errors { get; }
}
