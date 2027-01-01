using NormativProekt.Core.Domain.Requirements;

namespace NormativProekt.Core.Tests.Domain.Requirements;

[TestClass]
public sealed class UnverifiedFormulaTests
{
    [TestMethod]
    public void Evaluator_RejectsUnverifiedFormula()
    {
        var formulaId = Guid.NewGuid();
        var root = new FormulaNode(formulaId, FormulaNodeType.Constant, constantValue: 5m);
        var formula = new FormulaDefinition("pending", "Непроверенная формула", "result", root.Id);

        var result = new FormulaEvaluator().Evaluate(formula, [root], []);

        Assert.IsFalse(result.IsSuccess);
        Assert.IsTrue(result.Error!.Contains("not been verified", StringComparison.Ordinal));
    }
}
