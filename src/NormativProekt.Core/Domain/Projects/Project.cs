namespace NormativProekt.Core.Domain.Projects;

/// <summary>
/// Stores a project identity and its selected normative planning mode.
/// Legal applicability remains an independent assessment for each requirement.
/// </summary>
public sealed class Project
{
    public Project(
        string name,
        NormativePlanningMode normativePlanningMode = NormativePlanningMode.CurrentRequirements,
        DateOnly? controlDate = null,
        DateOnly? planningDate = null,
        Guid? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (!Enum.IsDefined(normativePlanningMode))
        {
            throw new ArgumentOutOfRangeException(nameof(normativePlanningMode));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Project identifier cannot be empty.", nameof(id));
        }

        Name = name.Trim();
        NormativePlanningMode = normativePlanningMode;
        ControlDate = controlDate;
        PlanningDate = planningDate;
    }

    public Guid Id { get; }

    public string Name { get; }

    public NormativePlanningMode NormativePlanningMode { get; }

    public DateOnly? ControlDate { get; }

    public DateOnly? PlanningDate { get; }
}

public enum NormativePlanningMode
{
    CurrentRequirements = 1,
    FutureRequirements = 2,
    LegallySignificantDate = 3,
    CompareEditions = 4
}
