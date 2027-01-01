namespace NormativProekt.Core.Domain.Requirements;

/// <summary>
/// Connects a normative indicator and its value or formula to a precise document provision.
/// </summary>
public sealed class NormativeRequirement
{
    public NormativeRequirement(
        Guid provisionId,
        string indicatorCode,
        RequirementValueKind valueKind,
        RequirementVerificationStatus verificationStatus = RequirementVerificationStatus.PendingReview,
        decimal? numericValue = null,
        string? formulaCode = null,
        string? qualitativeText = null,
        RequirementTerritorialScope territorialScope = RequirementTerritorialScope.Nationwide,
        Guid? territoryId = null,
        Guid? applicabilityRootGroupId = null,
        Guid? temporalRuleId = null,
        Guid? id = null)
    {
        if (provisionId == Guid.Empty)
        {
            throw new ArgumentException("Provision identifier cannot be empty.", nameof(provisionId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(indicatorCode);

        if (!Enum.IsDefined(valueKind))
        {
            throw new ArgumentOutOfRangeException(nameof(valueKind));
        }

        if (!Enum.IsDefined(verificationStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(verificationStatus));
        }

        if (!Enum.IsDefined(territorialScope))
        {
            throw new ArgumentOutOfRangeException(nameof(territorialScope));
        }

        var suppliedValues = (numericValue.HasValue ? 1 : 0)
            + (!string.IsNullOrWhiteSpace(formulaCode) ? 1 : 0)
            + (!string.IsNullOrWhiteSpace(qualitativeText) ? 1 : 0);

        var validValue = valueKind switch
        {
            RequirementValueKind.FixedNumeric => numericValue.HasValue && suppliedValues == 1,
            RequirementValueKind.Formula => !string.IsNullOrWhiteSpace(formulaCode) && suppliedValues == 1,
            RequirementValueKind.Qualitative => !string.IsNullOrWhiteSpace(qualitativeText) && suppliedValues == 1,
            _ => false
        };

        if (!validValue)
        {
            throw new ArgumentException("Exactly one value matching ValueKind must be provided.");
        }

        if (applicabilityRootGroupId == Guid.Empty || temporalRuleId == Guid.Empty)
        {
            throw new ArgumentException("Optional condition group and temporal rule references cannot be empty.");
        }

        if (territorialScope == RequirementTerritorialScope.Nationwide && territoryId.HasValue)
        {
            throw new ArgumentException("A nationwide requirement cannot specify a territory.", nameof(territoryId));
        }

        if (territorialScope != RequirementTerritorialScope.Nationwide && (!territoryId.HasValue || territoryId == Guid.Empty))
        {
            throw new ArgumentException("A territorial requirement must specify a territory.", nameof(territoryId));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Requirement identifier cannot be empty.", nameof(id));
        }

        ProvisionId = provisionId;
        IndicatorCode = indicatorCode.Trim();
        ValueKind = valueKind;
        VerificationStatus = verificationStatus;
        NumericValue = numericValue;
        FormulaCode = string.IsNullOrWhiteSpace(formulaCode) ? null : formulaCode.Trim();
        QualitativeText = string.IsNullOrWhiteSpace(qualitativeText) ? null : qualitativeText.Trim();
        TerritorialScope = territorialScope;
        TerritoryId = territoryId;
        ApplicabilityRootGroupId = applicabilityRootGroupId;
        TemporalRuleId = temporalRuleId;
    }

    public Guid Id { get; }

    public Guid ProvisionId { get; }

    public string IndicatorCode { get; }

    public RequirementValueKind ValueKind { get; }

    public RequirementVerificationStatus VerificationStatus { get; }

    public decimal? NumericValue { get; }

    public string? FormulaCode { get; }

    public string? QualitativeText { get; }

    public RequirementTerritorialScope TerritorialScope { get; }

    public Guid? TerritoryId { get; }

    public Guid? ApplicabilityRootGroupId { get; }

    public Guid? TemporalRuleId { get; }
}

public enum RequirementValueKind
{
    FixedNumeric = 1,
    Formula = 2,
    Qualitative = 3
}

public enum RequirementVerificationStatus
{
    PendingReview = 1,
    Verified = 2,
    Rejected = 3
}

public enum RequirementTerritorialScope
{
    Nationwide = 1,
    TerritoryOnly = 2,
    TerritoryAndDescendants = 3
}
