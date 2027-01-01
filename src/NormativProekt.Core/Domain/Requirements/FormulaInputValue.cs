namespace NormativProekt.Core.Domain.Requirements;

/// <summary>
/// Supplies one numeric input to a declarative formula by stable input code.
/// </summary>
public sealed class FormulaInputValue
{
    public FormulaInputValue(string code, decimal value, string? unitCode = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        if (!string.IsNullOrWhiteSpace(unitCode) && string.IsNullOrWhiteSpace(unitCode.Trim()))
        {
            throw new ArgumentException("Unit code is invalid.", nameof(unitCode));
        }

        Code = code.Trim();
        Value = value;
        UnitCode = string.IsNullOrWhiteSpace(unitCode) ? null : unitCode.Trim();
    }

    public string Code { get; }

    public decimal Value { get; }

    public string? UnitCode { get; }
}
