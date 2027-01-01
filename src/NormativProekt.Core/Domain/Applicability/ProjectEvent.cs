namespace NormativProekt.Core.Domain.Applicability;

/// <summary>
/// Records a factual or planned project event without deciding whether it is
/// legally significant for any particular requirement.
/// </summary>
public sealed class ProjectEvent
{
    public ProjectEvent(
        Guid projectId,
        string eventTypeCode,
        DateOnly? plannedDate = null,
        DateOnly? actualDate = null,
        Guid? dateEvidenceProvisionId = null,
        Guid? id = null)
    {
        if (projectId == Guid.Empty)
        {
            throw new ArgumentException("Project identifier cannot be empty.", nameof(projectId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(eventTypeCode);

        if (dateEvidenceProvisionId == Guid.Empty)
        {
            throw new ArgumentException("Date evidence provision identifier cannot be empty.", nameof(dateEvidenceProvisionId));
        }

        if (dateEvidenceProvisionId.HasValue && !actualDate.HasValue)
        {
            throw new ArgumentException("Date evidence can only be attached to an actual event date.", nameof(dateEvidenceProvisionId));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Project event identifier cannot be empty.", nameof(id));
        }

        ProjectId = projectId;
        EventTypeCode = eventTypeCode.Trim();
        PlannedDate = plannedDate;
        ActualDate = actualDate;
        DateEvidenceProvisionId = dateEvidenceProvisionId;
    }

    public Guid Id { get; }

    public Guid ProjectId { get; }

    public string EventTypeCode { get; }

    public DateOnly? PlannedDate { get; }

    public DateOnly? ActualDate { get; }

    public Guid? DateEvidenceProvisionId { get; }
}
