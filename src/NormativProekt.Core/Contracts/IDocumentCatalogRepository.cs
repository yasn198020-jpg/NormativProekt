namespace NormativProekt.Core.Contracts;

/// <summary>
/// Reads archived document editions from the local catalog.
/// Search results are descriptive records; they do not imply legal verification or applicability.
/// </summary>
public interface IDocumentCatalogRepository
{
    /// <summary>
    /// Searches by document designation or title. A null/blank query returns all editions.
    /// Results are ordered consistently and paged using a zero-based offset.
    /// </summary>
    Task<IReadOnlyList<DocumentCatalogEntry>> SearchAsync(
        string? query = null,
        int pageSize = 50,
        int offset = 0,
        CancellationToken cancellationToken = default);
}
