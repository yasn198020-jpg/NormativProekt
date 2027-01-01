namespace NormativProekt.Core.Domain.Objects;

/// <summary>
/// Describes a category of regulated objects using a stable, module-neutral code.
/// </summary>
public sealed class ObjectTypeDefinition
{
    public ObjectTypeDefinition(string code, string name, Guid? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Id = id ?? Guid.NewGuid();
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Object type identifier cannot be empty.", nameof(id));
        }

        Code = code.Trim();
        Name = name.Trim();
    }

    public Guid Id { get; }

    public string Code { get; }

    public string Name { get; }
}
