using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Tests.Domain.Documents;

[TestClass]
public sealed class DocumentProvisionTests
{
    [TestMethod]
    public void Constructor_TrimsLocatorAndHeadingAndCreatesIdentifier()
    {
        var editionId = Guid.NewGuid();

        var provision = new DocumentProvision(
            editionId,
            "  таблица 8.16  ",
            "  Расчётные показатели  ");

        Assert.AreNotEqual(Guid.Empty, provision.Id);
        Assert.AreEqual(editionId, provision.EditionId);
        Assert.AreEqual("таблица 8.16", provision.Locator);
        Assert.AreEqual("Расчётные показатели", provision.Heading);
    }

    [TestMethod]
    public void Constructor_AllowsMissingOptionalHeading()
    {
        var provision = new DocumentProvision(Guid.NewGuid(), "8.112");

        Assert.IsNull(provision.Heading);
    }

    [TestMethod]
    public void Constructor_RejectsEmptyEditionIdentifier()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            new DocumentProvision(Guid.Empty, "8.112"));
    }

    [TestMethod]
    public void Constructor_RejectsMissingLocator()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            new DocumentProvision(Guid.NewGuid(), " "));
    }

    [TestMethod]
    public void Constructor_RejectsEmptyIdentifier()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            new DocumentProvision(Guid.NewGuid(), "8.112", id: Guid.Empty));
    }
}
