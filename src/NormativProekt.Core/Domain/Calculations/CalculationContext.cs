using NormativProekt.Core.Domain.Applicability;
using NormativProekt.Core.Domain.Objects;
using NormativProekt.Core.Domain.Requirements;
using NormativProekt.Core.Domain.Projects;

namespace NormativProekt.Core.Domain.Calculations;

/// <summary>
/// Supplies a calculation module with platform-neutral project, object and
/// candidate requirement data. It contains no persistence or UI services.
/// </summary>
public sealed class CalculationContext
{
    public CalculationContext(
        Project project,
        ProjectObject projectObject,
        RegulatedObject regulatedObject,
        DateOnly? controlDate,
        IEnumerable<ObjectCharacteristicValue> characteristics,
        IEnumerable<NormativeRequirement> requirementCandidates,
        IEnumerable<RequirementApplicabilityAssessment>? applicabilityAssessments = null,
        IEnumerable<ProjectEvent>? projectEvents = null,
        IEnumerable<RequirementConflict>? conflicts = null,
        IEnumerable<RequirementPlanningSelection>? planningSelections = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(projectObject);
        ArgumentNullException.ThrowIfNull(regulatedObject);

        if (projectObject.ProjectId != project.Id || projectObject.RegulatedObjectId != regulatedObject.Id)
        {
            throw new ArgumentException("Project-object association does not match the supplied project and object.", nameof(projectObject));
        }
        ArgumentNullException.ThrowIfNull(characteristics);
        ArgumentNullException.ThrowIfNull(requirementCandidates);

        var characteristicItems = characteristics.ToArray();
        if (characteristicItems.Any(x => x is null || x.ObjectId != regulatedObject.Id))
        {
            throw new ArgumentException("All characteristics must belong to the supplied object.", nameof(characteristics));
        }

        var requirements = requirementCandidates.ToArray();
        if (requirements.Any(x => x is null))
        {
            throw new ArgumentException("Requirement candidates cannot contain null values.", nameof(requirementCandidates));
        }

        var assessments = applicabilityAssessments?.ToArray() ?? [];
        var eventItems = projectEvents?.ToArray() ?? [];
        var conflictItems = conflicts?.ToArray() ?? [];
        var selectionItems = planningSelections?.ToArray() ?? [];
        if (eventItems.Any(x => x is null || x.ProjectId != project.Id))
        {
            throw new ArgumentException("Project events must belong to the supplied project.", nameof(projectEvents));
        }

        var requirementIds = requirements.Select(x => x.Id).ToHashSet();
        if (assessments.Any(x => x is null || !requirementIds.Contains(x.RequirementId)))
        {
            throw new ArgumentException("Every applicability assessment must refer to a supplied requirement candidate.", nameof(applicabilityAssessments));
        }

        if (conflictItems.Any(x => x is null || x.RequirementIds.Any(id => !requirementIds.Contains(id))))
        {
            throw new ArgumentException("Every requirement conflict must refer only to supplied requirement candidates.", nameof(conflicts));
        }

        if (selectionItems.Any(x => x is null || x.ProjectId != project.Id || !requirementIds.Contains(x.RequirementId)))
        {
            throw new ArgumentException("Every planning selection must belong to the supplied project and a supplied requirement candidate.", nameof(planningSelections));
        }

        Project = project;
        ProjectObject = projectObject;
        ProjectId = project.Id;
        RegulatedObject = regulatedObject;
        ControlDate = controlDate;
        Characteristics = Array.AsReadOnly(characteristicItems);
        RequirementCandidates = Array.AsReadOnly(requirements);
        ApplicabilityAssessments = Array.AsReadOnly(assessments);
        ProjectEvents = Array.AsReadOnly(eventItems);
        Conflicts = Array.AsReadOnly(conflictItems);
        PlanningSelections = Array.AsReadOnly(selectionItems);
    }

    public Project Project { get; }

    public ProjectObject ProjectObject { get; }

    public Guid ProjectId { get; }

    public RegulatedObject RegulatedObject { get; }

    public DateOnly? ControlDate { get; }

    public IReadOnlyList<ObjectCharacteristicValue> Characteristics { get; }

    public IReadOnlyList<NormativeRequirement> RequirementCandidates { get; }

    public IReadOnlyList<RequirementApplicabilityAssessment> ApplicabilityAssessments { get; }

    public IReadOnlyList<ProjectEvent> ProjectEvents { get; }

    public IReadOnlyList<RequirementConflict> Conflicts { get; }

    public IReadOnlyList<RequirementPlanningSelection> PlanningSelections { get; }
}
