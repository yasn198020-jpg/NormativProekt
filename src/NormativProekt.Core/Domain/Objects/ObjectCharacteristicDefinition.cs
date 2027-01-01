namespace NormativProekt.Core.Domain.Objects;

/// <summary>
/// Defines a characteristic that may be supplied for a specific object type.
/// </summary>
public sealed class ObjectCharacteristicDefinition
{
    public ObjectCharacteristicDefinition(
        string objectTypeCode,
        string code,
        string name,
        CharacteristicValueType valueType,
        string? unitCode = null,
        bool isRequired = false,
        Guid? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(objectTypeCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (!Enum.IsDefined(valueType))
        {
            throw new ArgumentOutOfRangeException(nameof(valueType));
        }

        if (valueType == CharacteristicValueType.Number && string.IsNullOrWhiteSpace(unitCode))
        {
            throw new ArgumentException("A numeric characteristic definition requires a unit code.", nameof(unitCode));
        }

        if (valueType != CharacteristicValueType.Number && !string.IsNullOrWhiteSpace(unitCode))
        {
            throw new ArgumentException("Only a numeric characteristic can declare a unit.", nameof(unitCode));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Characteristic definition identifier cannot be empty.", nameof(id));
        }

        ObjectTypeCode = objectTypeCode.Trim();
        Code = code.Trim();
        Name = name.Trim();
        ValueType = valueType;
        UnitCode = string.IsNullOrWhiteSpace(unitCode) ? null : unitCode.Trim();
        IsRequired = isRequired;
    }

    public Guid Id { get; }

    public string ObjectTypeCode { get; }

    public string Code { get; }

    public string Name { get; }

    public CharacteristicValueType ValueType { get; }

    public string? UnitCode { get; }

    public bool IsRequired { get; }
}
