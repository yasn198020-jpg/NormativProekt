using NormativProekt.Core.Domain.Calculations;

namespace NormativProekt.Core.Tests.Domain.Calculations;

[TestClass]
public sealed class CalculationResultInvariantTests
{
    [TestMethod]
    public void ConfirmedResult_RequiresValuesAndNormativeEvidence()
    {
        var record = new CalculationRecord(
            Guid.NewGuid(), Guid.NewGuid(), "module", "1.0", "1.0",
            DateTimeOffset.UtcNow, CalculationOutcomeStatus.Confirmed, "Подтверждённый результат");
        var value = new CalculationResultValue(
            record.Id, "required-count", CalculationValueType.Number, numberValue: 20m, unitCode: "place");

        Assert.ThrowsExactly<ArgumentException>(() =>
            new CalculationResult(record, [value], [], [], []));
    }

    [TestMethod]
    public void ConfirmedResult_AcceptsSourcedAppliedEvidence()
    {
        var record = new CalculationRecord(
            Guid.NewGuid(), Guid.NewGuid(), "module", "1.0", "1.0",
            DateTimeOffset.UtcNow, CalculationOutcomeStatus.Confirmed, "Подтверждённый результат");
        var value = new CalculationResultValue(
            record.Id, "required-count", CalculationValueType.Number, numberValue: 20m, unitCode: "place");
        var evidence = new CalculationEvidence(
            record.Id, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            CalculationEvidenceRole.AppliedRequirement, sourceId: Guid.NewGuid());

        var result = new CalculationResult(record, [value], [], [evidence], []);

        Assert.AreEqual(CalculationOutcomeStatus.Confirmed, result.Record.Status);
    }

    [TestMethod]
    public void ConfirmedResult_RejectsBlockingWarning()
    {
        var record = new CalculationRecord(
            Guid.NewGuid(), Guid.NewGuid(), "module", "1.0", "1.0",
            DateTimeOffset.UtcNow, CalculationOutcomeStatus.Confirmed, "Подтверждённый результат");
        var value = new CalculationResultValue(
            record.Id, "required-count", CalculationValueType.Number, numberValue: 20m, unitCode: "place");
        var evidence = new CalculationEvidence(
            record.Id, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            CalculationEvidenceRole.AppliedRequirement, sourceId: Guid.NewGuid());
        var warning = new CalculationWarning(
            record.Id, "missing-input", "Отсутствуют исходные данные.", CalculationWarningSeverity.Blocking);

        Assert.ThrowsExactly<ArgumentException>(() =>
            new CalculationResult(record, [value], [], [evidence], [warning]));
    }

    [TestMethod]
    public void PreliminaryResult_CanRetainPlanningSelectionSnapshot()
    {
        var record = new CalculationRecord(
            Guid.NewGuid(), Guid.NewGuid(), "module", "1.0", "1.0",
            DateTimeOffset.UtcNow, CalculationOutcomeStatus.Preliminary, "Предварительный результат");
        var selection = new CalculationPlanningSelectionSnapshot(
            record.Id, Guid.NewGuid(), Guid.NewGuid(), "Сценарий планирования.", DateTimeOffset.UtcNow);

        var result = new CalculationResult(record, [], [], [], [], planningSelections: [selection]);

        Assert.AreEqual(1, result.PlanningSelections.Count);
        Assert.AreEqual(selection.RequirementId, result.PlanningSelections[0].RequirementId);
    }
}
