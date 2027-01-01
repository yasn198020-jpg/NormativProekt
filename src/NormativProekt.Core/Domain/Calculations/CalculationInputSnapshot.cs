using NormativProekt.Core.Domain.Objects;

namespace NormativProekt.Core.Domain.Calculations;

/// <summary>
/// Captures an input value at calculation time so later project edits cannot
/// silently change the historical calculation record.
/// </summary>
public sealed class CalculationInputSnapshot
{
    public CalculationInputSnapshot(
        Guid calculationId,
        string code,
        CalculationValueType valueType,
        CharacteristicValueOrigin origin,
        string? textValue = null,
        decimal? numberValue = null,
        bool? booleanValue = null,
        DateOnly? dateValue = null,
        string? unitCode = null,
        Guid? sourceReferenceId = null,
        Guid? id = null)
    {
        if (calculationId == Guid.Empty || sourceReferenceId == Guid.Empty)
        {
            throw new ArgumentException("Calculation and optional source references must be non-empty identifiers.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        if (!Enum.IsDefined(origin))
        {
            throw new ArgumentOutOfRangeException(nameof(origin));
        }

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
            throw new ArgumentException("Exactly one input value matching ValueType must be provided.");
        }

        if (!string.IsNullOrWhiteSpace(unitCode) && valueType != CalculationValueType.Number)
        {
            throw new ArgumentException("A unit can only be assigned to a numeric input.", nameof(unitCode));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Input snapshot identifier cannot be empty.", nameof(id));
        }

        CalculationId = calculationId;
        Code = code.Trim();
        Origin = origin;
        ValueType = valueType;
        TextValue = textValue;
        NumberValue = numberValue;
        BooleanValue = booleanValue;
        DateValue = dateValue;
        UnitCode = string.IsNullOrWhiteSpace(unitCode) ? null : unitCode.Trim();
        SourceReferenceId = sourceReferenceId;
    }

    public Guid Id { get; }

    public Guid CalculationId { get; }

    public string Code { get; }

    public CharacteristicValueOrigin Origin { get; }

    public CalculationValueType ValueType { get; }

    public string? TextValue { get; }

    public decimal? NumberValue { get; }

    public bool? BooleanValue { get; }

    public DateOnly? DateValue { get; }

    public string? UnitCode { get; }

    public Guid? SourceReferenceId { get; }
}
