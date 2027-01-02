using System.Globalization;
using Microsoft.Data.Sqlite;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Infrastructure.Windows.Persistence;

/// <summary>
/// Append-only SQLite storage for discovered publication candidates.
/// </summary>
public sealed class SqliteDocumentUpdateCandidateRepository : IDocumentUpdateCandidateRepository, IDocumentUpdateCandidateReviewRepository
{
    private readonly WindowsSqliteDatabase _database;

    public SqliteDocumentUpdateCandidateRepository(WindowsSqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _database = database;
    }

    public async Task<bool> AddAsync(
        DocumentUpdateCandidate candidate,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO document_update_candidates
                (id, source_code, locator, title, designation, detected_at_utc,
                 candidate_kind, suggested_document_id, known_edition_id)
            VALUES
                ($id, $sourceCode, $locator, $title, $designation, $detectedAt,
                 $kind, $suggestedDocumentId, $knownEditionId)
            ON CONFLICT(source_code, locator) DO NOTHING;
            """;
        command.Parameters.AddWithValue("$id", candidate.Id.ToString("D"));
        command.Parameters.AddWithValue("$sourceCode", candidate.Reference.SourceCode);
        command.Parameters.AddWithValue("$locator", candidate.Reference.Locator);
        command.Parameters.AddWithValue("$title", candidate.Title);
        command.Parameters.AddWithValue("$designation", (object?)candidate.Designation ?? DBNull.Value);
        command.Parameters.AddWithValue("$detectedAt", candidate.DetectedAtUtc.ToString("O"));
        command.Parameters.AddWithValue("$kind", (int)candidate.Kind);
        command.Parameters.AddWithValue("$suggestedDocumentId",
            candidate.SuggestedDocumentId is { } documentId ? documentId.ToString("D") : DBNull.Value);
        command.Parameters.AddWithValue("$knownEditionId",
            candidate.KnownEditionId is { } editionId ? editionId.ToString("D") : DBNull.Value);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    public async Task<DocumentUpdateCandidate?> GetByIdAsync(
        Guid candidateId,
        CancellationToken cancellationToken = default)
    {
        if (candidateId == Guid.Empty)
            throw new ArgumentException("Candidate ID cannot be empty.", nameof(candidateId));

        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT c.id, c.source_code, c.locator, c.title, c.designation, c.detected_at_utc,
                   CASE WHEN r.edition_id IS NULL THEN c.candidate_kind ELSE 4 END,
                   CASE WHEN r.edition_id IS NULL THEN c.suggested_document_id ELSE NULL END,
                   r.edition_id
            FROM document_update_candidates c
            LEFT JOIN document_update_candidate_reviews r ON r.candidate_id = c.id
            WHERE c.id = $id;
            """;
        command.Parameters.AddWithValue("$id", candidateId.ToString("D"));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        return new DocumentUpdateCandidate(
            new RegulatoryDocumentReference(reader.GetString(1), reader.GetString(2)),
            reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4),
            DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
            (DocumentUpdateCandidateKind)reader.GetInt32(6),
            reader.IsDBNull(7) ? null : Guid.Parse(reader.GetString(7)),
            reader.IsDBNull(8) ? null : Guid.Parse(reader.GetString(8)),
            Guid.Parse(reader.GetString(0)));
    }

    public async Task<bool> ConfirmKnownEditionAsync(
        Guid candidateId,
        Guid editionId,
        DateTimeOffset confirmedAtUtc,
        CancellationToken cancellationToken = default)
    {
        if (candidateId == Guid.Empty) throw new ArgumentException("Candidate ID cannot be empty.", nameof(candidateId));
        if (editionId == Guid.Empty) throw new ArgumentException("Edition ID cannot be empty.", nameof(editionId));
        if (confirmedAtUtc == default) throw new ArgumentOutOfRangeException(nameof(confirmedAtUtc));

        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            INSERT INTO document_update_candidate_reviews (candidate_id, edition_id, confirmed_at_utc)
            SELECT c.id, $editionId, $confirmedAt
            FROM document_update_candidates c
            WHERE c.id = $candidateId
              AND NOT EXISTS (
                  SELECT 1 FROM document_update_candidate_reviews r WHERE r.candidate_id = c.id
              );
            """;
        command.Parameters.AddWithValue("$candidateId", candidateId.ToString("D"));
        command.Parameters.AddWithValue("$editionId", editionId.ToString("D"));
        command.Parameters.AddWithValue("$confirmedAt", confirmedAtUtc.ToUniversalTime().ToString("O"));
        var inserted = await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return inserted == 1;
    }

    public async Task<IReadOnlyList<DocumentUpdateCandidate>> GetPendingAsync(
        int pageSize = 50,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        if (pageSize is < 1 or > 200)
            throw new ArgumentOutOfRangeException(nameof(pageSize));
        if (offset < 0)
            throw new ArgumentOutOfRangeException(nameof(offset));

        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, source_code, locator, title, designation, detected_at_utc,
                   candidate_kind, suggested_document_id, known_edition_id
            FROM document_update_candidates
            WHERE review_status = 1
              AND NOT EXISTS (SELECT 1 FROM document_update_candidate_reviews r WHERE r.candidate_id = document_update_candidates.id)
            ORDER BY detected_at_utc, id
            LIMIT $pageSize OFFSET $offset;
            """;
        command.Parameters.AddWithValue("$pageSize", pageSize);
        command.Parameters.AddWithValue("$offset", offset);

        var candidates = new List<DocumentUpdateCandidate>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            candidates.Add(new DocumentUpdateCandidate(
                new RegulatoryDocumentReference(reader.GetString(1), reader.GetString(2)),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                (DocumentUpdateCandidateKind)reader.GetInt32(6),
                reader.IsDBNull(7) ? null : Guid.Parse(reader.GetString(7)),
                reader.IsDBNull(8) ? null : Guid.Parse(reader.GetString(8)),
                Guid.Parse(reader.GetString(0))));
        }

        return candidates.AsReadOnly();
    }
}
