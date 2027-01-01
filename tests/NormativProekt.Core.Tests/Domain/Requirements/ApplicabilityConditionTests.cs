using NormativProekt.Core.Domain.Requirements;

namespace NormativProekt.Core.Tests.Domain.Requirements;

[TestClass]
public sealed class ApplicabilityConditionTests
{
    [TestMethod]
    public void Condition_StoresNumericComparison()
    {
        var requirementId = Guid.NewGuid();
        var condition = new ApplicabilityCondition(
            requirementId, "storeys", ConditionOperator.GreaterThanOrEqual,
            ConditionValueType.Number, numberValue: 5m);

        Assert.AreEqual(requirementId, condition.RequirementId);
        Assert.AreEqual("storeys", condition.CharacteristicCode);
        Assert.AreEqual(5m, condition.NumberValue);
    }

    [TestMethod]
    public void Condition_StoresFalseAndDateValues()
    {
        var boolean = new ApplicabilityCondition(
            Guid.NewGuid(), "has-basement", ConditionOperator.Equal,
            ConditionValueType.Boolean, booleanValue: false);
        var date = new ApplicabilityCondition(
            Guid.NewGuid(), "commissioning-date", ConditionOperator.LessThan,
            ConditionValueType.Date, dateValue: new DateOnly(2027, 1, 1));

        Assert.AreEqual(false, boolean.BooleanValue);
        Assert.AreEqual(new DateOnly(2027, 1, 1), date.DateValue);
    }

    [TestMethod]
    public void Condition_AllowsExistenceOperatorWithoutValue()
    {
        var condition = new ApplicabilityCondition(
            Guid.NewGuid(), "building-class", ConditionOperator.Exists);

        Assert.IsNull(condition.ValueType);
        Assert.IsNull(condition.TextValue);
    }

    [TestMethod]
    public void Condition_RejectsMissingOrMismatchedExpectedValue()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new ApplicabilityCondition(
            Guid.NewGuid(), "area", ConditionOperator.GreaterThan, ConditionValueType.Number));
        Assert.ThrowsExactly<ArgumentException>(() => new ApplicabilityCondition(
            Guid.NewGuid(), "area", ConditionOperator.Equal, ConditionValueType.Number, textValue: "100"));
        Assert.ThrowsExactly<ArgumentException>(() => new ApplicabilityCondition(
            Guid.NewGuid(), "area", ConditionOperator.Exists, ConditionValueType.Text, textValue: "x"));
    }

    [TestMethod]
    public void ConditionGroup_StoresAllAnyAndNestedReferences()
    {
        var conditionId = Guid.NewGuid();
        var childGroupId = Guid.NewGuid();
        var group = new ApplicabilityConditionGroup(
            Guid.NewGuid(), ConditionGroupOperator.All, [conditionId], [childGroupId]);

        Assert.AreEqual(ConditionGroupOperator.All, group.Operator);
        CollectionAssert.AreEqual(new[] { conditionId }, group.ConditionIds.ToArray());
        CollectionAssert.AreEqual(new[] { childGroupId }, group.ChildGroupIds.ToArray());
    }

    [TestMethod]
    public void ConditionGroup_RejectsEmptyOrInvalidReferences()
    {
        var requirementId = Guid.NewGuid();
        Assert.ThrowsExactly<ArgumentException>(() =>
            new ApplicabilityConditionGroup(requirementId, ConditionGroupOperator.All, []));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new ApplicabilityConditionGroup(requirementId, ConditionGroupOperator.Any, [Guid.Empty]));
        var duplicateConditionId = Guid.NewGuid();
        Assert.ThrowsExactly<ArgumentException>(() =>
            new ApplicabilityConditionGroup(requirementId, ConditionGroupOperator.All, [duplicateConditionId, duplicateConditionId]));
    }
}
