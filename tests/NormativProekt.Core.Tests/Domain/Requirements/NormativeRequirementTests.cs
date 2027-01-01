using NormativProekt.Core.Domain.Requirements;

namespace NormativProekt.Core.Tests.Domain.Requirements;

[TestClass]
public sealed class NormativeRequirementTests
{
    [TestMethod]
    public void MeasurementUnit_NormalizesRequiredValues()
    {
        var unit = new MeasurementUnit(" square-metre ", " m² ", " area ");

        Assert.AreNotEqual(Guid.Empty, unit.Id);
        Assert.AreEqual("square-metre", unit.Code);
        Assert.AreEqual("m²", unit.Symbol);
        Assert.AreEqual("area", unit.DimensionCode);
    }

    [TestMethod]
    public void NormativeIndicator_RequiresUnitOnlyForNumericValues()
    {
        var numeric = new NormativeIndicator("floor-area", "Площадь", IndicatorValueType.Numeric, "m2");
        var qualitative = new NormativeIndicator("building-class", "Класс здания", IndicatorValueType.Text);

        Assert.AreEqual("m2", numeric.UnitCode);
        Assert.IsNull(qualitative.UnitCode);
        Assert.ThrowsExactly<ArgumentException>(() =>
            new NormativeIndicator("area", "Площадь", IndicatorValueType.Numeric));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new NormativeIndicator("class", "Класс", IndicatorValueType.Text, "m2"));
    }

    [TestMethod]
    public void Requirement_StoresVerifiedFixedNumericValueAndTerritory()
    {
        var provisionId = Guid.NewGuid();
        var territoryId = Guid.NewGuid();

        var requirement = new NormativeRequirement(
            provisionId, "parking-ratio", RequirementValueKind.FixedNumeric,
            RequirementVerificationStatus.Verified, numericValue: 1.25m,
            territorialScope: RequirementTerritorialScope.TerritoryAndDescendants,
            territoryId: territoryId);

        Assert.AreEqual(provisionId, requirement.ProvisionId);
        Assert.AreEqual("parking-ratio", requirement.IndicatorCode);
        Assert.AreEqual(1.25m, requirement.NumericValue);
        Assert.AreEqual(territoryId, requirement.TerritoryId);
        Assert.AreEqual(RequirementVerificationStatus.Verified, requirement.VerificationStatus);
    }

    [TestMethod]
    public void Requirement_StoresFormulaOrQualitativeValue()
    {
        var formula = new NormativeRequirement(
            Guid.NewGuid(), "required-count", RequirementValueKind.Formula, formulaCode: "parking-count-v1");
        var qualitative = new NormativeRequirement(
            Guid.NewGuid(), "access-condition", RequirementValueKind.Qualitative,
            qualitativeText: "Условие должно быть выполнено.");

        Assert.AreEqual("parking-count-v1", formula.FormulaCode);
        Assert.AreEqual("Условие должно быть выполнено.", qualitative.QualitativeText);
    }

    [TestMethod]
    public void Requirement_RejectsMissingOrAmbiguousValue()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            new NormativeRequirement(Guid.NewGuid(), "ratio", RequirementValueKind.FixedNumeric));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new NormativeRequirement(Guid.NewGuid(), "ratio", RequirementValueKind.FixedNumeric,
                numericValue: 1m, formulaCode: "f"));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new NormativeRequirement(Guid.NewGuid(), "ratio", RequirementValueKind.Formula));
    }

    [TestMethod]
    public void Requirement_RejectsInvalidTerritorialScope()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            new NormativeRequirement(Guid.NewGuid(), "ratio", RequirementValueKind.FixedNumeric,
                numericValue: 1m, territorialScope: RequirementTerritorialScope.TerritoryOnly));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new NormativeRequirement(Guid.NewGuid(), "ratio", RequirementValueKind.FixedNumeric,
                numericValue: 1m, territoryId: Guid.NewGuid()));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new NormativeRequirement(Guid.NewGuid(), "ratio", RequirementValueKind.FixedNumeric,
                numericValue: 1m, territoryId: Guid.Empty,
                territorialScope: RequirementTerritorialScope.TerritoryOnly));
    }

    [TestMethod]
    public void Requirement_RejectsEmptyProvisionAndInvalidEnums()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            new NormativeRequirement(Guid.Empty, "ratio", RequirementValueKind.FixedNumeric, numericValue: 1m));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new NormativeRequirement(Guid.NewGuid(), "ratio", (RequirementValueKind)999, numericValue: 1m));
    }
}
