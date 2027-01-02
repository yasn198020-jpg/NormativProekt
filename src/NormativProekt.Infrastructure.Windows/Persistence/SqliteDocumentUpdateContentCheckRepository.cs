using System.Globalization;
using Microsoft.Data.Sqlite;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Infrastructure.Windows.Persistence;

/// <summary>Append-only persistence for downloaded-content comparison attempts.</summary>
public sealed class SqliteDocumentUpdateContentCheckRepository : IDocumentUpdateContentCheckRepository
{
    private readonly WindowsSqliteDatabase _database;
    public SqliteDocumentUpdateContentCheckRepository(WindowsSqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _database = database;
    }

    public async Task AddAsync(DocumentUpdateContentCheck check, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(check);
        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO document_update_content_checks
                (id, candidate_id, checked_at_utc, status, candidate_length, candidate_sha256,
                 baseline_edition_id, baseline_file_id, baseline_length, baseline_sha256,
                 acquisition_uri, transport, diagnostic)
            VALUES
                ($id, $candidateId, $checkedAt, $status, $candidateLength, $candidateSha,
                 $baselineEdition, $baselineFile, $baselineLength, $baselineSha,
                 $uri, $transport, $diagnostic);
            """;
        command.Parameters.AddWithValue("$id", check.Id.ToString("D"));
        command.Parameters.AddWithValue("$candidateId", check.CandidateId.ToString("D"));
        command.Parameters.AddWithValue("$checkedAt", check.CheckedAtUtc.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$status", (int)check.Status);
        command.Parameters.AddWithValue("$candidateLength", (object?)check.CandidateLength ?? DBNull.Value);
        command.Parameters.AddWithValue("$candidateSha", (object?)check.CandidateSha256 ?? DBNull.Value);
        command.Parameters.AddWithValue("$baselineEdition", check.BaselineEditionId?.ToString("D") ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$baselineFile", check.BaselineFileId?.ToString("D") ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$baselineLength", (object?)check.BaselineLength ?? DBNull.Value);
        command.Parameters.AddWithValue("$baselineSha", (object?)check.BaselineSha256 ?? DBNull.Value);
        command.Parameters.AddWithValue("$uri", check.AcquisitionUri?.AbsoluteUri ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$transport", check.Transport is null ? DBNull.Value : (object)(int)check.Transport.Value);
        command.Parameters.AddWithValue("$diagnostic", check.Diagnostic ?? (object)DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DocumentUpdateContentCheck>> GetByCandidateAsync(
        Guid candidateId, int pageSize = 50, int offset = 0, CancellationToken cancellationToken = default)
    {
        if (candidateId == Guid.Empty) throw new ArgumentException("Candidate identifier cannot be empty.", nameof(candidateId));
        if (pageSize is < 1 or > 200) throw new ArgumentOutOfRangeException(nameof(pageSize));
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));

        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, checked_at_utc, status, candidate_length, candidate_sha256,
                   baseline_edition_id, baseline_file_id, baseline_length, baseline_sha256,
                   acquisition_uri, transport, diagnostic
            FROM document_update_content_checks
            WHERE candidate_id = $candidateId
            ORDER BY checked_at_utc DESC, id
            LIMIT $pageSize OFFSET $offset;
            """;
        command.Parameters.AddWithValue("$candidateId", candidateId.ToString("D"));
        command.Parameters.AddWithValue("$pageSize", pageSize);
        command.Parameters.AddWithValue("$offset", offset);
        var results = new List<DocumentUpdateContentCheck>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new DocumentUpdateContentCheck(
                candidateId,
                DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                (DocumentUpdateContentCheckStatus)reader.GetInt32(2),
                reader.IsDBNull(3) ? null : reader.GetInt64(3),
                ReadString(reader, 4),
                reader.IsDBNull(5) ? null : Guid.Parse(reader.GetString(5)),
                reader.IsDBNull(6) ? null : Guid.Parse(reader.GetString(6)),
                reader.IsDBNull(7) ? null : reader.GetInt64(7),
                ReadString(reader, 8),
                reader.IsDBNull(9) ? null : new Uri(reader.GetString(9), UriKind.Absolute),
                reader.IsDBNull(10) ? null : (DocumentAcquisitionTransport)reader.GetInt32(10),
                ReadString(reader, 11),
                Guid.Parse(reader.GetString(0))));
        }
        return results.AsReadOnly();
    }

    private static string? ReadString(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
}
