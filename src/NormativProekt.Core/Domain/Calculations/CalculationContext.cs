using NormativProekt.Core.Domain.Applicability;
using NormativProekt.Core.Domain.Objects;
using NormativProekt.Core.Domain.Requirements;

namespace NormativProekt.Core.Domain.Calculations;

/// <summary>
/// Supplies a calculation module with platform-neutral project, object and
/// candidate requirement data. It contains no persistence or UI services.
/// </summary>
public sealed class CalculationContext
{
    public CalculationContext(
        Guid projectId,
        RegulatedObject regulatedObject,
        DateOnly? controlDate,
        IEnumerable<ObjectCharacteristicValue> characteristics,
        IEnumerable<NormativeRequirement> requirementCandidates,
        IEnumerable<RequirementApplicabilityAssessment>? applicabilityAssessments = null)
    {
        if (projectId == Guid.Empty)
        {
            throw new ArgumentException("Project identifier cannot be empty.", nameof(projectId));
        }

        ArgumentNullException.ThrowIfNull(regulatedObject);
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
        var requirementIds = requirements.Select(x => x.Id).ToHashSet();
        if (assessments.Any(x => x is null || !requirementIds.Contains(x.RequirementId)))
        {
            throw new ArgumentException("Every applicability assessment must refer to a supplied requirement candidate.", nameof(applicabilityAssessments));
        }

        ProjectId = projectId;
        RegulatedObject = regulatedObject;
        ControlDate = controlDate;
        Characteristics = Array.AsReadOnly(characteristicItems);
        RequirementCandidates = Array.AsReadOnly(requirements);
        ApplicabilityAssessments = Array.AsReadOnly(assessments);
    }

    public Guid ProjectId { get; }

    public RegulatedObject RegulatedObject { get; }

    public DateOnly? ControlDate { get; }

    public IReadOnlyList<ObjectCharacteristicValue> Characteristics { get; }

    public IReadOnlyList<NormativeRequirement> RequirementCandidates { get; }

    public IReadOnlyList<RequirementApplicabilityAssessment> ApplicabilityAssessments { get; }
}
