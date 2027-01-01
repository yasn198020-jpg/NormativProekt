using NormativProekt.Core.Domain.Applicability;

namespace NormativProekt.Core.Tests.Domain.Applicability;

[TestClass]
public sealed class TemporalApplicabilityTests
{
    [TestMethod]
    public void ProjectEvent_StoresPlannedAndActualDatesSeparately()
    {
        var projectId = Guid.NewGuid();
        var eventItem = new ProjectEvent(
            projectId, "planning-document-approval",
            plannedDate: new DateOnly(2027, 3, 1),
            actualDate: new DateOnly(2027, 3, 5),
            dateEvidenceProvisionId: Guid.NewGuid());

        Assert.AreEqual(projectId, eventItem.ProjectId);
        Assert.AreEqual(new DateOnly(2027, 3, 1), eventItem.PlannedDate);
        Assert.AreEqual(new DateOnly(2027, 3, 5), eventItem.ActualDate);
        Assert.IsNotNull(eventItem.DateEvidenceProvisionId);
    }

    [TestMethod]
    public void ProjectEvent_AllowsUnknownDates()
    {
        var eventItem = new ProjectEvent(Guid.NewGuid(), "expert-review");

        Assert.IsNull(eventItem.PlannedDate);
        Assert.IsNull(eventItem.ActualDate);
    }

    [TestMethod]
    public void ProjectEvent_RejectsInvalidEvidenceAndIdentifiers()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new ProjectEvent(Guid.Empty, "event"));
        Assert.ThrowsExactly<ArgumentException>(() => new ProjectEvent(Guid.NewGuid(), "event",
            dateEvidenceProvisionId: Guid.NewGuid()));
        Assert.ThrowsExactly<ArgumentException>(() => new ProjectEvent(Guid.NewGuid(), "event",
            actualDate: new DateOnly(2027, 1, 1), dateEvidenceProvisionId: Guid.Empty));
    }

    [TestMethod]
    public void TemporalRule_StoresDatesAndVerifiedLegalTrigger()
    {
        var provisionId = Guid.NewGuid();
        var rule = new RequirementTemporalRule(
            Guid.NewGuid(), new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31),
            "permit-application", provisionId, TemporalRuleVerificationStatus.Verified);

        Assert.AreEqual(new DateOnly(2027, 1, 1), rule.ValidFrom);
        Assert.AreEqual(new DateOnly(2027, 12, 31), rule.ValidThrough);
        Assert.AreEqual("permit-application", rule.LegalTriggerEventTypeCode);
        Assert.AreEqual(provisionId, rule.LegalTriggerProvisionId);
    }

    [TestMethod]
    public void TemporalRule_AllowsUnknownDatesAndNoTrigger()
    {
        var rule = new RequirementTemporalRule(Guid.NewGuid());

        Assert.IsNull(rule.ValidFrom);
        Assert.IsNull(rule.ValidThrough);
        Assert.IsNull(rule.LegalTriggerEventTypeCode);
    }

    [TestMethod]
    public void TemporalRule_RejectsInvalidPeriodAndIncompleteTrigger()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new RequirementTemporalRule(
            Guid.NewGuid(), new DateOnly(2027, 12, 31), new DateOnly(2027, 1, 1)));
        Assert.ThrowsExactly<ArgumentException>(() => new RequirementTemporalRule(
            Guid.NewGuid(), legalTriggerEventTypeCode: "permit-application"));
        Assert.ThrowsExactly<ArgumentException>(() => new RequirementTemporalRule(
            Guid.NewGuid(), legalTriggerProvisionId: Guid.NewGuid()));
    }
}
