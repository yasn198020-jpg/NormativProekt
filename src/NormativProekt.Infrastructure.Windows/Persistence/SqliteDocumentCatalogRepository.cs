using System.Globalization;
using Microsoft.Data.Sqlite;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Infrastructure.Windows.Persistence;

/// <summary>
/// SQLite read repository for archived document editions and their provenance.
/// </summary>
public sealed class SqliteDocumentCatalogRepository : IDocumentCatalogRepository
{
    private readonly WindowsSqliteDatabase _database;

    public SqliteDocumentCatalogRepository(WindowsSqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _database = database;
    }

    public async Task<IReadOnlyList<DocumentCatalogEntry>> SearchAsync(
        string? query = null,
        int pageSize = 50,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        if (pageSize is < 1 or > 200)
            throw new ArgumentOutOfRangeException(nameof(pageSize), "Page size must be between 1 and 200.");
        if (offset < 0)
            throw new ArgumentOutOfRangeException(nameof(offset));

        var normalizedQuery = string.IsNullOrWhiteSpace(query) ? null : query.Trim();

        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        connection.CreateFunction<string, string, int>(
            "np_contains_ordinal_ignore_case",
            static (value, search) => value.Contains(search, StringComparison.OrdinalIgnoreCase) ? 1 : 0);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            WITH page AS (
                SELECT e.id
                FROM document_editions e
                INNER JOIN normative_documents d ON d.id = e.document_id
                WHERE
                    ($query = '' OR
                     np_contains_ordinal_ignore_case(d.designation, $query) = 1 OR
                     np_contains_ordinal_ignore_case(d.title, $query) = 1)
                ORDER BY d.designation COLLATE NOCASE, e.published_on DESC, e.id
                LIMIT $pageSize OFFSET $offset
            )
            SELECT
                d.id, d.designation, d.title,
                e.id, e.edition_label, e.adopted_on, e.published_on, e.effective_from, e.ceased_on,
                s.id, s.locator, s.source_type, s.retrieved_at_utc, s.content_sha256,
                s.verification_status, s.acquisition_uri, s.transport, s.source_code,
                f.id, f.kind, f.file_name, f.media_type, f.length, f.sha256, f.stored_at_utc
            FROM page p
            INNER JOIN document_editions e ON e.id = p.id
            INNER JOIN normative_documents d ON d.id = e.document_id
            LEFT JOIN document_sources s ON s.edition_id = e.id
            LEFT JOIN stored_document_files f ON f.edition_id = e.id AND f.kind = 1
            ORDER BY d.designation COLLATE NOCASE, e.published_on DESC, e.id, s.id;
            """;
        command.Parameters.AddWithValue("$query", normalizedQuery ?? string.Empty);
        command.Parameters.AddWithValue("$pageSize", pageSize);
        command.Parameters.AddWithValue("$offset", offset);

        var entries = new List<DocumentCatalogEntry>();
        var currentEditionId = Guid.Empty;
        NormativeDocument? currentDocument = null;
        DocumentEdition? currentEdition = null;
        var currentSources = new List<DocumentSource>();
        StoredDocumentFile? currentOriginal = null;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var documentId = Guid.Parse(reader.GetString(0));
            var editionId = Guid.Parse(reader.GetString(3));

            if (editionId != currentEditionId)
            {
                AddCurrentEntry();
                currentEditionId = editionId;
                currentDocument = new NormativeDocument(reader.GetString(1), reader.GetString(2), documentId);
                currentEdition = new DocumentEdition(
                    documentId,
                    ReadNullableString(reader, 4),
                    ReadDateOnly(reader, 5),
                    ReadDateOnly(reader, 6),
                    ReadDateOnly(reader, 7),
                    ReadDateOnly(reader, 8),
                    editionId);
                currentSources = new List<DocumentSource>();
                currentOriginal = null;
            }

            if (!reader.IsDBNull(9))
            {
                currentSources.Add(new DocumentSource(
                    editionId,
                    reader.GetString(10),
                    (DocumentSourceType)reader.GetInt32(11),
                    DateTimeOffset.Parse(reader.GetString(12), CultureInfo.InvariantCulture, DateTimeStyles.None),
                    ReadNullableString(reader, 13),
                    (SourceVerificationStatus)reader.GetInt32(14),
                    Guid.Parse(reader.GetString(9)),
                    ReadNullableUri(reader, 15),
                    reader.IsDBNull(16) ? null : (DocumentAcquisitionTransport)reader.GetInt32(16),
                    ReadNullableString(reader, 17)));
            }

            if (!reader.IsDBNull(18))
            {
                currentOriginal = new StoredDocumentFile(
                    Guid.Parse(reader.GetString(18)),
                    editionId,
                    (StoredDocumentFileKind)reader.GetInt32(19),
                    reader.GetString(20),
                    reader.GetString(21),
                    reader.GetInt64(22),
                    reader.GetString(23),
                    DateTimeOffset.Parse(reader.GetString(24), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));
            }
        }

        AddCurrentEntry();
        return entries.AsReadOnly();

        void AddCurrentEntry()
        {
            if (currentDocument is null || currentEdition is null)
                return;

            entries.Add(new DocumentCatalogEntry(
                currentDocument, currentEdition, currentSources, currentOriginal));
        }
    }

    private static string? ReadNullableString(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static DateOnly? ReadDateOnly(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? null
            : DateOnly.ParseExact(reader.GetString(ordinal), "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static Uri? ReadNullableUri(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : new Uri(reader.GetString(ordinal), UriKind.Absolute);
}
