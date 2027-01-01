namespace NormativProekt.Core.Domain.Applicability;

/// <summary>
/// Records an explicit applicability conclusion and its explanation.
/// The conclusion is separate from a user's planning selection.
/// </summary>
public sealed class RequirementApplicabilityAssessment
{
    public RequirementApplicabilityAssessment(
        Guid requirementId,
        ApplicabilityStatus status,
        string reason,
        DateTimeOffset assessedAt,
        Guid? projectEventId = null,
        IEnumerable<Guid>? evidenceProvisionIds = null,
        Guid? id = null)
    {
        if (requirementId == Guid.Empty)
        {
            throw new ArgumentException("Requirement identifier cannot be empty.", nameof(requirementId));
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        if (assessedAt == default)
        {
            throw new ArgumentOutOfRangeException(nameof(assessedAt));
        }

        if (projectEventId == Guid.Empty)
        {
            throw new ArgumentException("Project event identifier cannot be empty.", nameof(projectEventId));
        }

        var evidence = evidenceProvisionIds?.ToArray() ?? [];
        if (evidence.Any(x => x == Guid.Empty) || evidence.Distinct().Count() != evidence.Length)
        {
            throw new ArgumentException("Evidence provision identifiers must be non-empty and unique.", nameof(evidenceProvisionIds));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Assessment identifier cannot be empty.", nameof(id));
        }

        RequirementId = requirementId;
        Status = status;
        Reason = reason.Trim();
        AssessedAtUtc = assessedAt.ToUniversalTime();
        ProjectEventId = projectEventId;
        EvidenceProvisionIds = Array.AsReadOnly(evidence);
    }

    public Guid Id { get; }

    public Guid RequirementId { get; }

    public ApplicabilityStatus Status { get; }

    public string Reason { get; }

    public DateTimeOffset AssessedAtUtc { get; }

    public Guid? ProjectEventId { get; }

    public IReadOnlyList<Guid> EvidenceProvisionIds { get; }
}

public enum ApplicabilityStatus
{
    Applicable = 1,
    NotApplicable = 2,
    Uncertain = 3,
    Conflict = 4
}
