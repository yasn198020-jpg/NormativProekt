using NormativProekt.Core.Domain.Applicability;
using NormativProekt.Core.Domain.Objects;
using NormativProekt.Core.Domain.Requirements;

namespace NormativProekt.Core.Tests.Domain.Applicability;

[TestClass]
public sealed class KnownAbsentCharacteristicTests
{
    [TestMethod]
    public void Evaluate_DoesNotExistIsApplicableOnlyWhenAbsenceIsKnown()
    {
        var requirement = new NormativeRequirement(
            Guid.NewGuid(), "count", RequirementValueKind.FixedNumeric, RequirementVerificationStatus.Verified, numericValue: 1m,
            applicabilityRootGroupId: Guid.NewGuid());
        var condition = new ApplicabilityCondition(
            requirement.Id, "basement", ConditionOperator.DoesNotExist);
        var group = new ApplicabilityConditionGroup(
            requirement.Id, ConditionGroupOperator.All, [condition.Id],
            id: requirement.ApplicabilityRootGroupId);
        var item = new RegulatedObject("building", Guid.NewGuid());

        var unknown = new RequirementApplicabilityContext(
            Guid.NewGuid(), requirement, item, null, [], [item.TerritoryId], true,
            [], [condition], [group]);
        var knownAbsent = new RequirementApplicabilityContext(
            Guid.NewGuid(), requirement, item, null, [], [item.TerritoryId], true,
            [], [condition], [group], knownAbsentCharacteristicCodes: ["basement"]);

        var evaluator = new RequirementApplicabilityEvaluator();

        Assert.AreEqual(ApplicabilityStatus.Uncertain, evaluator.Evaluate(unknown, DateTimeOffset.UtcNow).Status);
        Assert.AreEqual(ApplicabilityStatus.Applicable, evaluator.Evaluate(knownAbsent, DateTimeOffset.UtcNow).Status);
    }
}
