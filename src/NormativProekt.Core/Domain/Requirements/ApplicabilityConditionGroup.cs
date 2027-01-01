namespace NormativProekt.Core.Domain.Requirements;

/// <summary>
/// Groups conditions and nested groups using explicit ALL/ANY semantics.
/// The referenced graph is validated by the owning requirement aggregate or repository.
/// </summary>
public sealed class ApplicabilityConditionGroup
{
    public ApplicabilityConditionGroup(
        Guid requirementId,
        ConditionGroupOperator @operator,
        IEnumerable<Guid> conditionIds,
        IEnumerable<Guid>? childGroupIds = null,
        Guid? id = null)
    {
        if (requirementId == Guid.Empty)
        {
            throw new ArgumentException("Requirement identifier cannot be empty.", nameof(requirementId));
        }

        if (!Enum.IsDefined(@operator))
        {
            throw new ArgumentOutOfRangeException(nameof(@operator));
        }

        ArgumentNullException.ThrowIfNull(conditionIds);

        var conditions = conditionIds.ToArray();
        var groups = childGroupIds?.ToArray() ?? [];

        if (conditions.Length == 0 && groups.Length == 0)
        {
            throw new ArgumentException("A condition group must contain at least one condition or child group.");
        }

        if (conditions.Any(x => x == Guid.Empty) || groups.Any(x => x == Guid.Empty))
        {
            throw new ArgumentException("Referenced condition and group identifiers cannot be empty.");
        }

        if (conditions.Distinct().Count() != conditions.Length || groups.Distinct().Count() != groups.Length)
        {
            throw new ArgumentException("A condition or child group cannot be referenced more than once.");
        }

        if (conditions.Intersect(groups).Any())
        {
            throw new ArgumentException("Condition and group identifiers must not overlap.");
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Condition group identifier cannot be empty.", nameof(id));
        }

        RequirementId = requirementId;
        Operator = @operator;
        ConditionIds = Array.AsReadOnly(conditions);
        ChildGroupIds = Array.AsReadOnly(groups);
    }

    public Guid Id { get; }

    public Guid RequirementId { get; }

    public ConditionGroupOperator Operator { get; }

    public IReadOnlyList<Guid> ConditionIds { get; }

    public IReadOnlyList<Guid> ChildGroupIds { get; }
}

public enum ConditionGroupOperator
{
    All = 1,
    Any = 2
}
