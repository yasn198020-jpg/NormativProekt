using System.Globalization;
using Microsoft.Data.Sqlite;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Infrastructure.Windows.Persistence;

public sealed class SqliteDocumentCandidateInspectionRepository : IDocumentCandidateInspectionRepository
{
    private readonly WindowsSqliteDatabase _database;
    public SqliteDocumentCandidateInspectionRepository(WindowsSqliteDatabase database) => _database = database;
    public async Task AddAsync(DocumentCandidateInspection item, CancellationToken cancellationToken = default)
    {
        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO document_candidate_inspections(id,candidate_id,artifact_id,inspected_at_utc,note)
            VALUES($id,$candidate,$artifact,$at,$note);
            """;
        command.Parameters.AddWithValue("$id", item.Id.ToString("D"));
        command.Parameters.AddWithValue("$candidate", item.CandidateId.ToString("D"));
        command.Parameters.AddWithValue("$artifact", item.ArtifactId.ToString("D"));
        command.Parameters.AddWithValue("$at", item.InspectedAtUtc.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$note", (object?)item.Note ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
    public async Task<IReadOnlyList<DocumentCandidateInspection>> GetByCandidateAsync(Guid candidateId, int pageSize = 50, int offset = 0, CancellationToken cancellationToken = default)
    {
        if(candidateId==Guid.Empty) throw new ArgumentException("Candidate identifier cannot be empty.",nameof(candidateId));
        if(pageSize is <1 or >200) throw new ArgumentOutOfRangeException(nameof(pageSize));
        if(offset<0) throw new ArgumentOutOfRangeException(nameof(offset));
        await using var connection=await _database.OpenConnectionAsync(cancellationToken);
        await using var command=connection.CreateCommand();
        command.CommandText="SELECT id,artifact_id,inspected_at_utc,note FROM document_candidate_inspections WHERE candidate_id=$candidate ORDER BY inspected_at_utc DESC,id LIMIT $limit OFFSET $offset;";
        command.Parameters.AddWithValue("$candidate",candidateId.ToString("D"));
        command.Parameters.AddWithValue("$limit",pageSize); command.Parameters.AddWithValue("$offset",offset);
        var items=new List<DocumentCandidateInspection>();
        await using var reader=await command.ExecuteReaderAsync(cancellationToken);
        while(await reader.ReadAsync(cancellationToken))
            items.Add(new DocumentCandidateInspection(candidateId,Guid.Parse(reader.GetString(1)),
                DateTimeOffset.Parse(reader.GetString(2),CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind),
                reader.IsDBNull(3)?null:reader.GetString(3),Guid.Parse(reader.GetString(0))));
        return items.AsReadOnly();
    }
}
