namespace NormativProekt.Core.Domain.Calculations;

/// <summary>
/// Records a limitation, missing fact or review requirement associated with a calculation.
/// </summary>
public sealed class CalculationWarning
{
    public CalculationWarning(
        Guid calculationId,
        string code,
        string message,
        CalculationWarningSeverity severity,
        Guid? requirementId = null,
        Guid? id = null)
    {
        if (calculationId == Guid.Empty)
        {
            throw new ArgumentException("Calculation identifier cannot be empty.", nameof(calculationId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        if (!Enum.IsDefined(severity))
        {
            throw new ArgumentOutOfRangeException(nameof(severity));
        }

        if (requirementId == Guid.Empty)
        {
            throw new ArgumentException("Requirement identifier cannot be empty.", nameof(requirementId));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Warning identifier cannot be empty.", nameof(id));
        }

        CalculationId = calculationId;
        Code = code.Trim();
        Message = message.Trim();
        Severity = severity;
        RequirementId = requirementId;
    }

    public Guid Id { get; }

    public Guid CalculationId { get; }

    public string Code { get; }

    public string Message { get; }

    public CalculationWarningSeverity Severity { get; }

    public Guid? RequirementId { get; }
}

public enum CalculationWarningSeverity
{
    Information = 1,
    Warning = 2,
    Blocking = 3
}
