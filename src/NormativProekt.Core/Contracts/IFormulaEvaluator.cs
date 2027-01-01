using NormativProekt.Core.Domain.Requirements;

namespace NormativProekt.Core.Contracts;

/// <summary>
/// Evaluates a verified declarative formula using supplied typed numeric inputs.
/// </summary>
public interface IFormulaEvaluator
{
    FormulaEvaluationResult Evaluate(
        FormulaDefinition formula,
        IEnumerable<FormulaNode> nodes,
        IEnumerable<FormulaInputValue> inputs);
}
