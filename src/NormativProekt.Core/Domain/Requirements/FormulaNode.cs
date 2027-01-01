namespace NormativProekt.Core.Domain.Requirements;

/// <summary>
/// One node in a declarative formula expression graph.
/// The graph must be validated for ownership, reachability and cycles before evaluation.
/// </summary>
public sealed class FormulaNode
{
    public FormulaNode(
        Guid formulaId,
        FormulaNodeType nodeType,
        decimal? constantValue = null,
        string? inputCode = null,
        FormulaOperation? operation = null,
        IEnumerable<Guid>? operandNodeIds = null,
        string? unitCode = null,
        Guid? id = null)
    {
        if (formulaId == Guid.Empty)
        {
            throw new ArgumentException("Formula identifier cannot be empty.", nameof(formulaId));
        }

        if (!Enum.IsDefined(nodeType))
        {
            throw new ArgumentOutOfRangeException(nameof(nodeType));
        }

        if (operation.HasValue && !Enum.IsDefined(operation.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(operation));
        }

        var operands = operandNodeIds?.ToArray() ?? [];
        if (operands.Any(x => x == Guid.Empty) || operands.Distinct().Count() != operands.Length)
        {
            throw new ArgumentException("Operand identifiers must be non-empty and unique.", nameof(operandNodeIds));
        }

        switch (nodeType)
        {
            case FormulaNodeType.Constant:
                if (!constantValue.HasValue || inputCode is not null || operation.HasValue || operands.Length != 0)
                {
                    throw new ArgumentException("A constant node requires only a numeric constant and optional unit.");
                }
                break;

            case FormulaNodeType.Input:
                if (string.IsNullOrWhiteSpace(inputCode) || constantValue.HasValue || operation.HasValue || operands.Length != 0)
                {
                    throw new ArgumentException("An input node requires only an input code.");
                }
                break;

            case FormulaNodeType.Operation:
                if (constantValue.HasValue || inputCode is not null || !operation.HasValue)
                {
                    throw new ArgumentException("An operation node requires an operation and operands only.");
                }

                var expectedOperandCount = operation.Value is FormulaOperation.Negate
                    or FormulaOperation.Absolute or FormulaOperation.Ceiling or FormulaOperation.Floor ? 1 : 2;

                if (operands.Length != expectedOperandCount)
                {
                    throw new ArgumentException($"The selected operation requires exactly {expectedOperandCount} operand(s).");
                }
                break;
        }

        if (!string.IsNullOrWhiteSpace(unitCode) && nodeType != FormulaNodeType.Constant)
        {
            throw new ArgumentException("Only a constant node can declare a unit.", nameof(unitCode));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Formula node identifier cannot be empty.", nameof(id));
        }

        if (operands.Contains(Id))
        {
            throw new ArgumentException("A formula node cannot directly reference itself.", nameof(operandNodeIds));
        }

        FormulaId = formulaId;
        NodeType = nodeType;
        ConstantValue = constantValue;
        InputCode = string.IsNullOrWhiteSpace(inputCode) ? null : inputCode.Trim();
        Operation = operation;
        OperandNodeIds = Array.AsReadOnly(operands);
        UnitCode = string.IsNullOrWhiteSpace(unitCode) ? null : unitCode.Trim();
    }

    public Guid Id { get; }

    public Guid FormulaId { get; }

    public FormulaNodeType NodeType { get; }

    public decimal? ConstantValue { get; }

    public string? InputCode { get; }

    public FormulaOperation? Operation { get; }

    public IReadOnlyList<Guid> OperandNodeIds { get; }

    public string? UnitCode { get; }
}

public enum FormulaNodeType
{
    Constant = 1,
    Input = 2,
    Operation = 3
}

public enum FormulaOperation
{
    Add = 1,
    Subtract = 2,
    Multiply = 3,
    Divide = 4,
    Minimum = 5,
    Maximum = 6,
    Negate = 7,
    Absolute = 8,
    Ceiling = 9,
    Floor = 10
}
