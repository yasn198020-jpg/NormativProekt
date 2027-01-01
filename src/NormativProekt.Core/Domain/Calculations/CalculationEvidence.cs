namespace NormativProekt.Core.Domain.Calculations;

/// <summary>
/// Pins a calculation to the exact requirement, edition and provision used as evidence.
/// </summary>
public sealed class CalculationEvidence
{
    public CalculationEvidence(
        Guid calculationId,
        Guid requirementId,
        Guid editionId,
        Guid provisionId,
        CalculationEvidenceRole role,
        Guid? sourceId = null,
        Guid? id = null)
    {
        if (calculationId == Guid.Empty || requirementId == Guid.Empty
            || editionId == Guid.Empty || provisionId == Guid.Empty || sourceId == Guid.Empty)
        {
            throw new ArgumentException("Evidence references must be non-empty identifiers.");
        }

        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Evidence identifier cannot be empty.", nameof(id));
        }

        CalculationId = calculationId;
        RequirementId = requirementId;
        EditionId = editionId;
        ProvisionId = provisionId;
        Role = role;
        SourceId = sourceId;
    }

    public Guid Id { get; }

    public Guid CalculationId { get; }

    public Guid RequirementId { get; }

    public Guid EditionId { get; }

    public Guid ProvisionId { get; }

    public CalculationEvidenceRole Role { get; }

    public Guid? SourceId { get; }
}

public enum CalculationEvidenceRole
{
    AppliedRequirement = 1,
    ExclusionOrException = 2,
    TemporalBasis = 3,
    SupportingReference = 4
}
