namespace NormativProekt.Core.Domain.Documents;

/// <summary>Append-only record that an operator inspected a stored candidate PDF; it does not verify legal status.</summary>
public sealed class DocumentCandidateInspection
{
    public DocumentCandidateInspection(Guid candidateId, Guid artifactId, DateTimeOffset inspectedAtUtc, string? note = null, Guid? id = null)
    {
        if (candidateId == Guid.Empty || artifactId == Guid.Empty || id == Guid.Empty) throw new ArgumentException("Identifiers cannot be empty.");
        if (inspectedAtUtc == default) throw new ArgumentOutOfRangeException(nameof(inspectedAtUtc));
        CandidateId = candidateId; ArtifactId = artifactId; InspectedAtUtc = inspectedAtUtc.ToUniversalTime();
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(); Id = id ?? Guid.NewGuid();
    }
    public Guid Id { get; }
    public Guid CandidateId { get; }
    public Guid ArtifactId { get; }
    public DateTimeOffset InspectedAtUtc { get; }
    public string? Note { get; }
}
