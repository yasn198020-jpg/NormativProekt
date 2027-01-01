using NormativProekt.Core.Contracts;

namespace NormativProekt.Core.Domain.Requirements;

/// <summary>
/// Evaluates validated decimal expression graphs using a fixed set of operations.
/// It never compiles or executes user-provided code.
/// </summary>
public sealed class FormulaEvaluator : IFormulaEvaluator
{
    public FormulaEvaluationResult Evaluate(
        FormulaDefinition formula,
        IEnumerable<FormulaNode> nodes,
        IEnumerable<FormulaInputValue> inputs)
    {
        ArgumentNullException.ThrowIfNull(formula);
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(inputs);

        if (formula.VerificationStatus != FormulaVerificationStatus.Verified)
        {
            return FormulaEvaluationResult.Failure("Formula has not been verified and cannot be evaluated for a confirmed result.");
        }

        var nodeItems = nodes.ToArray();
        var inputItems = inputs.ToArray();
        if (inputItems.Any(x => x is null))
        {
            return FormulaEvaluationResult.Failure("Formula inputs contain a null item.");
        }

        if (inputItems.GroupBy(x => x.Code, StringComparer.Ordinal).Any(x => x.Count() > 1))
        {
            return FormulaEvaluationResult.Failure("Formula input codes must be unique.");
        }

        var validation = new FormulaGraphValidator().Validate(formula, nodeItems);
        if (!validation.IsValid)
        {
            return FormulaEvaluationResult.Failure(string.Join(" ", validation.Errors));
        }

        var nodeMap = nodeItems.ToDictionary(x => x.Id);
        var inputMap = inputItems.ToDictionary(x => x.Code, StringComparer.Ordinal);

        try
        {
            var value = EvaluateNode(formula.RootNodeId, nodeMap, inputMap);
            return FormulaEvaluationResult.Success(value.Value, value.UnitCode);
        }
        catch (FormulaEvaluationException exception)
        {
            return FormulaEvaluationResult.Failure(exception.Message);
        }
        catch (OverflowException)
        {
            return FormulaEvaluationResult.Failure("Formula evaluation exceeded the supported numeric range.");
        }
    }

    private static (decimal Value, string? UnitCode) EvaluateNode(
        Guid nodeId,
        IReadOnlyDictionary<Guid, FormulaNode> nodes,
        IReadOnlyDictionary<string, FormulaInputValue> inputs)
    {
        var node = nodes[nodeId];

        if (node.NodeType == FormulaNodeType.Constant)
        {
            return (node.ConstantValue!.Value, node.UnitCode);
        }

        if (node.NodeType == FormulaNodeType.Input)
        {
            if (!inputs.TryGetValue(node.InputCode!, out var input))
            {
                throw new FormulaEvaluationException($"Required formula input '{node.InputCode}' is missing.");
            }

            return (input.Value, input.UnitCode);
        }

        var left = EvaluateNode(node.OperandNodeIds[0], nodes, inputs);
        if (node.Operation is FormulaOperation.Negate or FormulaOperation.Absolute
            or FormulaOperation.Ceiling or FormulaOperation.Floor)
        {
            var unary = node.Operation.Value switch
            {
                FormulaOperation.Negate => -left.Value,
                FormulaOperation.Absolute => Math.Abs(left.Value),
                FormulaOperation.Ceiling => decimal.Ceiling(left.Value),
                FormulaOperation.Floor => decimal.Floor(left.Value),
                _ => throw new FormulaEvaluationException("Unsupported unary operation.")
            };

            return (unary, left.UnitCode);
        }

        var right = EvaluateNode(node.OperandNodeIds[1], nodes, inputs);
        var sameUnit = string.Equals(left.UnitCode, right.UnitCode, StringComparison.Ordinal);

        return node.Operation switch
        {
            FormulaOperation.Add when sameUnit => (left.Value + right.Value, left.UnitCode),
            FormulaOperation.Subtract when sameUnit => (left.Value - right.Value, left.UnitCode),
            FormulaOperation.Minimum when sameUnit => (Math.Min(left.Value, right.Value), left.UnitCode),
            FormulaOperation.Maximum when sameUnit => (Math.Max(left.Value, right.Value), left.UnitCode),
            FormulaOperation.Multiply when left.UnitCode is null => (left.Value * right.Value, right.UnitCode),
            FormulaOperation.Multiply when right.UnitCode is null => (left.Value * right.Value, left.UnitCode),
            FormulaOperation.Divide when right.Value == 0m =>
                throw new FormulaEvaluationException("Division by zero is not allowed."),
            FormulaOperation.Divide when sameUnit => (left.Value / right.Value, null),
            FormulaOperation.Divide when right.UnitCode is null => (left.Value / right.Value, left.UnitCode),
            FormulaOperation.Add or FormulaOperation.Subtract or FormulaOperation.Minimum or FormulaOperation.Maximum
                => throw new FormulaEvaluationException("Addition, subtraction, minimum and maximum require matching units."),
            FormulaOperation.Multiply or FormulaOperation.Divide
                => throw new FormulaEvaluationException("Compound unit calculation is not supported by the generic formula evaluator."),
            _ => throw new FormulaEvaluationException("Unsupported formula operation.")
        };
    }

    private sealed class FormulaEvaluationException(string message) : Exception(message)
    {
    }
}
