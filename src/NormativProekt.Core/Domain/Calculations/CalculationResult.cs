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
        IEnumerable<CalculationWarning> warnings)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(traceSteps);
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(warnings);

        var valueItems = values.ToArray();
        var traceItems = traceSteps.ToArray();
        var evidenceItems = evidence.ToArray();
        var warningItems = warnings.ToArray();

        if (valueItems.Any(x => x is null || x.CalculationId != record.Id)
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

        Record = record;
        Values = Array.AsReadOnly(valueItems);
        TraceSteps = Array.AsReadOnly(traceItems.OrderBy(x => x.Sequence).ToArray());
        Evidence = Array.AsReadOnly(evidenceItems);
        Warnings = Array.AsReadOnly(warningItems);
    }

    public CalculationRecord Record { get; }

    public IReadOnlyList<CalculationResultValue> Values { get; }

    public IReadOnlyList<CalculationTraceStep> TraceSteps { get; }

    public IReadOnlyList<CalculationEvidence> Evidence { get; }

    public IReadOnlyList<CalculationWarning> Warnings { get; }
}
