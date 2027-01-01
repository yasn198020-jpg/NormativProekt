namespace NormativProekt.Core.Domain.Requirements;

/// <summary>
/// Defines a unit by stable code and physical or semantic dimension.
/// Conversion rules are provided by calculation modules or a future unit service.
/// </summary>
public sealed class MeasurementUnit
{
    public MeasurementUnit(string code, string symbol, string dimensionCode, Guid? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        ArgumentException.ThrowIfNullOrWhiteSpace(dimensionCode);

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Unit identifier cannot be empty.", nameof(id));
        }

        Code = code.Trim();
        Symbol = symbol.Trim();
        DimensionCode = dimensionCode.Trim();
    }

    public Guid Id { get; }

    public string Code { get; }

    public string Symbol { get; }

    public string DimensionCode { get; }
}
