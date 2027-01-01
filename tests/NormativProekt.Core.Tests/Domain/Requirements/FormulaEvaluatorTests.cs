using NormativProekt.Core.Domain.Requirements;

namespace NormativProekt.Core.Tests.Domain.Requirements;

[TestClass]
public sealed class FormulaEvaluatorTests
{
    [TestMethod]
    public void Validator_AcceptsCompleteAcyclicGraph()
    {
        var formulaId = Guid.NewGuid();
        var left = new FormulaNode(formulaId, FormulaNodeType.Constant, constantValue: 2m);
        var right = new FormulaNode(formulaId, FormulaNodeType.Constant, constantValue: 3m);
        var root = new FormulaNode(formulaId, FormulaNodeType.Operation,
            operation: FormulaOperation.Add, operandNodeIds: [left.Id, right.Id]);
        var formula = new FormulaDefinition("sum", "Сумма", "total", root.Id, id: formulaId);

        var result = new FormulaGraphValidator().Validate(formula, [left, right, root]);

        Assert.IsTrue(result.IsValid);
    }

    [TestMethod]
    public void Validator_RejectsMissingOperandsAndUnreachableNodes()
    {
        var formulaId = Guid.NewGuid();
        var missingId = Guid.NewGuid();
        var root = new FormulaNode(formulaId, FormulaNodeType.Operation,
            operation: FormulaOperation.Negate, operandNodeIds: [missingId]);
        var extra = new FormulaNode(formulaId, FormulaNodeType.Constant, constantValue: 10m);
        var formula = new FormulaDefinition("bad", "Некорректная", "result", root.Id, id: formulaId);

        var result = new FormulaGraphValidator().Validate(formula, [root, extra]);

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Errors.Count >= 2);
    }

    [TestMethod]
    public void Validator_RejectsIndirectCycles()
    {
        var formulaId = Guid.NewGuid();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var first = new FormulaNode(
            formulaId, FormulaNodeType.Operation, operation: FormulaOperation.Negate,
            operandNodeIds: [secondId], id: firstId);
        var second = new FormulaNode(
            formulaId, FormulaNodeType.Operation, operation: FormulaOperation.Negate,
            operandNodeIds: [firstId], id: secondId);
        var formula = new FormulaDefinition("cycle", "Цикл", "result", firstId, id: formulaId);

        var result = new FormulaGraphValidator().Validate(formula, [first, second]);

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Errors.Any(x => x.Contains("cycle", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public void Evaluator_CalculatesExpressionFromInputs()
    {
        var formulaId = Guid.NewGuid();
        var input = new FormulaNode(formulaId, FormulaNodeType.Input, inputCode: "area", unitCode: null);
        var factor = new FormulaNode(formulaId, FormulaNodeType.Constant, constantValue: 0.5m);
        var root = new FormulaNode(formulaId, FormulaNodeType.Operation,
            operation: FormulaOperation.Multiply, operandNodeIds: [input.Id, factor.Id]);
        var formula = new FormulaDefinition("half-area", "Половина площади", "result", root.Id, FormulaVerificationStatus.Verified, formulaId);

        var result = new FormulaEvaluator().Evaluate(
            formula, [input, factor, root], [new FormulaInputValue("area", 100m, "m2")]);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(50m, result.Value);
        Assert.AreEqual("m2", result.UnitCode);
    }

    [TestMethod]
    public void Evaluator_ReportsMissingInputAndDivisionByZero()
    {
        var formulaId = Guid.NewGuid();
        var input = new FormulaNode(formulaId, FormulaNodeType.Input, inputCode: "area");
        var zero = new FormulaNode(formulaId, FormulaNodeType.Constant, constantValue: 0m);
        var root = new FormulaNode(formulaId, FormulaNodeType.Operation,
            operation: FormulaOperation.Divide, operandNodeIds: [input.Id, zero.Id]);
        var formula = new FormulaDefinition("ratio", "Отношение", "ratio", root.Id, FormulaVerificationStatus.Verified, formulaId);

        var missing = new FormulaEvaluator().Evaluate(formula, [input, zero, root], []);
        var divisionByZero = new FormulaEvaluator().Evaluate(
            formula, [input, zero, root], [new FormulaInputValue("area", 10m)]);

        Assert.IsFalse(missing.IsSuccess);
        Assert.IsTrue(missing.Error!.Contains("missing", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(divisionByZero.IsSuccess);
        Assert.IsTrue(divisionByZero.Error!.Contains("zero", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void Evaluator_RejectsIncompatibleUnits()
    {
        var formulaId = Guid.NewGuid();
        var left = new FormulaNode(formulaId, FormulaNodeType.Constant, constantValue: 1m, unitCode: "m");
        var right = new FormulaNode(formulaId, FormulaNodeType.Constant, constantValue: 2m, unitCode: "m2");
        var root = new FormulaNode(formulaId, FormulaNodeType.Operation,
            operation: FormulaOperation.Add, operandNodeIds: [left.Id, right.Id]);
        var formula = new FormulaDefinition("bad-units", "Разные единицы", "result", root.Id, FormulaVerificationStatus.Verified, formulaId);

        var result = new FormulaEvaluator().Evaluate(formula, [left, right, root], []);

        Assert.IsFalse(result.IsSuccess);
        Assert.IsTrue(result.Error!.Contains("matching units", StringComparison.Ordinal));
    }
}
