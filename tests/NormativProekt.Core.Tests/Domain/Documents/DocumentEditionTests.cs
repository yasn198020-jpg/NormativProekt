using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Tests.Domain.Documents;

[TestClass]
public sealed class DocumentEditionTests
{
    [TestMethod]
    public void Constructor_PreservesIndependentCalendarDates()
    {
        var documentId = Guid.NewGuid();
        var edition = new DocumentEdition(
            documentId,
            "Редакция от 01.01.2027",
            adoptedOn: new DateOnly(2026, 12, 20),
            publishedOn: new DateOnly(2026, 12, 25),
            effectiveFrom: new DateOnly(2027, 1, 1),
            ceasedOn: new DateOnly(2027, 12, 31));

        Assert.AreNotEqual(Guid.Empty, edition.Id);
        Assert.AreEqual(documentId, edition.DocumentId);
        Assert.AreEqual(new DateOnly(2026, 12, 20), edition.AdoptedOn);
        Assert.AreEqual(new DateOnly(2026, 12, 25), edition.PublishedOn);
        Assert.AreEqual(new DateOnly(2027, 1, 1), edition.EffectiveFrom);
        Assert.AreEqual(new DateOnly(2027, 12, 31), edition.CeasedOn);
    }

    [TestMethod]
    public void Constructor_AllowsUnknownDates()
    {
        var edition = new DocumentEdition(Guid.NewGuid());

        Assert.IsNull(edition.AdoptedOn);
        Assert.IsNull(edition.PublishedOn);
        Assert.IsNull(edition.EffectiveFrom);
        Assert.IsNull(edition.CeasedOn);
        Assert.IsNull(edition.EditionLabel);
    }

    [TestMethod]
    public void Constructor_DoesNotInferDateOrder()
    {
        var edition = new DocumentEdition(
            Guid.NewGuid(),
            adoptedOn: new DateOnly(2027, 2, 1),
            publishedOn: new DateOnly(2027, 1, 1));

        Assert.AreEqual(new DateOnly(2027, 2, 1), edition.AdoptedOn);
        Assert.AreEqual(new DateOnly(2027, 1, 1), edition.PublishedOn);
    }

    [TestMethod]
    public void Constructor_RejectsEmptyDocumentIdentifier()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new DocumentEdition(Guid.Empty));
    }
}
