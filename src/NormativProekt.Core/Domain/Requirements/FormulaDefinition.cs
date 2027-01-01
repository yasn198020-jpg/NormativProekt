namespace NormativProekt.Core.Domain.Requirements;

/// <summary>
/// Identifies a declarative formula by code and root expression node.
/// Formula evaluation is performed by a controlled calculation service, never by compiled code.
/// </summary>
public sealed class FormulaDefinition
{
    public FormulaDefinition(
        string code,
        string name,
        string outputIndicatorCode,
        Guid rootNodeId,
        FormulaVerificationStatus verificationStatus = FormulaVerificationStatus.PendingReview,
        Guid? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputIndicatorCode);

        if (rootNodeId == Guid.Empty)
        {
            throw new ArgumentException("Root formula node identifier cannot be empty.", nameof(rootNodeId));
        }

        if (!Enum.IsDefined(verificationStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(verificationStatus));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Formula identifier cannot be empty.", nameof(id));
        }

        Code = code.Trim();
        Name = name.Trim();
        OutputIndicatorCode = outputIndicatorCode.Trim();
        RootNodeId = rootNodeId;
        VerificationStatus = verificationStatus;
    }

    public Guid Id { get; }

    public string Code { get; }

    public string Name { get; }

    public string OutputIndicatorCode { get; }

    public Guid RootNodeId { get; }

    public FormulaVerificationStatus VerificationStatus { get; }
}

public enum FormulaVerificationStatus
{
    PendingReview = 1,
    Verified = 2,
    Rejected = 3
}
