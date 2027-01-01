using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Calculations;
using NormativProekt.Core.Modules;

namespace NormativProekt.Core.Tests.Contracts;

[TestClass]
public sealed class CalculationModuleRegistryTests
{
    [TestMethod]
    public void Constructor_RegistersProvidedModulesAndPreservesRegistrationOrder()
    {
        var first = new TestCalculationModule("parking", "1.0");
        var second = new TestCalculationModule("other", "2.0");

        var registry = new CalculationModuleRegistry([first, second]);

        Assert.IsTrue(registry.TryGetModule("parking", out var found));
        Assert.AreSame(first, found);
        Assert.IsTrue(registry.TryGetModule("other", out found));
        Assert.AreSame(second, found);
        CollectionAssert.AreEqual(
            new ICalculationModule[] { first, second },
            registry.GetRegisteredModules().ToArray());
    }

    [TestMethod]
    public void TryGetModule_ReturnsFalseForUnknownCode()
    {
        var registry = new CalculationModuleRegistry(
            [new TestCalculationModule("parking", "1.0")]);

        Assert.IsFalse(registry.TryGetModule("unknown", out var found));
        Assert.IsNull(found);
    }

    [TestMethod]
    public void Constructor_AllowsAnEmptyModuleSet()
    {
        var registry = new CalculationModuleRegistry([]);

        Assert.AreEqual(0, registry.GetRegisteredModules().Count);
        Assert.IsFalse(registry.TryGetModule("parking", out var found));
        Assert.IsNull(found);
    }

    [TestMethod]
    public void Constructor_RejectsNullModuleCollection()
    {
        Assert.ThrowsExactly<ArgumentNullException>(
            () => new CalculationModuleRegistry(null!));
    }

    [TestMethod]
    public void Constructor_RejectsNullModuleEntry()
    {
        Assert.ThrowsExactly<ArgumentNullException>(
            () => new CalculationModuleRegistry([null!]));
    }

    [TestMethod]
    public void Constructor_RejectsModuleWithoutCode()
    {
        Assert.ThrowsExactly<ArgumentException>(
            () => new CalculationModuleRegistry(
                [new TestCalculationModule(" ", "1.0")]));
    }

    [TestMethod]
    public void Constructor_RejectsDuplicateModuleCodes()
    {
        Assert.ThrowsExactly<InvalidOperationException>(
            () => new CalculationModuleRegistry(
            [
                new TestCalculationModule("parking", "1.0"),
                new TestCalculationModule("parking", "2.0")
            ]));
    }

    [TestMethod]
    public void TryGetModule_RejectsMissingCode()
    {
        var registry = new CalculationModuleRegistry([]);

        Assert.ThrowsExactly<ArgumentException>(
            () => registry.TryGetModule(" ", out _));
    }

    [TestMethod]
    public void GetRegisteredModules_ReturnsReadOnlyCollection()
    {
        var registry = new CalculationModuleRegistry(
            [new TestCalculationModule("parking", "1.0")]);

        var modules = registry.GetRegisteredModules();

        Assert.IsInstanceOfType< IReadOnlyCollection<ICalculationModule> >(modules);
        Assert.ThrowsExactly<NotSupportedException>(() =>
            ((IList<ICalculationModule>)modules).Add(
                new TestCalculationModule("other", "1.0")));
    }

    private sealed class TestCalculationModule(string code, string version) : ICalculationModule
    {
        public string Code { get; } = code;

        public string Version { get; } = version;

        public CalculationResult Calculate(CalculationContext context) =>
            throw new NotSupportedException("The registry test module does not perform calculations.");
    }
}
