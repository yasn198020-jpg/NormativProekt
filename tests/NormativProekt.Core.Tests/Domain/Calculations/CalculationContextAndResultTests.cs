using NormativProekt.Core.Domain.Calculations;
using NormativProekt.Core.Domain.Objects;
using NormativProekt.Core.Domain.Projects;

namespace NormativProekt.Core.Tests.Domain.Calculations;

[TestClass]
public sealed class CalculationContextAndResultTests
{
    [TestMethod]
    public void Context_StoresOnlyCharacteristicsForSuppliedObject()
    {
        var item = new RegulatedObject("building", Guid.NewGuid());
        var characteristic = new ObjectCharacteristicValue(
            item.Id, "area", CharacteristicValueType.Number, CharacteristicValueOrigin.UserInput,
            numberValue: 100m, unitCode: "m2");

        var project = new Project("Test");
        var projectObject = new ProjectObject(project.Id, item.Id);
        var context = new CalculationContext(
            project, projectObject, item, new DateOnly(2027, 1, 1),
            [characteristic], []);

        Assert.AreEqual(item.Id, context.RegulatedObject.Id);
        Assert.AreEqual(project.Id, context.ProjectObject.ProjectId);
        Assert.AreEqual(1, context.Characteristics.Count);
        Assert.AreEqual(new DateOnly(2027, 1, 1), context.ControlDate);
    }

    [TestMethod]
    public void Context_RejectsCharacteristicForAnotherObject()
    {
        var item = new RegulatedObject("building", Guid.NewGuid());
        var otherValue = new ObjectCharacteristicValue(
            Guid.NewGuid(), "area", CharacteristicValueType.Number, CharacteristicValueOrigin.UserInput,
            numberValue: 100m);

        var project = new Project("Test");
        var projectObject = new ProjectObject(project.Id, item.Id);
        Assert.ThrowsExactly<ArgumentException>(() => new CalculationContext(
            project, projectObject, item, null, [otherValue], []));
    }

    [TestMethod]
    public void Result_AcceptsOnlyComponentsOfItsCalculationAndOrdersTrace()
    {
        var record = new CalculationRecord(
            Guid.NewGuid(), Guid.NewGuid(), "sample", "1.0", "1.0",
            DateTimeOffset.UtcNow, CalculationOutcomeStatus.Preliminary, "Готово");
        var second = new CalculationTraceStep(record.Id, 2, "sum", "Сумма.", 20m);
        var first = new CalculationTraceStep(record.Id, 1, "multiply", "Умножение.", 10m);

        var result = new CalculationResult(record, [], [second, first], [], []);

        Assert.AreEqual(1, result.TraceSteps[0].Sequence);
        Assert.AreEqual(2, result.TraceSteps[1].Sequence);
    }

    [TestMethod]
    public void Result_RejectsForeignChildAndDuplicateTraceSequence()
    {
        var record = new CalculationRecord(
            Guid.NewGuid(), Guid.NewGuid(), "sample", "1.0", "1.0",
            DateTimeOffset.UtcNow, CalculationOutcomeStatus.Preliminary, "Проверка");
        var foreign = new CalculationWarning(
            Guid.NewGuid(), "warning", "Предупреждение", CalculationWarningSeverity.Warning);

        Assert.ThrowsExactly<ArgumentException>(() =>
            new CalculationResult(record, [], [], [], [foreign]));

        var duplicateA = new CalculationTraceStep(record.Id, 1, "a", "Шаг A.");
        var duplicateB = new CalculationTraceStep(record.Id, 1, "b", "Шаг B.");
        Assert.ThrowsExactly<ArgumentException>(() =>
            new CalculationResult(record, [], [duplicateA, duplicateB], [], []));
    }
}
