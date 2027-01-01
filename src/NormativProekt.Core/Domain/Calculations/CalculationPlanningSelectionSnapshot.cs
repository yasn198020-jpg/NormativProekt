namespace NormativProekt.Core.Domain.Calculations;

/// <summary>
/// Captures the user's planning-basis selection separately from legal applicability.
/// </summary>
public sealed class CalculationPlanningSelectionSnapshot
{
    public CalculationPlanningSelectionSnapshot(
        Guid calculationId,
        Guid planningSelectionId,
        Guid requirementId,
        string rationale,
        DateTimeOffset selectedAt,
        Guid? id = null)
    {
        if (calculationId == Guid.Empty || planningSelectionId == Guid.Empty || requirementId == Guid.Empty)
        {
            throw new ArgumentException("Calculation, selection and requirement identifiers must be non-empty.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(rationale);

        if (selectedAt == default)
        {
            throw new ArgumentOutOfRangeException(nameof(selectedAt));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Selection snapshot identifier cannot be empty.", nameof(id));
        }

        CalculationId = calculationId;
        PlanningSelectionId = planningSelectionId;
        RequirementId = requirementId;
        Rationale = rationale.Trim();
        SelectedAtUtc = selectedAt.ToUniversalTime();
    }

    public Guid Id { get; }

    public Guid CalculationId { get; }

    public Guid PlanningSelectionId { get; }

    public Guid RequirementId { get; }

    public string Rationale { get; }

    public DateTimeOffset SelectedAtUtc { get; }
}
