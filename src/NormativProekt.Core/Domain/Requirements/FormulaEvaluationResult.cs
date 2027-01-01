namespace NormativProekt.Core.Domain.Requirements;

/// <summary>
/// Represents either a successfully evaluated decimal formula or an explicit failure.
/// </summary>
public sealed class FormulaEvaluationResult
{
    private FormulaEvaluationResult(bool isSuccess, decimal? value, string? unitCode, string? error)
    {
        IsSuccess = isSuccess;
        Value = value;
        UnitCode = unitCode;
        Error = error;
    }

    public bool IsSuccess { get; }

    public decimal? Value { get; }

    public string? UnitCode { get; }

    public string? Error { get; }

    public static FormulaEvaluationResult Success(decimal value, string? unitCode = null) =>
        new(true, value, string.IsNullOrWhiteSpace(unitCode) ? null : unitCode.Trim(), null);

    public static FormulaEvaluationResult Failure(string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        return new FormulaEvaluationResult(false, null, null, error.Trim());
    }
}
