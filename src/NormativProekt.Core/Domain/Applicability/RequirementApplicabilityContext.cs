using NormativProekt.Core.Domain.Objects;
using NormativProekt.Core.Domain.Requirements;

namespace NormativProekt.Core.Domain.Applicability;

/// <summary>
/// Supplies the facts needed for one requirement applicability evaluation.
/// TerritoryPathIds must contain the object's territory and its known ancestors.
/// </summary>
public sealed class RequirementApplicabilityContext
{
    public RequirementApplicabilityContext(
        Guid projectId,
        NormativeRequirement requirement,
        RegulatedObject regulatedObject,
        DateOnly? controlDate,
        IEnumerable<ObjectCharacteristicValue> characteristics,
        IEnumerable<Guid> territoryPathIds,
        bool territoryPathComplete,
        IEnumerable<ProjectEvent> projectEvents,
        IEnumerable<ApplicabilityCondition> conditions,
        IEnumerable<ApplicabilityConditionGroup> conditionGroups,
        RequirementTemporalRule? temporalRule = null,
        IEnumerable<string>? knownAbsentCharacteristicCodes = null)
    {
        if (projectId == Guid.Empty)
        {
            throw new ArgumentException("Project identifier cannot be empty.", nameof(projectId));
        }

        ArgumentNullException.ThrowIfNull(requirement);
        ArgumentNullException.ThrowIfNull(regulatedObject);
        ArgumentNullException.ThrowIfNull(characteristics);
        ArgumentNullException.ThrowIfNull(territoryPathIds);
        ArgumentNullException.ThrowIfNull(projectEvents);
        ArgumentNullException.ThrowIfNull(conditions);
        ArgumentNullException.ThrowIfNull(conditionGroups);

        var characteristicItems = characteristics.ToArray();
        if (characteristicItems.Any(x => x is null || x.ObjectId != regulatedObject.Id))
        {
            throw new ArgumentException("Characteristics must belong to the regulated object.", nameof(characteristics));
        }

        var territoryItems = territoryPathIds.ToArray();
        if (territoryItems.Any(x => x == Guid.Empty) || territoryItems.Distinct().Count() != territoryItems.Length)
        {
            throw new ArgumentException("Territory path identifiers must be non-empty and unique.", nameof(territoryPathIds));
        }

        if (territoryPathComplete && !territoryItems.Contains(regulatedObject.TerritoryId))
        {
            throw new ArgumentException("A complete territory path must contain the object's territory.", nameof(territoryPathIds));
        }

        var absentCodes = knownAbsentCharacteristicCodes?.Select(x =>
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(x);
            return x.Trim();
        }).ToArray() ?? [];
        if (absentCodes.Distinct(StringComparer.Ordinal).Count() != absentCodes.Length
            || absentCodes.Any(code => characteristicItems.Any(value =>
                string.Equals(value.CharacteristicCode, code, StringComparison.Ordinal))))
        {
            throw new ArgumentException("Known-absent characteristic codes must be unique and cannot also have supplied values.", nameof(knownAbsentCharacteristicCodes));
        }

        var eventItems = projectEvents.ToArray();
        if (eventItems.Any(x => x is null || x.ProjectId != projectId))
        {
            throw new ArgumentException("Project events must belong to the supplied project.", nameof(projectEvents));
        }

        var conditionItems = conditions.ToArray();
        if (conditionItems.Any(x => x is null || x.RequirementId != requirement.Id)
            || conditionItems.Select(x => x.Id).Distinct().Count() != conditionItems.Length)
        {
            throw new ArgumentException("Conditions must be unique and belong to the supplied requirement.", nameof(conditions));
        }

        var groupItems = conditionGroups.ToArray();
        if (groupItems.Any(x => x is null || x.RequirementId != requirement.Id)
            || groupItems.Select(x => x.Id).Distinct().Count() != groupItems.Length)
        {
            throw new ArgumentException("Condition groups must be unique and belong to the supplied requirement.", nameof(conditionGroups));
        }

        if (temporalRule is not null && temporalRule.RequirementId != requirement.Id)
        {
            throw new ArgumentException("Temporal rule must belong to the supplied requirement.", nameof(temporalRule));
        }

        if (requirement.TemporalRuleId.HasValue
            && temporalRule is not null
            && requirement.TemporalRuleId != temporalRule.Id)
        {
            throw new ArgumentException("Temporal rule identifier does not match the requirement reference.", nameof(temporalRule));
        }

        ProjectId = projectId;
        Requirement = requirement;
        RegulatedObject = regulatedObject;
        ControlDate = controlDate;
        Characteristics = Array.AsReadOnly(characteristicItems);
        KnownAbsentCharacteristicCodes = Array.AsReadOnly(absentCodes);
        TerritoryPathIds = Array.AsReadOnly(territoryItems);
        TerritoryPathComplete = territoryPathComplete;
        ProjectEvents = Array.AsReadOnly(eventItems);
        Conditions = Array.AsReadOnly(conditionItems);
        ConditionGroups = Array.AsReadOnly(groupItems);
        TemporalRule = temporalRule;
    }

    public Guid ProjectId { get; }

    public NormativeRequirement Requirement { get; }

    public RegulatedObject RegulatedObject { get; }

    public DateOnly? ControlDate { get; }

    public IReadOnlyList<ObjectCharacteristicValue> Characteristics { get; }

    public IReadOnlyList<string> KnownAbsentCharacteristicCodes { get; }

    public IReadOnlyList<Guid> TerritoryPathIds { get; }

    public bool TerritoryPathComplete { get; }

    public IReadOnlyList<ProjectEvent> ProjectEvents { get; }

    public IReadOnlyList<ApplicabilityCondition> Conditions { get; }

    public IReadOnlyList<ApplicabilityConditionGroup> ConditionGroups { get; }

    public RequirementTemporalRule? TemporalRule { get; }
}
