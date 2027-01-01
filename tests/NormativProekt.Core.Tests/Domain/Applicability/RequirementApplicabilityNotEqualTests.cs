using NormativProekt.Core.Domain.Applicability;
using NormativProekt.Core.Domain.Objects;
using NormativProekt.Core.Domain.Requirements;

namespace NormativProekt.Core.Tests.Domain.Applicability;

[TestClass]
public sealed class RequirementApplicabilityNotEqualTests
{
    [TestMethod]
    public void Evaluate_NumericNotEqualUsesActualInequality()
    {
        var requirement = new NormativeRequirement(
            Guid.NewGuid(), "count", RequirementValueKind.FixedNumeric, RequirementVerificationStatus.Verified, numericValue: 1m,
            applicabilityRootGroupId: Guid.NewGuid());
        var rootId = requirement.ApplicabilityRootGroupId!.Value;
        var condition = new ApplicabilityCondition(
            requirement.Id, "storeys", ConditionOperator.NotEqual,
            ConditionValueType.Number, numberValue: 5m);
        var group = new ApplicabilityConditionGroup(
            requirement.Id, ConditionGroupOperator.All, [condition.Id], id: rootId);
        var item = new RegulatedObject("building", Guid.NewGuid());
        var actual = new ObjectCharacteristicValue(
            item.Id, "storeys", CharacteristicValueType.Number, CharacteristicValueOrigin.UserInput,
            numberValue: 8m);
        var context = new RequirementApplicabilityContext(
            Guid.NewGuid(), requirement, item, null, [actual], [item.TerritoryId], true,
            [], [condition], [group]);

        var result = new RequirementApplicabilityEvaluator().Evaluate(context, DateTimeOffset.UtcNow);

        Assert.AreEqual(ApplicabilityStatus.Applicable, result.Status);
    }
}
