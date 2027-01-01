namespace NormativProekt.Core.Domain.Projects;

/// <summary>
/// Associates a regulated object with a project without making the object
/// itself dependent on a particular project.
/// </summary>
public sealed class ProjectObject
{
    public ProjectObject(
        Guid projectId,
        Guid regulatedObjectId,
        ProjectObjectRole role = ProjectObjectRole.Subject,
        Guid? id = null)
    {
        if (projectId == Guid.Empty)
        {
            throw new ArgumentException("Project identifier cannot be empty.", nameof(projectId));
        }

        if (regulatedObjectId == Guid.Empty)
        {
            throw new ArgumentException("Regulated object identifier cannot be empty.", nameof(regulatedObjectId));
        }

        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role));
        }

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Project-object identifier cannot be empty.", nameof(id));
        }

        ProjectId = projectId;
        RegulatedObjectId = regulatedObjectId;
        Role = role;
    }

    public Guid Id { get; }

    public Guid ProjectId { get; }

    public Guid RegulatedObjectId { get; }

    public ProjectObjectRole Role { get; }
}

public enum ProjectObjectRole
{
    Subject = 1,
    Related = 2,
    Context = 3
}
