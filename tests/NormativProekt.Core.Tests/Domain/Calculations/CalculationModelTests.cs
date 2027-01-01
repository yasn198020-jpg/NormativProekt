using NormativProekt.Core.Domain.Calculations;
using NormativProekt.Core.Domain.Projects;

namespace NormativProekt.Core.Tests.Domain.Calculations;

[TestClass]
public sealed class CalculationModelTests
{
    [TestMethod]
    public void CalculationRecord_StoresVersionsAndNormalizesTime()
    {
        var time = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.FromHours(3));
        var record = new CalculationRecord(
            Guid.NewGuid(), Guid.NewGuid(), "parking", "1.0.0", "1.0.0",
            time, CalculationOutcomeStatus.Preliminary, "Предварительный результат",
            NormativePlanningMode.FutureRequirements, new DateOnly(2027, 1, 1), new DateOnly(2028, 1, 1));

        Assert.AreEqual(time.ToUniversalTime(), record.CalculatedAtUtc);
        Assert.AreEqual("parking", record.ModuleCode);
        Assert.AreEqual(CalculationOutcomeStatus.Preliminary, record.Status);
        Assert.AreEqual(NormativePlanningMode.FutureRequirements, record.NormativePlanningMode);
        Assert.AreEqual(new DateOnly(2027, 1, 1), record.ControlDate);
        Assert.AreEqual(new DateOnly(2028, 1, 1), record.PlanningDate);
    }

    [TestMethod]
    public void CalculationResultValue_StoresFalseAndNumericValues()
    {
        var calculationId = Guid.NewGuid();
        var flag = new CalculationResultValue(
            calculationId, "is-compliant", CalculationValueType.Boolean, booleanValue: false);
        var number = new CalculationResultValue(
            calculationId, "required-count", CalculationValueType.Number, numberValue: 25m, unitCode: "place");

        Assert.AreEqual(false, flag.BooleanValue);
        Assert.AreEqual(25m, number.NumberValue);
        Assert.AreEqual("place", number.UnitCode);
    }

    [TestMethod]
    public void CalculationResultValue_RejectsAmbiguousValues()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new CalculationResultValue(
            Guid.NewGuid(), "count", CalculationValueType.Number));
        Assert.ThrowsExactly<ArgumentException>(() => new CalculationResultValue(
            Guid.NewGuid(), "count", CalculationValueType.Number, numberValue: 2m, textValue: "two"));
    }

    [TestMethod]
    public void TraceStep_StoresOrderedStepAndReferences()
    {
        var calculationId = Guid.NewGuid();
        var formulaNodeId = Guid.NewGuid();
        var step = new CalculationTraceStep(
            calculationId, 1, "multiply", "Площадь умножена на нормативный показатель.",
            125m, "place", formulaNodeId);

        Assert.AreEqual(1, step.Sequence);
        Assert.AreEqual(125m, step.NumericResult);
        Assert.AreEqual(formulaNodeId, step.FormulaNodeId);
    }

    [TestMethod]
    public void TraceStep_RejectsInvalidSequenceAndUnitWithoutResult()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new CalculationTraceStep(
            Guid.NewGuid(), 0, "sum", "Суммирование"));
        Assert.ThrowsExactly<ArgumentException>(() => new CalculationTraceStep(
            Guid.NewGuid(), 1, "sum", "Суммирование", unitCode: "m2"));
    }

    [TestMethod]
    public void Evidence_PinsExactEditionAndProvision()
    {
        var calculationId = Guid.NewGuid();
        var requirementId = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        var provisionId = Guid.NewGuid();

        var evidence = new CalculationEvidence(
            calculationId, requirementId, editionId, provisionId,
            CalculationEvidenceRole.AppliedRequirement);

        Assert.AreEqual(editionId, evidence.EditionId);
        Assert.AreEqual(provisionId, evidence.ProvisionId);
        Assert.AreEqual(CalculationEvidenceRole.AppliedRequirement, evidence.Role);
    }

    [TestMethod]
    public void Warning_StoresBlockingIssue()
    {
        var warning = new CalculationWarning(
            Guid.NewGuid(), "missing-input", "Не задана площадь.", CalculationWarningSeverity.Blocking);

        Assert.AreEqual(CalculationWarningSeverity.Blocking, warning.Severity);
        Assert.AreEqual("missing-input", warning.Code);
    }
}
