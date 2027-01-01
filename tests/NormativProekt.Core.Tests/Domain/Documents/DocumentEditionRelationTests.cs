using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Tests.Domain.Documents;

[TestClass]
public sealed class DocumentEditionRelationTests
{
    [TestMethod]
    public void Constructor_StoresDirectedRelation()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var provisionId = Guid.NewGuid();

        var relation = new DocumentEditionRelation(
            sourceId, targetId, DocumentEditionRelationType.Amends, provisionId);

        Assert.AreEqual(sourceId, relation.SourceEditionId);
        Assert.AreEqual(targetId, relation.TargetEditionId);
        Assert.AreEqual(provisionId, relation.SourceProvisionId);
    }

    [TestMethod]
    public void Constructor_RejectsSelfReferenceAndEmptyIdentifiers()
    {
        var editionId = Guid.NewGuid();
        Assert.ThrowsExactly<ArgumentException>(() => new DocumentEditionRelation(
            editionId, editionId, DocumentEditionRelationType.References));
        Assert.ThrowsExactly<ArgumentException>(() => new DocumentEditionRelation(
            Guid.Empty, Guid.NewGuid(), DocumentEditionRelationType.References));
        Assert.ThrowsExactly<ArgumentException>(() => new DocumentEditionRelation(
            Guid.NewGuid(), Guid.NewGuid(), DocumentEditionRelationType.References, id: Guid.Empty));
    }

    [TestMethod]
    public void Constructor_RejectsInvalidRelationType()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new DocumentEditionRelation(
            Guid.NewGuid(), Guid.NewGuid(), (DocumentEditionRelationType)999));
    }
}
