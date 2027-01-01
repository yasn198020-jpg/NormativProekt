using NormativProekt.Core.Domain.Applicability;

namespace NormativProekt.Core.Domain.Calculations;

/// <summary>
/// Captures planned and actual project event dates used or considered by a calculation.
/// </summary>
public sealed class CalculationEventSnapshot
{
    public CalculationEventSnapshot(
        Guid calculationId,
        Guid projectEventId,
        string eventTypeCode,
        DateOnly? plannedDate,
        DateOnly? actualDate,
        Guid? dateEvidenceProvisionId = null,
        ProjectEventDateVerificationStatus actualDateVerificationStatus = ProjectEventDateVerificationStatus.PendingReview,
        Guid? id = null)
    {
        if (calculationId == Guid.Empty || projectEventId == Guid.Empty
            || dateEvidenceProvisionId == Guid.Empty)
        {
            throw new ArgumentException("Calculation, event and optional evidence references must be non-empty identifiers.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(eventTypeCode);

        if (dateEvidenceProvisionId.HasValue && !actualDate.HasValue)
        {
            throw new ArgumentException("Date evidence requires an actual event date.", nameof(dateEvidenceProvisionId));
        }

        if (!Enum.IsDefined(actualDateVerificationStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(actualDateVerificationStatus));
        }

        if (actualDateVerificationStatus == ProjectEventDateVerificationStatus.Verified && !actualDate.HasValue)
        {
            throw new ArgumentException("A verified actual date must be provided.", nameof(actualDate));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Event snapshot identifier cannot be empty.", nameof(id));
        }

        CalculationId = calculationId;
        ProjectEventId = projectEventId;
        EventTypeCode = eventTypeCode.Trim();
        PlannedDate = plannedDate;
        ActualDate = actualDate;
        DateEvidenceProvisionId = dateEvidenceProvisionId;
        ActualDateVerificationStatus = actualDateVerificationStatus;
    }

    public Guid Id { get; }

    public Guid CalculationId { get; }

    public Guid ProjectEventId { get; }

    public string EventTypeCode { get; }

    public DateOnly? PlannedDate { get; }

    public DateOnly? ActualDate { get; }

    public Guid? DateEvidenceProvisionId { get; }

    public ProjectEventDateVerificationStatus ActualDateVerificationStatus { get; }
}
