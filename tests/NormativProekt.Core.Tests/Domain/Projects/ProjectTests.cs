using NormativProekt.Core.Domain.Projects;

namespace NormativProekt.Core.Tests.Domain.Projects;

[TestClass]
public sealed class ProjectTests
{
    [TestMethod]
    public void Constructor_StoresPlanningModeAndIndependentDates()
    {
        var controlDate = new DateOnly(2027, 1, 1);
        var planningDate = new DateOnly(2028, 1, 1);

        var project = new Project(
            " Жилой комплекс ", NormativePlanningMode.FutureRequirements,
            controlDate, planningDate);

        Assert.AreNotEqual(Guid.Empty, project.Id);
        Assert.AreEqual("Жилой комплекс", project.Name);
        Assert.AreEqual(NormativePlanningMode.FutureRequirements, project.NormativePlanningMode);
        Assert.AreEqual(controlDate, project.ControlDate);
        Assert.AreEqual(planningDate, project.PlanningDate);
    }

    [TestMethod]
    public void Constructor_AllowsUnknownDates()
    {
        var project = new Project("Проект");

        Assert.IsNull(project.ControlDate);
        Assert.IsNull(project.PlanningDate);
        Assert.AreEqual(NormativePlanningMode.CurrentRequirements, project.NormativePlanningMode);
    }

    [TestMethod]
    public void Constructor_RejectsMissingNameAndInvalidMode()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new Project(" "));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new Project("Проект", (NormativePlanningMode)999));
    }
}
