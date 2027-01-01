using NormativProekt.Core.Domain.Applicability;

namespace NormativProekt.Core.Tests.Domain.Applicability;

[TestClass]
public sealed class RequirementAssessmentTests
{
    [TestMethod]
    public void Assessment_StoresConclusionReasonAndEvidence()
    {
        var requirementId = Guid.NewGuid();
        var provisionId = Guid.NewGuid();
        var time = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.FromHours(3));

        var assessment = new RequirementApplicabilityAssessment(
            requirementId, ApplicabilityStatus.Uncertain, " Требуется проверить переходное положение ",
            time, evidenceProvisionIds: [provisionId]);

        Assert.AreEqual(requirementId, assessment.RequirementId);
        Assert.AreEqual("Требуется проверить переходное положение", assessment.Reason);
        Assert.AreEqual(time.ToUniversalTime(), assessment.AssessedAtUtc);
        CollectionAssert.AreEqual(new[] { provisionId }, assessment.EvidenceProvisionIds.ToArray());
    }

    [TestMethod]
    public void Assessment_RejectsMissingReasonAndInvalidEvidence()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new RequirementApplicabilityAssessment(
            Guid.NewGuid(), ApplicabilityStatus.Uncertain, " ", DateTimeOffset.UtcNow));
        Assert.ThrowsExactly<ArgumentException>(() => new RequirementApplicabilityAssessment(
            Guid.NewGuid(), ApplicabilityStatus.Applicable, "Основание", DateTimeOffset.UtcNow,
            evidenceProvisionIds: [Guid.Empty]));
    }

    [TestMethod]
    public void Conflict_RequiresAtLeastTwoRequirementsAndLegalBasisWhenResolved()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var provision = Guid.NewGuid();

        var conflict = new RequirementConflict(
            [first, second], RequirementConflictKind.CompetingLegalBases, "Необходимо правовое сопоставление.",
            ConflictResolutionStatus.ResolvedByLegalBasis, provision);

        Assert.AreEqual(2, conflict.RequirementIds.Count);
        Assert.AreEqual(provision, conflict.ResolutionProvisionId);

        Assert.ThrowsExactly<ArgumentException>(() => new RequirementConflict(
            [first], RequirementConflictKind.UnclearPriority, "Недостаточно оснований."));
        Assert.ThrowsExactly<ArgumentException>(() => new RequirementConflict(
            [first, second], RequirementConflictKind.UnclearPriority, "Решено без ссылки.",
            ConflictResolutionStatus.ResolvedByLegalBasis));
    }

    [TestMethod]
    public void PlanningSelection_IsIndependentAndStoresRationale()
    {
        var projectId = Guid.NewGuid();
        var requirementId = Guid.NewGuid();

        var selection = new RequirementPlanningSelection(
            projectId, requirementId, "Сценарий перспективного планирования.", DateTimeOffset.UtcNow);

        Assert.AreEqual(projectId, selection.ProjectId);
        Assert.AreEqual(requirementId, selection.RequirementId);
        Assert.AreEqual("Сценарий перспективного планирования.", selection.Rationale);
    }
}
