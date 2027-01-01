namespace NormativProekt.Core.Domain.Applicability;

/// <summary>
/// Records competing or inconsistent requirements without selecting one automatically.
/// </summary>
public sealed class RequirementConflict
{
    public RequirementConflict(
        IEnumerable<Guid> requirementIds,
        RequirementConflictKind kind,
        string description,
        ConflictResolutionStatus resolutionStatus = ConflictResolutionStatus.RequiresReview,
        Guid? resolutionProvisionId = null,
        Guid? id = null)
    {
        ArgumentNullException.ThrowIfNull(requirementIds);

        var requirements = requirementIds.ToArray();
        if (requirements.Length < 2 || requirements.Any(x => x == Guid.Empty)
            || requirements.Distinct().Count() != requirements.Length)
        {
            throw new ArgumentException("A conflict must reference at least two unique requirements.", nameof(requirementIds));
        }

        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (!Enum.IsDefined(resolutionStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(resolutionStatus));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        if ((resolutionStatus == ConflictResolutionStatus.ResolvedByLegalBasis) != resolutionProvisionId.HasValue
            || resolutionProvisionId == Guid.Empty)
        {
            throw new ArgumentException("A resolved conflict must reference its legal resolution provision.", nameof(resolutionProvisionId));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Conflict identifier cannot be empty.", nameof(id));
        }

        RequirementIds = Array.AsReadOnly(requirements);
        Kind = kind;
        Description = description.Trim();
        ResolutionStatus = resolutionStatus;
        ResolutionProvisionId = resolutionProvisionId;
    }

    public Guid Id { get; }

    public IReadOnlyList<Guid> RequirementIds { get; }

    public RequirementConflictKind Kind { get; }

    public string Description { get; }

    public ConflictResolutionStatus ResolutionStatus { get; }

    public Guid? ResolutionProvisionId { get; }
}

public enum RequirementConflictKind
{
    OverlappingScope = 1,
    InconsistentValues = 2,
    CompetingLegalBases = 3,
    UnclearPriority = 4
}

public enum ConflictResolutionStatus
{
    RequiresReview = 1,
    ResolvedByLegalBasis = 2,
    Unresolved = 3
}
