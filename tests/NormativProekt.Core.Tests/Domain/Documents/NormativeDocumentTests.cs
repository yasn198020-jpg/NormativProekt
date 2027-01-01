using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Tests.Domain.Documents;

[TestClass]
public sealed class NormativeDocumentTests
{
    [TestMethod]
    public void Constructor_TrimsRequiredTextAndCreatesIdentifier()
    {
        var document = new NormativeDocument("  190-ФЗ  ", "  Градостроительный кодекс  ");

        Assert.AreNotEqual(Guid.Empty, document.Id);
        Assert.AreEqual("190-ФЗ", document.Designation);
        Assert.AreEqual("Градостроительный кодекс", document.Title);
    }

    [TestMethod]
    public void Constructor_RejectsMissingDesignation()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            new NormativeDocument(" ", "Название"));
    }

    [TestMethod]
    public void Constructor_RejectsMissingTitle()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            new NormativeDocument("190-ФЗ", " "));
    }

    [TestMethod]
    public void Constructor_RejectsEmptyIdentifier()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            new NormativeDocument("190-ФЗ", "Название", Guid.Empty));
    }
}
