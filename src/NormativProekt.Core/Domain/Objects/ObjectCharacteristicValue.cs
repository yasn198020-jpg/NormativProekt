namespace NormativProekt.Core.Domain.Objects;

/// <summary>
/// Stores one typed characteristic value for a regulated object.
/// Exactly one value field must match ValueType.
/// </summary>
public sealed class ObjectCharacteristicValue
{
    public ObjectCharacteristicValue(
        Guid objectId,
        string characteristicCode,
        CharacteristicValueType valueType,
        CharacteristicValueOrigin origin,
        string? textValue = null,
        decimal? numberValue = null,
        bool? booleanValue = null,
        DateOnly? dateValue = null,
        string? unitCode = null,
        Guid? sourceReferenceId = null,
        Guid? id = null)
    {
        if (objectId == Guid.Empty)
        {
            throw new ArgumentException("Object identifier cannot be empty.", nameof(objectId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(characteristicCode);

        if (!Enum.IsDefined(valueType))
        {
            throw new ArgumentOutOfRangeException(nameof(valueType));
        }

        if (!Enum.IsDefined(origin))
        {
            throw new ArgumentOutOfRangeException(nameof(origin));
        }

        var suppliedValues = (textValue is not null ? 1 : 0)
            + (numberValue.HasValue ? 1 : 0)
            + (booleanValue.HasValue ? 1 : 0)
            + (dateValue.HasValue ? 1 : 0);

        var matchingValueSupplied = valueType switch
        {
            CharacteristicValueType.Text => textValue is not null,
            CharacteristicValueType.Number => numberValue.HasValue,
            CharacteristicValueType.Boolean => booleanValue.HasValue,
            CharacteristicValueType.Date => dateValue.HasValue,
            _ => false
        };

        if (suppliedValues != 1 || !matchingValueSupplied)
        {
            throw new ArgumentException("Exactly one value matching ValueType must be provided.");
        }

        if (sourceReferenceId == Guid.Empty)
        {
            throw new ArgumentException("Source reference identifier cannot be empty.", nameof(sourceReferenceId));
        }

        if (!string.IsNullOrWhiteSpace(unitCode) && valueType != CharacteristicValueType.Number)
        {
            throw new ArgumentException("A unit can only be assigned to a numeric characteristic.", nameof(unitCode));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Characteristic value identifier cannot be empty.", nameof(id));
        }

        ObjectId = objectId;
        CharacteristicCode = characteristicCode.Trim();
        ValueType = valueType;
        Origin = origin;
        TextValue = textValue;
        NumberValue = numberValue;
        BooleanValue = booleanValue;
        DateValue = dateValue;
        UnitCode = string.IsNullOrWhiteSpace(unitCode) ? null : unitCode.Trim();
        SourceReferenceId = sourceReferenceId;
    }

    public Guid Id { get; }

    public Guid ObjectId { get; }

    public string CharacteristicCode { get; }

    public CharacteristicValueType ValueType { get; }

    public CharacteristicValueOrigin Origin { get; }

    public string? TextValue { get; }

    public decimal? NumberValue { get; }

    public bool? BooleanValue { get; }

    public DateOnly? DateValue { get; }

    public string? UnitCode { get; }

    public Guid? SourceReferenceId { get; }
}

public enum CharacteristicValueType
{
    Text = 1,
    Number = 2,
    Boolean = 3,
    Date = 4
}

public enum CharacteristicValueOrigin
{
    UserInput = 1,
    Imported = 2,
    Derived = 3,
    Unknown = 4
}
