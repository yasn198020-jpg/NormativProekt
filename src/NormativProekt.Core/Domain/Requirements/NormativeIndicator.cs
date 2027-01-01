namespace NormativProekt.Core.Domain.Requirements;

/// <summary>
/// Describes a measurable or classifiable indicator used by normative requirements.
/// </summary>
public sealed class NormativeIndicator
{
    public NormativeIndicator(
        string code,
        string name,
        IndicatorValueType valueType,
        string? unitCode = null,
        Guid? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (!Enum.IsDefined(valueType))
        {
            throw new ArgumentOutOfRangeException(nameof(valueType));
        }

        if (valueType == IndicatorValueType.Numeric && string.IsNullOrWhiteSpace(unitCode))
        {
            throw new ArgumentException("A numeric indicator requires a unit code.", nameof(unitCode));
        }

        if (valueType != IndicatorValueType.Numeric && !string.IsNullOrWhiteSpace(unitCode))
        {
            throw new ArgumentException("Only a numeric indicator can declare a measurement unit.", nameof(unitCode));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Indicator identifier cannot be empty.", nameof(id));
        }

        Code = code.Trim();
        Name = name.Trim();
        ValueType = valueType;
        UnitCode = string.IsNullOrWhiteSpace(unitCode) ? null : unitCode.Trim();
    }

    public Guid Id { get; }

    public string Code { get; }

    public string Name { get; }

    public IndicatorValueType ValueType { get; }

    public string? UnitCode { get; }
}

public enum IndicatorValueType
{
    Numeric = 1,
    Boolean = 2,
    Text = 3
}
