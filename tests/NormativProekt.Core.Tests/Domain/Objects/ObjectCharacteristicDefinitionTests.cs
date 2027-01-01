using NormativProekt.Core.Domain.Objects;

namespace NormativProekt.Core.Tests.Domain.Objects;

[TestClass]
public sealed class ObjectCharacteristicDefinitionTests
{
    [TestMethod]
    public void Definition_StoresTypeUnitAndRequiredFlag()
    {
        var definition = new ObjectCharacteristicDefinition(
            "residential-building", "total-area", "Общая площадь",
            CharacteristicValueType.Number, "m2", isRequired: true);

        Assert.AreEqual("residential-building", definition.ObjectTypeCode);
        Assert.AreEqual("total-area", definition.Code);
        Assert.AreEqual("m2", definition.UnitCode);
        Assert.IsTrue(definition.IsRequired);
    }

    [TestMethod]
    public void Definition_RejectsMissingNumericUnitAndUnitForText()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new ObjectCharacteristicDefinition(
            "building", "area", "Площадь", CharacteristicValueType.Number));
        Assert.ThrowsExactly<ArgumentException>(() => new ObjectCharacteristicDefinition(
            "building", "class", "Класс", CharacteristicValueType.Text, "m2"));
    }
}
