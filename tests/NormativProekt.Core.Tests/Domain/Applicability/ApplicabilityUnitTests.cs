using NormativProekt.Core.Domain.Applicability;
using NormativProekt.Core.Domain.Objects;
using NormativProekt.Core.Domain.Requirements;

namespace NormativProekt.Core.Tests.Domain.Applicability;

[TestClass]
public sealed class ApplicabilityUnitTests
{
    [TestMethod]
    public void Evaluate_ReturnsUncertainWhenNumericUnitsDiffer()
    {
        var requirement = new NormativeRequirement(
            Guid.NewGuid(), "count", RequirementValueKind.FixedNumeric, numericValue: 1m,
            applicabilityRootGroupId: Guid.NewGuid());
        var condition = new ApplicabilityCondition(
            requirement.Id, "area", ConditionOperator.GreaterThan,
            ConditionValueType.Number, numberValue: 100m, unitCode: "m2");
        var group = new ApplicabilityConditionGroup(
            requirement.Id, ConditionGroupOperator.All, [condition.Id],
            id: requirement.ApplicabilityRootGroupId);
        var item = new RegulatedObject("building", Guid.NewGuid());
        var value = new ObjectCharacteristicValue(
            item.Id, "area", CharacteristicValueType.Number, CharacteristicValueOrigin.UserInput,
            numberValue: 150m, unitCode: "ft2");
        var context = new RequirementApplicabilityContext(
            Guid.NewGuid(), requirement, item, null, [value], [item.TerritoryId], true,
            [], [condition], [group]);

        var result = new RequirementApplicabilityEvaluator().Evaluate(context, DateTimeOffset.UtcNow);

        Assert.AreEqual(ApplicabilityStatus.Uncertain, result.Status);
    }
}
