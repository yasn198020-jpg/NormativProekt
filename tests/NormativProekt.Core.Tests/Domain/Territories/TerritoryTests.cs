using NormativProekt.Core.Domain.Territories;

namespace NormativProekt.Core.Tests.Domain.Territories;

[TestClass]
public sealed class TerritoryTests
{
    [TestMethod]
    public void Constructor_NormalizesNameAndCodes()
    {
        var parentId = Guid.NewGuid();
        var territory = new Territory(
            " Новосибирская область ",
            TerritoryType.AdministrativeRegion,
            parentId,
            " ОКТМО ",
            " 50000000 ");

        Assert.AreNotEqual(Guid.Empty, territory.Id);
        Assert.AreEqual("Новосибирская область", territory.Name);
        Assert.AreEqual(parentId, territory.ParentTerritoryId);
        Assert.AreEqual("ОКТМО", territory.CodeSystem);
        Assert.AreEqual("50000000", territory.Code);
    }

    [TestMethod]
    public void Constructor_AllowsRootTerritoryWithoutCode()
    {
        var territory = new Territory("Российская Федерация", TerritoryType.Country);

        Assert.IsNull(territory.ParentTerritoryId);
        Assert.IsNull(territory.CodeSystem);
        Assert.IsNull(territory.Code);
    }

    [TestMethod]
    public void Constructor_RejectsMissingName()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new Territory(" ", TerritoryType.Country));
    }

    [TestMethod]
    public void Constructor_RejectsInvalidTypeAndIdentifier()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Territory("Территория", (TerritoryType)999));
        Assert.ThrowsExactly<ArgumentException>(() => new Territory("Территория", TerritoryType.Other, id: Guid.Empty));
    }

    [TestMethod]
    public void Constructor_RejectsInvalidParentAndIncompleteCode()
    {
        var id = Guid.NewGuid();
        Assert.ThrowsExactly<ArgumentException>(() => new Territory(
            "Территория", TerritoryType.Other, parentTerritoryId: id, id: id));
        Assert.ThrowsExactly<ArgumentException>(() => new Territory(
            "Территория", TerritoryType.Other, codeSystem: "ОКТМО"));
    }
}
