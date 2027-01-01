using NormativProekt.Core.Domain.Calculations;

namespace NormativProekt.Core.Tests.Domain.Calculations;

[TestClass]
public sealed class CalculationPlanningSelectionSnapshotTests
{
    [TestMethod]
    public void Snapshot_PreservesUserSelectionSeparately()
    {
        var selectionId = Guid.NewGuid();
        var requirementId = Guid.NewGuid();
        var snapshot = new CalculationPlanningSelectionSnapshot(
            Guid.NewGuid(), selectionId, requirementId,
            "Выбрано для перспективного сценария.", DateTimeOffset.UtcNow);

        Assert.AreEqual(selectionId, snapshot.PlanningSelectionId);
        Assert.AreEqual(requirementId, snapshot.RequirementId);
        Assert.AreEqual("Выбрано для перспективного сценария.", snapshot.Rationale);
    }

    [TestMethod]
    public void Snapshot_RejectsEmptyIdentifiersAndRationale()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new CalculationPlanningSelectionSnapshot(
            Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), "Причина", DateTimeOffset.UtcNow));
        Assert.ThrowsExactly<ArgumentException>(() => new CalculationPlanningSelectionSnapshot(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), " ", DateTimeOffset.UtcNow));
    }
}
