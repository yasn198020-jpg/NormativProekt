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
        ProjectEventDateVerificationStatus actualDateVerificationStatus = ProjectEventDateVerificationStatus.PendingReview,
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
            throw new ArgumentException("Project event identifier cannot be empty.", nameof(id));
        }

        ProjectId = projectId;
        EventTypeCode = eventTypeCode.Trim();
        PlannedDate = plannedDate;
        ActualDate = actualDate;
        DateEvidenceProvisionId = dateEvidenceProvisionId;
        ActualDateVerificationStatus = actualDateVerificationStatus;
    }

    public Guid Id { get; }

    public Guid ProjectId { get; }

    public string EventTypeCode { get; }

    public DateOnly? PlannedDate { get; }

    public DateOnly? ActualDate { get; }

    public Guid? DateEvidenceProvisionId { get; }

    public ProjectEventDateVerificationStatus ActualDateVerificationStatus { get; }
}

public enum ProjectEventDateVerificationStatus
{
    PendingReview = 1,
    Verified = 2,
    Rejected = 3
}
