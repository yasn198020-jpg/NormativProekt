using NormativProekt.Core.Domain.Projects;

namespace NormativProekt.Core.Tests.Domain.Projects;

[TestClass]
public sealed class ProjectObjectTests
{
    [TestMethod]
    public void Constructor_StoresProjectObjectRelationship()
    {
        var projectId = Guid.NewGuid();
        var objectId = Guid.NewGuid();

        var link = new ProjectObject(projectId, objectId, ProjectObjectRole.Related);

        Assert.AreEqual(projectId, link.ProjectId);
        Assert.AreEqual(objectId, link.RegulatedObjectId);
        Assert.AreEqual(ProjectObjectRole.Related, link.Role);
    }

    [TestMethod]
    public void Constructor_RejectsEmptyIdentifiersAndInvalidRole()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new ProjectObject(Guid.Empty, Guid.NewGuid()));
        Assert.ThrowsExactly<ArgumentException>(() => new ProjectObject(Guid.NewGuid(), Guid.Empty));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new ProjectObject(Guid.NewGuid(), Guid.NewGuid(), (ProjectObjectRole)999));
    }
}
