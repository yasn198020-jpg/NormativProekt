using System.Globalization;
using Microsoft.Data.Sqlite;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Infrastructure.Windows.Persistence;

/// <summary>Append-only SQLite metadata catalog for downloaded candidate PDF versions.</summary>
public sealed class SqliteDocumentCandidateArtifactRepository : IDocumentCandidateArtifactRepository
{
    private readonly WindowsSqliteDatabase _database;
    public SqliteDocumentCandidateArtifactRepository(WindowsSqliteDatabase database) =>
        _database = database ?? throw new ArgumentNullException(nameof(database));

    public async Task AddAsync(DocumentCandidateArtifact artifact, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(artifact);
        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO document_candidate_artifacts
                (id, candidate_id, created_at_utc, original_file_name, media_type, length,
                 sha256, source_uri, transport)
            VALUES ($id, $candidate, $created, $name, $media, $length, $sha, $uri, $transport);
            """;
        command.Parameters.AddWithValue("$id", artifact.Id.ToString("D"));
        command.Parameters.AddWithValue("$candidate", artifact.CandidateId.ToString("D"));
        command.Parameters.AddWithValue("$created", artifact.CreatedAtUtc.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$name", artifact.OriginalFileName);
        command.Parameters.AddWithValue("$media", artifact.MediaType);
        command.Parameters.AddWithValue("$length", artifact.Length);
        command.Parameters.AddWithValue("$sha", artifact.Sha256);
        command.Parameters.AddWithValue("$uri", artifact.SourceUri.AbsoluteUri);
        command.Parameters.AddWithValue("$transport", (int)artifact.Transport);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DocumentCandidateArtifact>> GetByCandidateAsync(
        Guid candidateId, int pageSize = 50, int offset = 0, CancellationToken cancellationToken = default)
    {
        if (candidateId == Guid.Empty) throw new ArgumentException("Candidate identifier cannot be empty.", nameof(candidateId));
        if (pageSize is < 1 or > 200) throw new ArgumentOutOfRangeException(nameof(pageSize));
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, created_at_utc, original_file_name, media_type, length, sha256, source_uri, transport
            FROM document_candidate_artifacts
            WHERE candidate_id = $candidate
            ORDER BY created_at_utc DESC, id
            LIMIT $limit OFFSET $offset;
            """;
        command.Parameters.AddWithValue("$candidate", candidateId.ToString("D"));
        command.Parameters.AddWithValue("$limit", pageSize);
        command.Parameters.AddWithValue("$offset", offset);
        var items = new List<DocumentCandidateArtifact>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            items.Add(ReadArtifact(candidateId, reader));
        return items.AsReadOnly();
    }

    public async Task<DocumentCandidateArtifact?> GetByIdAsync(Guid artifactId, CancellationToken cancellationToken = default)
    {
        if (artifactId == Guid.Empty) throw new ArgumentException("Artifact identifier cannot be empty.", nameof(artifactId));
        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT candidate_id, id, created_at_utc, original_file_name, media_type, length, sha256, source_uri, transport
            FROM document_candidate_artifacts WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", artifactId.ToString("D"));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? ReadArtifact(Guid.Parse(reader.GetString(0)), reader, idColumn: 1)
            : null;
    }

    private static DocumentCandidateArtifact ReadArtifact(Guid candidateId, SqliteDataReader reader, int idColumn = 0) =>
        new(candidateId,
            DateTimeOffset.Parse(reader.GetString(idColumn + 1), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
            reader.GetString(idColumn + 2), reader.GetString(idColumn + 3), reader.GetInt64(idColumn + 4),
            reader.GetString(idColumn + 5), new Uri(reader.GetString(idColumn + 6), UriKind.Absolute),
            (DocumentAcquisitionTransport)reader.GetInt32(idColumn + 7), Guid.Parse(reader.GetString(idColumn)));
}
