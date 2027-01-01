namespace NormativProekt.Core.Domain.Applicability;

/// <summary>
/// Describes the known calendar validity and optional legal event trigger
/// for one requirement. ValidFrom and ValidThrough are inclusive; no legal
/// trigger is inferred from dates.
/// </summary>
public sealed class RequirementTemporalRule
{
    public RequirementTemporalRule(
        Guid requirementId,
        DateOnly? validFrom = null,
        DateOnly? validThrough = null,
        string? legalTriggerEventTypeCode = null,
        Guid? legalTriggerProvisionId = null,
        TemporalRuleVerificationStatus verificationStatus = TemporalRuleVerificationStatus.PendingReview,
        Guid? id = null)
    {
        if (requirementId == Guid.Empty)
        {
            throw new ArgumentException("Requirement identifier cannot be empty.", nameof(requirementId));
        }

        if (validFrom.HasValue && validThrough.HasValue && validThrough < validFrom)
        {
            throw new ArgumentException("Validity end cannot precede validity start.");
        }

        if (!Enum.IsDefined(verificationStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(verificationStatus));
        }

        var hasTriggerCode = !string.IsNullOrWhiteSpace(legalTriggerEventTypeCode);
        if (hasTriggerCode != legalTriggerProvisionId.HasValue || legalTriggerProvisionId == Guid.Empty)
        {
            throw new ArgumentException("A legal trigger event type and its source provision must be provided together.");
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Temporal rule identifier cannot be empty.", nameof(id));
        }

        RequirementId = requirementId;
        ValidFrom = validFrom;
        ValidThrough = validThrough;
        LegalTriggerEventTypeCode = hasTriggerCode ? legalTriggerEventTypeCode!.Trim() : null;
        LegalTriggerProvisionId = legalTriggerProvisionId;
        VerificationStatus = verificationStatus;
    }

    public Guid Id { get; }

    public Guid RequirementId { get; }

    public DateOnly? ValidFrom { get; }

    public DateOnly? ValidThrough { get; }

    public string? LegalTriggerEventTypeCode { get; }

    public Guid? LegalTriggerProvisionId { get; }

    public TemporalRuleVerificationStatus VerificationStatus { get; }
}

public enum TemporalRuleVerificationStatus
{
    PendingReview = 1,
    Verified = 2,
    Rejected = 3
}
