using NormativProekt.Core.Domain.Projects;

namespace NormativProekt.Core.Domain.Calculations;

/// <summary>
/// Identifies one immutable calculation run and the versions required to reproduce it.
/// </summary>
public sealed class CalculationRecord
{
    public CalculationRecord(
        Guid projectId,
        Guid objectId,
        string moduleCode,
        string moduleVersion,
        string coreVersion,
        DateTimeOffset calculatedAt,
        CalculationOutcomeStatus status,
        string summary,
        NormativePlanningMode normativePlanningMode = NormativePlanningMode.CurrentRequirements,
        DateOnly? controlDate = null,
        DateOnly? planningDate = null,
        Guid? id = null)
    {
        if (projectId == Guid.Empty)
        {
            throw new ArgumentException("Project identifier cannot be empty.", nameof(projectId));
        }

        if (objectId == Guid.Empty)
        {
            throw new ArgumentException("Object identifier cannot be empty.", nameof(objectId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(moduleCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(coreVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(summary);

        if (calculatedAt == default)
        {
            throw new ArgumentOutOfRangeException(nameof(calculatedAt));
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        if (!Enum.IsDefined(normativePlanningMode))
        {
            throw new ArgumentOutOfRangeException(nameof(normativePlanningMode));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Calculation identifier cannot be empty.", nameof(id));
        }

        ProjectId = projectId;
        ObjectId = objectId;
        ModuleCode = moduleCode.Trim();
        ModuleVersion = moduleVersion.Trim();
        CoreVersion = coreVersion.Trim();
        CalculatedAtUtc = calculatedAt.ToUniversalTime();
        Status = status;
        Summary = summary.Trim();
        NormativePlanningMode = normativePlanningMode;
        ControlDate = controlDate;
        PlanningDate = planningDate;
    }

    public Guid Id { get; }

    public Guid ProjectId { get; }

    public Guid ObjectId { get; }

    public string ModuleCode { get; }

    public string ModuleVersion { get; }

    public string CoreVersion { get; }

    public DateTimeOffset CalculatedAtUtc { get; }

    public CalculationOutcomeStatus Status { get; }

    public string Summary { get; }

    public NormativePlanningMode NormativePlanningMode { get; }

    public DateOnly? ControlDate { get; }

    public DateOnly? PlanningDate { get; }
}

public enum CalculationOutcomeStatus
{
    Confirmed = 1,
    Preliminary = 2,
    Impossible = 3
}
