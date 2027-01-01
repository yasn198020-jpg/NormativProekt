using NormativProekt.Core.Domain.Requirements;

namespace NormativProekt.Core.Tests.Domain.Requirements;

[TestClass]
public sealed class FormulaDefinitionTests
{
    [TestMethod]
    public void FormulaDefinition_StoresIdentityAndRoot()
    {
        var rootId = Guid.NewGuid();
        var formula = new FormulaDefinition(" parking-v1 ", " Расчёт ", "required-count", rootId);

        Assert.AreNotEqual(Guid.Empty, formula.Id);
        Assert.AreEqual("parking-v1", formula.Code);
        Assert.AreEqual("Расчёт", formula.Name);
        Assert.AreEqual("required-count", formula.OutputIndicatorCode);
        Assert.AreEqual(rootId, formula.RootNodeId);
        Assert.AreEqual(FormulaVerificationStatus.PendingReview, formula.VerificationStatus);
    }

    [TestMethod]
    public void FormulaNode_CreatesConstantAndInputNodes()
    {
        var formulaId = Guid.NewGuid();
        var constant = new FormulaNode(
            formulaId, FormulaNodeType.Constant, constantValue: 2.5m, unitCode: "m2");
        var input = new FormulaNode(formulaId, FormulaNodeType.Input, inputCode: "total-area");

        Assert.AreEqual(2.5m, constant.ConstantValue);
        Assert.AreEqual("m2", constant.UnitCode);
        Assert.AreEqual("total-area", input.InputCode);
    }

    [TestMethod]
    public void FormulaNode_CreatesUnaryAndBinaryOperations()
    {
        var formulaId = Guid.NewGuid();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        var add = new FormulaNode(
            formulaId, FormulaNodeType.Operation, operation: FormulaOperation.Add,
            operandNodeIds: [first, second]);
        var ceiling = new FormulaNode(
            formulaId, FormulaNodeType.Operation, operation: FormulaOperation.Ceiling,
            operandNodeIds: [first]);

        Assert.AreEqual(2, add.OperandNodeIds.Count);
        Assert.AreEqual(1, ceiling.OperandNodeIds.Count);
    }

    [TestMethod]
    public void FormulaNode_RejectsInvalidNodeShapes()
    {
        var formulaId = Guid.NewGuid();
        Assert.ThrowsExactly<ArgumentException>(() =>
            new FormulaNode(formulaId, FormulaNodeType.Constant));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new FormulaNode(formulaId, FormulaNodeType.Input));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new FormulaNode(formulaId, FormulaNodeType.Operation, operation: FormulaOperation.Add,
                operandNodeIds: [Guid.NewGuid()]));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new FormulaNode(formulaId, FormulaNodeType.Input, inputCode: "x", unitCode: "m2"));
    }

    [TestMethod]
    public void FormulaNode_RejectsInvalidReferencesAndEnums()
    {
        var formulaId = Guid.NewGuid();
        var nodeId = Guid.NewGuid();

        Assert.ThrowsExactly<ArgumentException>(() =>
            new FormulaNode(Guid.Empty, FormulaNodeType.Constant, constantValue: 1m));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new FormulaNode(formulaId, FormulaNodeType.Operation, operation: FormulaOperation.Negate,
                operandNodeIds: [nodeId], id: nodeId));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new FormulaNode(formulaId, (FormulaNodeType)999));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new FormulaNode(formulaId, FormulaNodeType.Operation, operation: (FormulaOperation)999));
    }
}
