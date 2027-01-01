namespace NormativProekt.Core.Domain.Calculations;

/// <summary>
/// Stores one typed output value produced by a calculation.
/// </summary>
public sealed class CalculationResultValue
{
    public CalculationResultValue(
        Guid calculationId,
        string indicatorCode,
        CalculationValueType valueType,
        string? textValue = null,
        decimal? numberValue = null,
        bool? booleanValue = null,
        DateOnly? dateValue = null,
        string? unitCode = null,
        Guid? id = null)
    {
        if (calculationId == Guid.Empty)
        {
            throw new ArgumentException("Calculation identifier cannot be empty.", nameof(calculationId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(indicatorCode);

        if (!Enum.IsDefined(valueType))
        {
            throw new ArgumentOutOfRangeException(nameof(valueType));
        }

        var suppliedValues = (textValue is not null ? 1 : 0)
            + (numberValue.HasValue ? 1 : 0)
            + (booleanValue.HasValue ? 1 : 0)
            + (dateValue.HasValue ? 1 : 0);

        var matches = valueType switch
        {
            CalculationValueType.Text => textValue is not null,
            CalculationValueType.Number => numberValue.HasValue,
            CalculationValueType.Boolean => booleanValue.HasValue,
            CalculationValueType.Date => dateValue.HasValue,
            _ => false
        };

        if (suppliedValues != 1 || !matches)
        {
            throw new ArgumentException("Exactly one result value matching ValueType must be provided.");
        }

        if (!string.IsNullOrWhiteSpace(unitCode) && valueType != CalculationValueType.Number)
        {
            throw new ArgumentException("A unit can only be assigned to a numeric result.", nameof(unitCode));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Result value identifier cannot be empty.", nameof(id));
        }

        CalculationId = calculationId;
        IndicatorCode = indicatorCode.Trim();
        ValueType = valueType;
        TextValue = textValue;
        NumberValue = numberValue;
        BooleanValue = booleanValue;
        DateValue = dateValue;
        UnitCode = string.IsNullOrWhiteSpace(unitCode) ? null : unitCode.Trim();
    }

    public Guid Id { get; }

    public Guid CalculationId { get; }

    public string IndicatorCode { get; }

    public CalculationValueType ValueType { get; }

    public string? TextValue { get; }

    public decimal? NumberValue { get; }

    public bool? BooleanValue { get; }

    public DateOnly? DateValue { get; }

    public string? UnitCode { get; }
}

public enum CalculationValueType
{
    Text = 1,
    Number = 2,
    Boolean = 3,
    Date = 4
}
