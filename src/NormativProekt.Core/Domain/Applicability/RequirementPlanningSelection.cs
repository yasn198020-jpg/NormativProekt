namespace NormativProekt.Core.Domain.Applicability;

/// <summary>
/// Stores a user's chosen requirement for a planning scenario.
/// This selection does not establish legal applicability or compliance.
/// </summary>
public sealed class RequirementPlanningSelection
{
    public RequirementPlanningSelection(
        Guid projectId,
        Guid requirementId,
        string rationale,
        DateTimeOffset selectedAt,
        Guid? id = null)
    {
        if (projectId == Guid.Empty)
        {
            throw new ArgumentException("Project identifier cannot be empty.", nameof(projectId));
        }

        if (requirementId == Guid.Empty)
        {
            throw new ArgumentException("Requirement identifier cannot be empty.", nameof(requirementId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(rationale);

        if (selectedAt == default)
        {
            throw new ArgumentOutOfRangeException(nameof(selectedAt));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Selection identifier cannot be empty.", nameof(id));
        }

        ProjectId = projectId;
        RequirementId = requirementId;
        Rationale = rationale.Trim();
        SelectedAtUtc = selectedAt.ToUniversalTime();
    }

    public Guid Id { get; }

    public Guid ProjectId { get; }

    public Guid RequirementId { get; }

    public string Rationale { get; }

    public DateTimeOffset SelectedAtUtc { get; }
}
