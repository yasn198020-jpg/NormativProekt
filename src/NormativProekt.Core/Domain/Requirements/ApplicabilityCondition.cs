namespace NormativProekt.Core.Domain.Requirements;

/// <summary>
/// Describes one explicit comparison against an object characteristic.
/// It is data, not executable code.
/// </summary>
public sealed class ApplicabilityCondition
{
    public ApplicabilityCondition(
        Guid requirementId,
        string characteristicCode,
        ConditionOperator @operator,
        ConditionValueType? valueType = null,
        string? textValue = null,
        decimal? numberValue = null,
        bool? booleanValue = null,
        DateOnly? dateValue = null,
        string? unitCode = null,
        Guid? id = null)
    {
        if (requirementId == Guid.Empty)
        {
            throw new ArgumentException("Requirement identifier cannot be empty.", nameof(requirementId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(characteristicCode);

        if (!Enum.IsDefined(@operator))
        {
            throw new ArgumentOutOfRangeException(nameof(@operator));
        }

        var existenceOperator = @operator is ConditionOperator.Exists or ConditionOperator.DoesNotExist;
        var suppliedValues = (textValue is not null ? 1 : 0)
            + (numberValue.HasValue ? 1 : 0)
            + (booleanValue.HasValue ? 1 : 0)
            + (dateValue.HasValue ? 1 : 0);

        if (valueType != ConditionValueType.Number && !string.IsNullOrWhiteSpace(unitCode))
        {
            throw new ArgumentException("Only a numeric condition can declare a unit.", nameof(unitCode));
        }

        if (existenceOperator)
        {
            if (valueType.HasValue || suppliedValues != 0)
            {
                throw new ArgumentException("Existence conditions cannot contain an expected value.");
            }
        }
        else
        {
            if (!valueType.HasValue || !Enum.IsDefined(valueType.Value))
            {
                throw new ArgumentException("A valid expected value type is required.", nameof(valueType));
            }

            var matches = valueType.Value switch
            {
                ConditionValueType.Text => textValue is not null,
                ConditionValueType.Number => numberValue.HasValue,
                ConditionValueType.Boolean => booleanValue.HasValue,
                ConditionValueType.Date => dateValue.HasValue,
                _ => false
            };

            if (suppliedValues != 1 || !matches)
            {
                throw new ArgumentException("Exactly one expected value matching ValueType must be provided.");
            }
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Condition identifier cannot be empty.", nameof(id));
        }

        RequirementId = requirementId;
        CharacteristicCode = characteristicCode.Trim();
        Operator = @operator;
        ValueType = valueType;
        TextValue = textValue;
        NumberValue = numberValue;
        BooleanValue = booleanValue;
        DateValue = dateValue;
        UnitCode = string.IsNullOrWhiteSpace(unitCode) ? null : unitCode.Trim();
    }

    public Guid Id { get; }

    public Guid RequirementId { get; }

    public string CharacteristicCode { get; }

    public ConditionOperator Operator { get; }

    public ConditionValueType? ValueType { get; }

    public string? TextValue { get; }

    public decimal? NumberValue { get; }

    public bool? BooleanValue { get; }

    public DateOnly? DateValue { get; }

    public string? UnitCode { get; }
}

public enum ConditionOperator
{
    Exists = 1,
    DoesNotExist = 2,
    Equal = 3,
    NotEqual = 4,
    GreaterThan = 5,
    GreaterThanOrEqual = 6,
    LessThan = 7,
    LessThanOrEqual = 8
}

public enum ConditionValueType
{
    Text = 1,
    Number = 2,
    Boolean = 3,
    Date = 4
}
