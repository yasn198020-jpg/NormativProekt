using NormativProekt.Core.Domain.Calculations;

namespace NormativProekt.Core.Tests.Domain.Calculations;

[TestClass]
public sealed class CalculationInputSnapshotTests
{
    [TestMethod]
    public void InputSnapshot_PreservesTypedValueAndOrigin()
    {
        var calculationId = Guid.NewGuid();
        var sourceId = Guid.NewGuid();
        var snapshot = new CalculationInputSnapshot(
            calculationId, "total-area", CalculationValueType.Number, "UserInput",
            numberValue: 1500m, unitCode: "m2", sourceReferenceId: sourceId);

        Assert.AreEqual(calculationId, snapshot.CalculationId);
        Assert.AreEqual(1500m, snapshot.NumberValue);
        Assert.AreEqual("UserInput", snapshot.Origin);
        Assert.AreEqual(sourceId, snapshot.SourceReferenceId);
    }

    [TestMethod]
    public void InputSnapshot_RejectsAmbiguousValuesAndUnitOnText()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new CalculationInputSnapshot(
            Guid.NewGuid(), "area", CalculationValueType.Number, "UserInput"));
        Assert.ThrowsExactly<ArgumentException>(() => new CalculationInputSnapshot(
            Guid.NewGuid(), "area", CalculationValueType.Text, "UserInput",
            textValue: "100", unitCode: "m2"));
    }

    [TestMethod]
    public void EventSnapshot_PreservesPlannedAndActualDates()
    {
        var snapshot = new CalculationEventSnapshot(
            Guid.NewGuid(), Guid.NewGuid(), "permit", new DateOnly(2027, 2, 1),
            new DateOnly(2027, 2, 3), Guid.NewGuid());

        Assert.AreEqual(new DateOnly(2027, 2, 1), snapshot.PlannedDate);
        Assert.AreEqual(new DateOnly(2027, 2, 3), snapshot.ActualDate);
        Assert.IsNotNull(snapshot.DateEvidenceProvisionId);
    }
}
