using NormativProekt.Core.Domain.Applicability;
using NormativProekt.Core.Domain.Objects;
using NormativProekt.Core.Domain.Requirements;

namespace NormativProekt.Core.Tests.Domain.Applicability;

[TestClass]
public sealed class RequirementApplicabilityEvaluatorTests
{
    private static readonly DateTimeOffset AssessedAt =
        new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void Evaluate_ReturnsApplicableForVerifiedNationwideRequirementWithoutConditions()
    {
        var requirement = new NormativeRequirement(
            Guid.NewGuid(), "required-count", RequirementValueKind.FixedNumeric,
            RequirementVerificationStatus.Verified, numericValue: 10m);
        var item = new RegulatedObject("building", Guid.NewGuid());
        var context = new RequirementApplicabilityContext(
            Guid.NewGuid(), requirement, item, new DateOnly(2027, 1, 1),
            [], [item.TerritoryId], true, [], [], []);

        var result = new RequirementApplicabilityEvaluator().Evaluate(context, AssessedAt);

        Assert.AreEqual(ApplicabilityStatus.Applicable, result.Status);
    }

    [TestMethod]
    public void Evaluate_ReturnsUncertainWhenRequirementIsNotVerified()
    {
        var requirement = new NormativeRequirement(
            Guid.NewGuid(), "required-count", RequirementValueKind.FixedNumeric, numericValue: 10m);
        var item = new RegulatedObject("building", Guid.NewGuid());
        var context = new RequirementApplicabilityContext(
            Guid.NewGuid(), requirement, item, null, [], [item.TerritoryId], true, [], [], []);

        var result = new RequirementApplicabilityEvaluator().Evaluate(context, AssessedAt);

        Assert.AreEqual(ApplicabilityStatus.Uncertain, result.Status);
    }

    [TestMethod]
    public void Evaluate_UsesCompleteTerritoryPathForDescendantScope()
    {
        var parentTerritoryId = Guid.NewGuid();
        var objectTerritoryId = Guid.NewGuid();
        var requirement = new NormativeRequirement(
            Guid.NewGuid(), "required-count", RequirementValueKind.FixedNumeric, RequirementVerificationStatus.Verified, numericValue: 10m,
            territorialScope: RequirementTerritorialScope.TerritoryAndDescendants,
            territoryId: parentTerritoryId);
        var item = new RegulatedObject("building", objectTerritoryId);
        var context = new RequirementApplicabilityContext(
            Guid.NewGuid(), requirement, item, null, [],
            [objectTerritoryId, parentTerritoryId], true, [], [], []);

        var result = new RequirementApplicabilityEvaluator().Evaluate(context, AssessedAt);

        Assert.AreEqual(ApplicabilityStatus.Applicable, result.Status);
    }

    [TestMethod]
    public void Evaluate_ReturnsUncertainForUnknownLegalTriggerDate()
    {
        var requirementId = Guid.NewGuid();
        var temporalId = Guid.NewGuid();
        var provisionId = Guid.NewGuid();
        var requirement = new NormativeRequirement(
            Guid.NewGuid(), "required-count", RequirementValueKind.FixedNumeric, RequirementVerificationStatus.Verified, numericValue: 10m,
            temporalRuleId: temporalId);
        var temporal = new RequirementTemporalRule(
            requirement.Id, legalTriggerEventTypeCode: "permit-application",
            legalTriggerProvisionId: provisionId, verificationStatus: TemporalRuleVerificationStatus.Verified,
            id: temporalId);
        var item = new RegulatedObject("building", Guid.NewGuid());
        var context = new RequirementApplicabilityContext(
            Guid.NewGuid(), requirement, item, new DateOnly(2027, 1, 1),
            [], [item.TerritoryId], true, [], [], [], temporal);

        var result = new RequirementApplicabilityEvaluator().Evaluate(context, AssessedAt);

        Assert.AreEqual(ApplicabilityStatus.Uncertain, result.Status);
        Assert.IsTrue(result.EvidenceProvisionIds.Contains(provisionId));
        Assert.AreEqual(2, result.EvidenceProvisionIds.Count);
    }

    [TestMethod]
    public void Evaluate_UsesAllConditionGroupAndTypedCharacteristic()
    {
        var requirementId = Guid.NewGuid();
        var rootId = Guid.NewGuid();
        var requirement = new NormativeRequirement(
            Guid.NewGuid(), "required-count", RequirementValueKind.FixedNumeric, RequirementVerificationStatus.Verified, numericValue: 10m,
            applicabilityRootGroupId: rootId);
        var condition = new ApplicabilityCondition(
            requirement.Id, "storeys", ConditionOperator.GreaterThanOrEqual,
            ConditionValueType.Number, numberValue: 5m);
        var group = new ApplicabilityConditionGroup(
            requirement.Id, ConditionGroupOperator.All, [condition.Id], id: rootId);
        var item = new RegulatedObject("building", Guid.NewGuid());
        var characteristic = new ObjectCharacteristicValue(
            item.Id, "storeys", CharacteristicValueType.Number, CharacteristicValueOrigin.UserInput,
            numberValue: 8m);
        var context = new RequirementApplicabilityContext(
            Guid.NewGuid(), requirement, item, null, [characteristic],
            [item.TerritoryId], true, [], [condition], [group]);

        var result = new RequirementApplicabilityEvaluator().Evaluate(context, AssessedAt);

        Assert.AreEqual(ApplicabilityStatus.Applicable, result.Status);
    }

    [TestMethod]
    public void Evaluate_DoesNotAssumeMissingCharacteristicIsFalse()
    {
        var requirementId = Guid.NewGuid();
        var rootId = Guid.NewGuid();
        var requirement = new NormativeRequirement(
            Guid.NewGuid(), "required-count", RequirementValueKind.FixedNumeric, numericValue: 10m,
            applicabilityRootGroupId: rootId);
        var condition = new ApplicabilityCondition(
            requirement.Id, "storeys", ConditionOperator.GreaterThan,
            ConditionValueType.Number, numberValue: 5m);
        var group = new ApplicabilityConditionGroup(
            requirement.Id, ConditionGroupOperator.All, [condition.Id], id: rootId);
        var item = new RegulatedObject("building", Guid.NewGuid());
        var context = new RequirementApplicabilityContext(
            Guid.NewGuid(), requirement, item, null, [],
            [item.TerritoryId], true, [], [condition], [group]);

        var result = new RequirementApplicabilityEvaluator().Evaluate(context, AssessedAt);

        Assert.AreEqual(ApplicabilityStatus.Uncertain, result.Status);
    }
}
