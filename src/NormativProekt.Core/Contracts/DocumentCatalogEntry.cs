using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Contracts;

/// <summary>
/// A read model for one archived document edition, including its provenance and original-file metadata.
/// </summary>
public sealed class DocumentCatalogEntry
{
    public DocumentCatalogEntry(
        NormativeDocument document,
        DocumentEdition edition,
        IEnumerable<DocumentSource> sources,
        StoredDocumentFile? originalFile)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(edition);
        ArgumentNullException.ThrowIfNull(sources);

        if (edition.DocumentId != document.Id)
            throw new ArgumentException("The edition does not belong to the supplied document.", nameof(edition));

        var sourceCopy = sources.ToArray();
        if (sourceCopy.Any(source => source is null || source.EditionId != edition.Id))
            throw new ArgumentException("Every source must belong to the supplied edition.", nameof(sources));
        if (originalFile is not null &&
            (originalFile.EditionId != edition.Id || originalFile.Kind != StoredDocumentFileKind.Original))
            throw new ArgumentException("The file must be the original file for the supplied edition.", nameof(originalFile));

        Document = document;
        Edition = edition;
        Sources = Array.AsReadOnly(sourceCopy);
        OriginalFile = originalFile;
    }

    public NormativeDocument Document { get; }

    public DocumentEdition Edition { get; }

    public IReadOnlyList<DocumentSource> Sources { get; }

    public StoredDocumentFile? OriginalFile { get; }
}
