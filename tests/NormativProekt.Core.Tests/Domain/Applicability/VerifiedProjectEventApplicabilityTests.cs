using NormativProekt.Core.Domain.Applicability;
using NormativProekt.Core.Domain.Objects;
using NormativProekt.Core.Domain.Requirements;

namespace NormativProekt.Core.Tests.Domain.Applicability;

[TestClass]
public sealed class VerifiedProjectEventApplicabilityTests
{
    [TestMethod]
    public void Evaluate_RequiresVerifiedActualEventDate()
    {
        var requirementId = Guid.NewGuid();
        var temporalId = Guid.NewGuid();
        var requirement = new NormativeRequirement(
            Guid.NewGuid(), "count", RequirementValueKind.FixedNumeric, RequirementVerificationStatus.Verified, numericValue: 1m,
            temporalRuleId: temporalId);
        var temporal = new RequirementTemporalRule(
            requirement.Id, validFrom: new DateOnly(2027, 1, 1),
            legalTriggerEventTypeCode: "permit",
            legalTriggerProvisionId: Guid.NewGuid(),
            verificationStatus: TemporalRuleVerificationStatus.Verified,
            id: temporalId);
        var projectId = Guid.NewGuid();
        var item = new RegulatedObject("building", Guid.NewGuid());
        var pendingEvent = new ProjectEvent(
            projectId, "permit", actualDate: new DateOnly(2027, 2, 1));

        var pendingContext = new RequirementApplicabilityContext(
            projectId, requirement, item, null, [], [item.TerritoryId], true,
            [pendingEvent], [], [], temporal);
        var pendingResult = new RequirementApplicabilityEvaluator().Evaluate(
            pendingContext, DateTimeOffset.UtcNow);

        Assert.AreEqual(ApplicabilityStatus.Uncertain, pendingResult.Status);

        var verifiedEvent = new ProjectEvent(
            projectId, "permit", actualDate: new DateOnly(2026, 12, 31),
            actualDateVerificationStatus: ProjectEventDateVerificationStatus.Verified);
        var verifiedContext = new RequirementApplicabilityContext(
            projectId, requirement, item, null, [], [item.TerritoryId], true,
            [verifiedEvent], [], [], temporal);
        var verifiedResult = new RequirementApplicabilityEvaluator().Evaluate(
            verifiedContext, DateTimeOffset.UtcNow);

        Assert.AreEqual(ApplicabilityStatus.NotApplicable, verifiedResult.Status);
        Assert.AreEqual(verifiedEvent.Id, verifiedResult.ProjectEventId);
    }
}
