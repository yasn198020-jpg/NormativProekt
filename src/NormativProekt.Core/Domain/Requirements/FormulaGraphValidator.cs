namespace NormativProekt.Core.Domain.Requirements;

/// <summary>
/// Validates formula node ownership, references, reachability and cycles before evaluation.
/// </summary>
public sealed class FormulaGraphValidator
{
    public FormulaGraphValidationResult Validate(
        FormulaDefinition formula,
        IEnumerable<FormulaNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(formula);
        ArgumentNullException.ThrowIfNull(nodes);

        var items = nodes.ToArray();
        var errors = new List<string>();

        if (items.Any(x => x is null))
        {
            errors.Add("Formula node collection contains a null item.");
            return new FormulaGraphValidationResult(errors);
        }

        if (items.Any(x => x.FormulaId != formula.Id))
        {
            errors.Add("All formula nodes must belong to the supplied formula.");
        }

        var duplicateIds = items.GroupBy(x => x.Id).Where(x => x.Count() > 1).Select(x => x.Key).ToArray();
        if (duplicateIds.Length > 0)
        {
            errors.Add("Formula node identifiers must be unique.");
            return new FormulaGraphValidationResult(errors);
        }

        var byId = items.ToDictionary(x => x.Id);
        if (!byId.ContainsKey(formula.RootNodeId))
        {
            errors.Add("Formula root node was not found.");
            return new FormulaGraphValidationResult(errors);
        }

        var visiting = new HashSet<Guid>();
        var visited = new HashSet<Guid>();

        bool Visit(Guid nodeId)
        {
            if (visited.Contains(nodeId)) return true;
            if (!byId.TryGetValue(nodeId, out var node))
            {
                errors.Add($"Formula operand node '{nodeId}' was not found.");
                return false;
            }

            if (!visiting.Add(nodeId))
            {
                errors.Add("Formula expression contains a cycle.");
                return false;
            }

            var valid = true;
            foreach (var operandId in node.OperandNodeIds)
            {
                if (!Visit(operandId)) valid = false;
            }

            visiting.Remove(nodeId);
            visited.Add(nodeId);
            return valid;
        }

        Visit(formula.RootNodeId);

        if (visited.Count != items.Length)
        {
            errors.Add("Formula contains nodes that are not reachable from its root.");
        }

        return new FormulaGraphValidationResult(errors);
    }
}

/// <summary>
/// Immutable result of validating a formula expression graph.
/// </summary>
public sealed class FormulaGraphValidationResult
{
    public FormulaGraphValidationResult(IEnumerable<string> errors)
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
