using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Objects;
using NormativProekt.Core.Domain.Requirements;
namespace NormativProekt.Core.Domain.Applicability;

/// <summary>
/// Evaluates generic territory, temporal and characteristic conditions.
/// Missing or ambiguous facts produce Uncertain rather than an assumed result.
/// </summary>
public sealed class RequirementApplicabilityEvaluator : IRequirementApplicabilityEvaluator
{
    public RequirementApplicabilityAssessment Evaluate(
        RequirementApplicabilityContext context,
        DateTimeOffset assessedAt)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Requirement.VerificationStatus != RequirementVerificationStatus.Verified)
        {
            return Create(context, ApplicabilityStatus.Uncertain,
                "Нормативное требование не прошло проверку.", assessedAt);
        }

        var territory = EvaluateTerritory(context);
        if (territory.Status != ApplicabilityStatus.Applicable)
        {
            return Create(context, territory.Status, territory.Reason, assessedAt);
        }

        var temporal = EvaluateTime(context);
        if (temporal.Status != ApplicabilityStatus.Applicable)
        {
            return Create(context, temporal.Status, temporal.Reason, assessedAt,
                temporal.EvidenceProvisionId, temporal.ProjectEventId);
        }

        var conditions = EvaluateConditions(context);
        return Create(context, conditions.Status, conditions.Reason, assessedAt,
            temporal.EvidenceProvisionId, temporal.ProjectEventId);
    }

    private static (ApplicabilityStatus Status, string Reason) EvaluateTerritory(
        RequirementApplicabilityContext context)
    {
        var requirement = context.Requirement;
        if (requirement.TerritorialScope == RequirementTerritorialScope.Nationwide)
        {
            return (ApplicabilityStatus.Applicable, "Территориальная область действия — вся территория.");
        }

        var territoryId = requirement.TerritoryId!.Value;
        if (requirement.TerritorialScope == RequirementTerritorialScope.TerritoryOnly)
        {
            var matches = context.RegulatedObject.TerritoryId == territoryId;
            return matches
                ? (ApplicabilityStatus.Applicable, "Территория объекта совпадает с территорией требования.")
                : (ApplicabilityStatus.NotApplicable, "Территория объекта не совпадает с территорией требования.");
        }

        if (context.TerritoryPathIds.Contains(territoryId))
        {
            return (ApplicabilityStatus.Applicable, "Территория требования входит в иерархию территории объекта.");
        }

        return context.TerritoryPathComplete
            ? (ApplicabilityStatus.NotApplicable, "Территория требования не входит в иерархию территории объекта.")
            : (ApplicabilityStatus.Uncertain, "Иерархия территории объекта получена не полностью.");
    }

    private static (ApplicabilityStatus Status, string Reason, Guid? EvidenceProvisionId, Guid? ProjectEventId) EvaluateTime(
        RequirementApplicabilityContext context)
    {
        var rule = context.TemporalRule;
        if (context.Requirement.TemporalRuleId.HasValue && rule is null)
        {
            return (ApplicabilityStatus.Uncertain, "Не загружено связанное правило временной применимости.", null, null);
        }

        if (rule is null)
        {
            return (ApplicabilityStatus.Applicable, "Отдельное правило временной применимости не задано.", null, null);
        }

        if (rule.VerificationStatus != TemporalRuleVerificationStatus.Verified)
        {
            return (ApplicabilityStatus.Uncertain, "Правило временной применимости не подтверждено.", null, null);
        }

        DateOnly? relevantDate = context.ControlDate;
        Guid? legalTriggerEventId = null;
        if (rule.LegalTriggerEventTypeCode is not null)
        {
            var matchingEvents = context.ProjectEvents
                .Where(x => string.Equals(x.EventTypeCode, rule.LegalTriggerEventTypeCode, StringComparison.Ordinal))
                .ToArray();

            if (matchingEvents.Length != 1 || !matchingEvents[0].ActualDate.HasValue
                || matchingEvents[0].ActualDateVerificationStatus != ProjectEventDateVerificationStatus.Verified)
            {
                return (ApplicabilityStatus.Uncertain,
                    "Для юридически значимого события отсутствует единственная подтверждённая фактическая дата.",
                    rule.LegalTriggerProvisionId, null);
            }

            relevantDate = matchingEvents[0].ActualDate;
            legalTriggerEventId = matchingEvents[0].Id;
        }

        if ((rule.ValidFrom.HasValue || rule.ValidThrough.HasValue) && !relevantDate.HasValue)
        {
            return (ApplicabilityStatus.Uncertain, "Не задана дата для проверки периода действия требования.",
                rule.LegalTriggerProvisionId, legalTriggerEventId);
        }

        if (relevantDate.HasValue
            && ((rule.ValidFrom.HasValue && relevantDate.Value < rule.ValidFrom.Value)
                || (rule.ValidThrough.HasValue && relevantDate.Value > rule.ValidThrough.Value)))
        {
            return (ApplicabilityStatus.NotApplicable, "Требование не действует на выбранную юридически значимую дату.",
                rule.LegalTriggerProvisionId, legalTriggerEventId);
        }

        return (ApplicabilityStatus.Applicable, "Временные условия требования выполнены.",
            rule.LegalTriggerProvisionId, legalTriggerEventId);
    }

    private static (ApplicabilityStatus Status, string Reason) EvaluateConditions(
        RequirementApplicabilityContext context)
    {
        var rootId = context.Requirement.ApplicabilityRootGroupId;
        if (!rootId.HasValue)
        {
            return context.Conditions.Count == 0 && context.ConditionGroups.Count == 0
                ? (ApplicabilityStatus.Applicable, "Дополнительные условия применимости не заданы.")
                : (ApplicabilityStatus.Uncertain, "Условия существуют, но корневая логическая группа не указана.");
        }

        var conditions = context.Conditions.ToDictionary(x => x.Id);
        var groups = context.ConditionGroups.ToDictionary(x => x.Id);
        if (!groups.ContainsKey(rootId.Value))
        {
            return (ApplicabilityStatus.Uncertain, "Не найдена корневая группа условий применимости.");
        }

        var activeGroups = new HashSet<Guid>();
        var knownAbsent = context.KnownAbsentCharacteristicCodes.ToHashSet(StringComparer.Ordinal);
        var result = EvaluateGroup(rootId.Value, groups, conditions, context.Characteristics, knownAbsent, activeGroups);
        return result switch
        {
            ConditionEvaluation.Applicable => (ApplicabilityStatus.Applicable, "Все необходимые условия применимости выполнены."),
            ConditionEvaluation.NotApplicable => (ApplicabilityStatus.NotApplicable, "Условия применимости не выполнены."),
            _ => (ApplicabilityStatus.Uncertain, "Для проверки условий применимости недостаточно однозначных исходных данных.")
        };
    }

    private static ConditionEvaluation EvaluateGroup(
        Guid groupId,
        IReadOnlyDictionary<Guid, ApplicabilityConditionGroup> groups,
        IReadOnlyDictionary<Guid, ApplicabilityCondition> conditions,
        IReadOnlyList<ObjectCharacteristicValue> characteristics,
        IReadOnlySet<string> knownAbsentCharacteristicCodes,
        HashSet<Guid> activeGroups)
    {
        if (!groups.TryGetValue(groupId, out var group) || !activeGroups.Add(groupId))
        {
            return ConditionEvaluation.Uncertain;
        }

        var results = new List<ConditionEvaluation>();
        foreach (var conditionId in group.ConditionIds)
        {
            if (!conditions.TryGetValue(conditionId, out var condition))
            {
                activeGroups.Remove(groupId);
                return ConditionEvaluation.Uncertain;
            }

            results.Add(EvaluateCondition(condition, characteristics, knownAbsentCharacteristicCodes));
        }

        foreach (var childGroupId in group.ChildGroupIds)
        {
            results.Add(EvaluateGroup(childGroupId, groups, conditions, characteristics, knownAbsentCharacteristicCodes, activeGroups));
        }

        activeGroups.Remove(groupId);

        if (group.Operator == ConditionGroupOperator.All)
        {
            if (results.Contains(ConditionEvaluation.NotApplicable)) return ConditionEvaluation.NotApplicable;
            return results.All(x => x == ConditionEvaluation.Applicable)
                ? ConditionEvaluation.Applicable : ConditionEvaluation.Uncertain;
        }

        if (results.Contains(ConditionEvaluation.Applicable)) return ConditionEvaluation.Applicable;
        return results.All(x => x == ConditionEvaluation.NotApplicable)
            ? ConditionEvaluation.NotApplicable : ConditionEvaluation.Uncertain;
    }

    private static ConditionEvaluation EvaluateCondition(
        ApplicabilityCondition condition,
        IReadOnlyList<ObjectCharacteristicValue> characteristics,
        IReadOnlySet<string> knownAbsentCharacteristicCodes)
    {
        var matches = characteristics
            .Where(x => string.Equals(x.CharacteristicCode, condition.CharacteristicCode, StringComparison.Ordinal))
            .ToArray();

        if (matches.Length == 0)
        {
            if (!knownAbsentCharacteristicCodes.Contains(condition.CharacteristicCode))
                return ConditionEvaluation.Uncertain;

            return condition.Operator == ConditionOperator.DoesNotExist
                ? ConditionEvaluation.Applicable : ConditionEvaluation.NotApplicable;
        }

        if (matches.Length != 1)
        {
            return ConditionEvaluation.Uncertain;
        }

        var value = matches[0];
        if (condition.Operator == ConditionOperator.Exists)
            return ConditionEvaluation.Applicable;
        if (condition.Operator == ConditionOperator.DoesNotExist)
            return ConditionEvaluation.NotApplicable;

        var valueTypeMatches = condition.ValueType switch
        {
            ConditionValueType.Text => value.ValueType == CharacteristicValueType.Text,
            ConditionValueType.Number => value.ValueType == CharacteristicValueType.Number,
            ConditionValueType.Boolean => value.ValueType == CharacteristicValueType.Boolean,
            ConditionValueType.Date => value.ValueType == CharacteristicValueType.Date,
            _ => false
        };
        if (!valueTypeMatches)
            return ConditionEvaluation.Uncertain;

        if (condition.ValueType == ConditionValueType.Number
            && !string.Equals(value.UnitCode, condition.UnitCode, StringComparison.Ordinal))
        {
            return ConditionEvaluation.Uncertain;
        }

        bool comparison;
        switch (condition.ValueType)
        {
            case ConditionValueType.Text:
                if (condition.Operator is not (ConditionOperator.Equal or ConditionOperator.NotEqual))
                    return ConditionEvaluation.Uncertain;
                comparison = string.Equals(value.TextValue, condition.TextValue, StringComparison.Ordinal);
                break;
            case ConditionValueType.Number:
                comparison = Compare(value.NumberValue!.Value, condition.NumberValue!.Value, condition.Operator);
                break;
            case ConditionValueType.Boolean:
                if (condition.Operator is not (ConditionOperator.Equal or ConditionOperator.NotEqual))
                    return ConditionEvaluation.Uncertain;
                comparison = value.BooleanValue == condition.BooleanValue;
                break;
            case ConditionValueType.Date:
                comparison = Compare(value.DateValue!.Value, condition.DateValue!.Value, condition.Operator);
                break;
            default:
                return ConditionEvaluation.Uncertain;
        }

        if (condition.Operator == ConditionOperator.NotEqual
            && condition.ValueType is (ConditionValueType.Text or ConditionValueType.Boolean))
        {
            comparison = !comparison;
        }

        return comparison ? ConditionEvaluation.Applicable : ConditionEvaluation.NotApplicable;
    }

    private static bool Compare<T>(T actual, T expected, ConditionOperator operation)
        where T : IComparable<T>
    {
        var comparison = actual.CompareTo(expected);
        return operation switch
        {
            ConditionOperator.Equal => comparison == 0,
            ConditionOperator.NotEqual => comparison != 0,
            ConditionOperator.GreaterThan => comparison > 0,
            ConditionOperator.GreaterThanOrEqual => comparison >= 0,
            ConditionOperator.LessThan => comparison < 0,
            ConditionOperator.LessThanOrEqual => comparison <= 0,
            _ => false
        };
    }

    private static RequirementApplicabilityAssessment Create(
        RequirementApplicabilityContext context,
        ApplicabilityStatus status,
        string reason,
        DateTimeOffset assessedAt,
        Guid? evidenceProvisionId = null,
        Guid? projectEventId = null) =>
        new(
            context.Requirement.Id,
            status,
            reason,
            assessedAt,
            projectEventId: projectEventId,
            evidenceProvisionIds: evidenceProvisionId.HasValue
                && evidenceProvisionId.Value != context.Requirement.ProvisionId
                    ? [context.Requirement.ProvisionId, evidenceProvisionId.Value]
                    : [context.Requirement.ProvisionId]);

    private enum ConditionEvaluation
    {
        Applicable,
        NotApplicable,
        Uncertain
    }
}
