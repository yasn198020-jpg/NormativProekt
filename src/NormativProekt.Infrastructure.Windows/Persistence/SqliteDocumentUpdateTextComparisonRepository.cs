using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Infrastructure.Windows.Persistence;

/// <summary>Append-only SQLite history for extracted-text comparisons of publication candidates.</summary>
public sealed class SqliteDocumentUpdateTextComparisonRepository : IDocumentUpdateTextComparisonRepository
{
    private readonly WindowsSqliteDatabase _database;

    public SqliteDocumentUpdateTextComparisonRepository(WindowsSqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _database = database;
    }

    public async Task AddAsync(DocumentUpdateTextComparison comparison, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO document_update_text_comparisons
                (id, candidate_id, compared_at_utc, status, baseline_edition_id,
                 baseline_original_file_id, baseline_text_file_id, baseline_text_sha256,
                 candidate_text_sha256, baseline_page_count, candidate_page_count,
                 candidate_extractor, segments_json, acquisition_uri, transport, diagnostic)
            VALUES
                ($id, $candidateId, $comparedAt, $status, $baselineEdition,
                 $baselineOriginal, $baselineTextFile, $baselineHash,
                 $candidateHash, $baselinePages, $candidatePages,
                 $extractor, $segments, $uri, $transport, $diagnostic);
            """;
        command.Parameters.AddWithValue("$id", comparison.Id.ToString("D"));
        command.Parameters.AddWithValue("$candidateId", comparison.CandidateId.ToString("D"));
        command.Parameters.AddWithValue("$comparedAt", comparison.ComparedAtUtc.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$status", (int)comparison.Status);
        command.Parameters.AddWithValue("$baselineEdition", comparison.BaselineEditionId?.ToString("D") ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$baselineOriginal", comparison.BaselineOriginalFileId?.ToString("D") ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$baselineTextFile", comparison.BaselineTextFileId?.ToString("D") ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$baselineHash", comparison.BaselineTextSha256 ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$candidateHash", comparison.CandidateTextSha256 ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$baselinePages", comparison.BaselinePageCount is null ? DBNull.Value : comparison.BaselinePageCount.Value);
        command.Parameters.AddWithValue("$candidatePages", comparison.CandidatePageCount is null ? DBNull.Value : comparison.CandidatePageCount.Value);
        command.Parameters.AddWithValue("$extractor", comparison.CandidateExtractor ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$segments", JsonSerializer.Serialize(comparison.Segments));
        command.Parameters.AddWithValue("$uri", comparison.AcquisitionUri?.AbsoluteUri ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$transport", comparison.Transport is null ? DBNull.Value : (object)(int)comparison.Transport.Value);
        command.Parameters.AddWithValue("$diagnostic", comparison.Diagnostic ?? (object)DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DocumentUpdateTextComparison>> GetByCandidateAsync(
        Guid candidateId, int pageSize = 50, int offset = 0, CancellationToken cancellationToken = default)
    {
        if (candidateId == Guid.Empty)
            throw new ArgumentException("Candidate identifier cannot be empty.", nameof(candidateId));
        if (pageSize is < 1 or > 200)
            throw new ArgumentOutOfRangeException(nameof(pageSize));
        if (offset < 0)
            throw new ArgumentOutOfRangeException(nameof(offset));

        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, compared_at_utc, status, baseline_edition_id, baseline_original_file_id,
                   baseline_text_file_id, baseline_text_sha256, candidate_text_sha256,
                   baseline_page_count, candidate_page_count, candidate_extractor, segments_json,
                   acquisition_uri, transport, diagnostic
            FROM document_update_text_comparisons
            WHERE candidate_id = $candidateId
            ORDER BY compared_at_utc DESC, id
            LIMIT $pageSize OFFSET $offset;
            """;
        command.Parameters.AddWithValue("$candidateId", candidateId.ToString("D"));
        command.Parameters.AddWithValue("$pageSize", pageSize);
        command.Parameters.AddWithValue("$offset", offset);

        var results = new List<DocumentUpdateTextComparison>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var segments = JsonSerializer.Deserialize<DocumentTextDiffSegment[]>(reader.GetString(11)) ?? [];
            results.Add(new DocumentUpdateTextComparison(
                candidateId,
                DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                (DocumentUpdateTextComparisonStatus)reader.GetInt32(2),
                ReadGuid(reader, 3),
                ReadGuid(reader, 4),
                ReadGuid(reader, 5),
                ReadString(reader, 6),
                ReadString(reader, 7),
                ReadInt(reader, 8),
                ReadInt(reader, 9),
                ReadString(reader, 10),
                segments,
                reader.IsDBNull(12) ? null : new Uri(reader.GetString(12), UriKind.Absolute),
                reader.IsDBNull(13) ? null : (DocumentAcquisitionTransport)reader.GetInt32(13),
                ReadString(reader, 14),
                Guid.Parse(reader.GetString(0))));
        }
        return results.AsReadOnly();
    }

    private static Guid? ReadGuid(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : Guid.Parse(reader.GetString(ordinal));

    private static int? ReadInt(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetInt32(ordinal);

    private static string? ReadString(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
}
