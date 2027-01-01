using NormativProekt.Core.Domain.Objects;

namespace NormativProekt.Core.Tests.Domain.Objects;

[TestClass]
public sealed class RegulatedObjectTests
{
    [TestMethod]
    public void ObjectTypeDefinition_NormalizesRequiredValues()
    {
        var type = new ObjectTypeDefinition(" residential-building ", " Жилое здание ");

        Assert.AreNotEqual(Guid.Empty, type.Id);
        Assert.AreEqual("residential-building", type.Code);
        Assert.AreEqual("Жилое здание", type.Name);
    }

    [TestMethod]
    public void RegulatedObject_StoresTypeAndTerritory()
    {
        var territoryId = Guid.NewGuid();
        var item = new RegulatedObject(" apartment-building ", territoryId, " Дом ");

        Assert.AreEqual("apartment-building", item.ObjectTypeCode);
        Assert.AreEqual(territoryId, item.TerritoryId);
        Assert.AreEqual("Дом", item.Name);
    }

    [TestMethod]
    public void RegulatedObject_RejectsMissingTypeOrTerritory()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new RegulatedObject(" ", Guid.NewGuid()));
        Assert.ThrowsExactly<ArgumentException>(() => new RegulatedObject("building", Guid.Empty));
    }

    [TestMethod]
    public void CharacteristicValue_StoresMatchingNumericValue()
    {
        var objectId = Guid.NewGuid();
        var value = new ObjectCharacteristicValue(
            objectId, "total-area", CharacteristicValueType.Number, CharacteristicValueOrigin.UserInput,
            numberValue: 1250.5m, unitCode: "m2");

        Assert.AreEqual(objectId, value.ObjectId);
        Assert.AreEqual(1250.5m, value.NumberValue);
        Assert.AreEqual("m2", value.UnitCode);
        Assert.IsNull(value.TextValue);
    }

    [TestMethod]
    public void CharacteristicValue_AllowsFalseBooleanValue()
    {
        var value = new ObjectCharacteristicValue(
            Guid.NewGuid(), "has-parking", CharacteristicValueType.Boolean,
            CharacteristicValueOrigin.UserInput, booleanValue: false);

        Assert.AreEqual(false, value.BooleanValue);
    }

    [TestMethod]
    public void CharacteristicValue_RejectsMissingOrMismatchedValues()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new ObjectCharacteristicValue(
            Guid.NewGuid(), "area", CharacteristicValueType.Number, CharacteristicValueOrigin.UserInput));
        Assert.ThrowsExactly<ArgumentException>(() => new ObjectCharacteristicValue(
            Guid.NewGuid(), "area", CharacteristicValueType.Number, CharacteristicValueOrigin.UserInput,
            textValue: "100"));
        Assert.ThrowsExactly<ArgumentException>(() => new ObjectCharacteristicValue(
            Guid.NewGuid(), "area", CharacteristicValueType.Number, CharacteristicValueOrigin.UserInput,
            numberValue: 100m, textValue: "100"));
    }

    [TestMethod]
    public void CharacteristicValue_RejectsInvalidMetadata()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ObjectCharacteristicValue(
            Guid.NewGuid(), "area", (CharacteristicValueType)999, CharacteristicValueOrigin.UserInput,
            numberValue: 10m));
        Assert.ThrowsExactly<ArgumentException>(() => new ObjectCharacteristicValue(
            Guid.NewGuid(), "area", CharacteristicValueType.Text, CharacteristicValueOrigin.UserInput,
            textValue: "yes", unitCode: "m2"));
    }
}
