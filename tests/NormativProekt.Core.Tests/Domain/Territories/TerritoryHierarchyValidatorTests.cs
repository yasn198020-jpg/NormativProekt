using NormativProekt.Core.Domain.Territories;

namespace NormativProekt.Core.Tests.Domain.Territories;

[TestClass]
public sealed class TerritoryHierarchyValidatorTests
{
    [TestMethod]
    public void Validate_AcceptsCompleteAcyclicHierarchy()
    {
        var country = new Territory("Страна", TerritoryType.Country);
        var region = new Territory("Регион", TerritoryType.AdministrativeRegion, country.Id);
        var municipality = new Territory("Муниципалитет", TerritoryType.Municipality, region.Id);

        var result = new TerritoryHierarchyValidator().Validate([country, region, municipality]);

        Assert.IsTrue(result.IsValid);
    }

    [TestMethod]
    public void Validate_RejectsMissingParent()
    {
        var territory = new Territory("Регион", TerritoryType.AdministrativeRegion, Guid.NewGuid());

        var result = new TerritoryHierarchyValidator().Validate([territory]);

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Errors[0].Contains("Parent territory", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Validate_RejectsCycles()
    {
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var first = new Territory("Первый", TerritoryType.Other, secondId, id: firstId);
        var second = new Territory("Второй", TerritoryType.Other, firstId, id: secondId);

        var result = new TerritoryHierarchyValidator().Validate([first, second]);

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Errors.Any(x => x.Contains("cycle", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public void Validate_RejectsDuplicateIdentifiers()
    {
        var id = Guid.NewGuid();
        var first = new Territory("Первый", TerritoryType.Other, id: id);
        var second = new Territory("Второй", TerritoryType.Other, id: id);

        var result = new TerritoryHierarchyValidator().Validate([first, second]);

        Assert.IsFalse(result.IsValid);
    }
}
