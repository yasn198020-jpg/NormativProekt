namespace NormativProekt.Core.Domain.Calculations;

/// <summary>
/// Describes one ordered, human-readable step in a calculation trace.
/// </summary>
public sealed class CalculationTraceStep
{
    public CalculationTraceStep(
        Guid calculationId,
        int sequence,
        string operationCode,
        string description,
        decimal? numericResult = null,
        string? unitCode = null,
        Guid? formulaNodeId = null,
        Guid? requirementId = null,
        Guid? id = null)
    {
        if (calculationId == Guid.Empty)
        {
            throw new ArgumentException("Calculation identifier cannot be empty.", nameof(calculationId));
        }

        if (sequence <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sequence));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(operationCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        if (formulaNodeId == Guid.Empty || requirementId == Guid.Empty)
        {
            throw new ArgumentException("Optional references cannot contain empty identifiers.");
        }

        if (!string.IsNullOrWhiteSpace(unitCode) && !numericResult.HasValue)
        {
            throw new ArgumentException("A unit requires a numeric result.", nameof(unitCode));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Trace step identifier cannot be empty.", nameof(id));
        }

        CalculationId = calculationId;
        Sequence = sequence;
        OperationCode = operationCode.Trim();
        Description = description.Trim();
        NumericResult = numericResult;
        UnitCode = string.IsNullOrWhiteSpace(unitCode) ? null : unitCode.Trim();
        FormulaNodeId = formulaNodeId;
        RequirementId = requirementId;
    }

    public Guid Id { get; }

    public Guid CalculationId { get; }

    public int Sequence { get; }

    public string OperationCode { get; }

    public string Description { get; }

    public decimal? NumericResult { get; }

    public string? UnitCode { get; }

    public Guid? FormulaNodeId { get; }

    public Guid? RequirementId { get; }
}
