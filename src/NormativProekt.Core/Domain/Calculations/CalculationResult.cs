namespace NormativProekt.Core.Domain.Calculations;

/// <summary>
/// Bundles a calculation record with its outputs, trace, evidence and warnings.
/// All child records must belong to the same calculation.
/// </summary>
public sealed class CalculationResult
{
    public CalculationResult(
        CalculationRecord record,
        IEnumerable<CalculationResultValue> values,
        IEnumerable<CalculationTraceStep> traceSteps,
        IEnumerable<CalculationEvidence> evidence,
        IEnumerable<CalculationWarning> warnings,
        IEnumerable<CalculationInputSnapshot>? inputSnapshots = null,
        IEnumerable<CalculationEventSnapshot>? eventSnapshots = null,
        IEnumerable<CalculationPlanningSelectionSnapshot>? planningSelections = null)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(traceSteps);
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(warnings);

        var inputItems = inputSnapshots?.ToArray() ?? [];
        var eventItems = eventSnapshots?.ToArray() ?? [];
        var selectionItems = planningSelections?.ToArray() ?? [];
        var valueItems = values.ToArray();
        var traceItems = traceSteps.ToArray();
        var evidenceItems = evidence.ToArray();
        var warningItems = warnings.ToArray();

        if (inputItems.Any(x => x is null || x.CalculationId != record.Id)
            || eventItems.Any(x => x is null || x.CalculationId != record.Id)
            || selectionItems.Any(x => x is null || x.CalculationId != record.Id)
            || valueItems.Any(x => x is null || x.CalculationId != record.Id)
            || traceItems.Any(x => x is null || x.CalculationId != record.Id)
            || evidenceItems.Any(x => x is null || x.CalculationId != record.Id)
            || warningItems.Any(x => x is null || x.CalculationId != record.Id))
        {
            throw new ArgumentException("Every result component must belong to the calculation record.");
        }

        if (traceItems.Select(x => x.Sequence).Distinct().Count() != traceItems.Length)
        {
            throw new ArgumentException("Calculation trace sequence numbers must be unique.", nameof(traceSteps));
        }

        if (record.Status == CalculationOutcomeStatus.Confirmed
            && (valueItems.Length == 0
                || !evidenceItems.Any(x => x.Role == CalculationEvidenceRole.AppliedRequirement)
                || evidenceItems.Where(x => x.Role == CalculationEvidenceRole.AppliedRequirement).Any(x => !x.SourceId.HasValue)
                || warningItems.Any(x => x.Severity == CalculationWarningSeverity.Blocking)))
        {
            throw new ArgumentException("A confirmed calculation requires result values and applied normative evidence with source references, and cannot contain blocking warnings.");
        }

        Record = record;
        Values = Array.AsReadOnly(valueItems);
        TraceSteps = Array.AsReadOnly(traceItems.OrderBy(x => x.Sequence).ToArray());
        Evidence = Array.AsReadOnly(evidenceItems);
        Warnings = Array.AsReadOnly(warningItems);
        InputSnapshots = Array.AsReadOnly(inputItems);
        EventSnapshots = Array.AsReadOnly(eventItems);
        PlanningSelections = Array.AsReadOnly(selectionItems);
    }

    public CalculationRecord Record { get; }

    public IReadOnlyList<CalculationResultValue> Values { get; }

    public IReadOnlyList<CalculationTraceStep> TraceSteps { get; }

    public IReadOnlyList<CalculationEvidence> Evidence { get; }

    public IReadOnlyList<CalculationWarning> Warnings { get; }

    public IReadOnlyList<CalculationInputSnapshot> InputSnapshots { get; }

    public IReadOnlyList<CalculationEventSnapshot> EventSnapshots { get; }

    public IReadOnlyList<CalculationPlanningSelectionSnapshot> PlanningSelections { get; }
}
