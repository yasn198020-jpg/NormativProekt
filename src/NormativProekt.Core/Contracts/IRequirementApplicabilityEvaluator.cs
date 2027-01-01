using NormativProekt.Core.Domain.Applicability;

namespace NormativProekt.Core.Contracts;

/// <summary>
/// Evaluates whether a requirement applies to a project object using explicit facts and rules.
/// </summary>
public interface IRequirementApplicabilityEvaluator
{
    RequirementApplicabilityAssessment Evaluate(
        RequirementApplicabilityContext context,
        DateTimeOffset assessedAt);
}
