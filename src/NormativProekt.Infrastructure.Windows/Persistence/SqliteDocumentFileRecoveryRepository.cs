using Microsoft.Data.Sqlite;
using NormativProekt.Core.Contracts;

namespace NormativProekt.Infrastructure.Windows.Persistence;

/// <summary>
/// Registers verified orphan file metadata without changing the physical archive.
/// </summary>
public sealed class SqliteDocumentFileRecoveryRepository : IDocumentFileRecoveryRepository
{
    private readonly WindowsSqliteDatabase _database;

    public SqliteDocumentFileRecoveryRepository(WindowsSqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _database = database;
    }

    public async Task<DocumentFileRecoveryRegistrationResult> RegisterAsync(
        StoredDocumentFile file,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            if (!await ExistsAsync(connection, transaction,
                    "SELECT EXISTS(SELECT 1 FROM document_editions WHERE id = $id);",
                    file.EditionId, cancellationToken))
            {
                await transaction.RollbackAsync(CancellationToken.None);
                return DocumentFileRecoveryRegistrationResult.EditionNotFound;
            }

            if (await ExistsAsync(connection, transaction,
                    "SELECT EXISTS(SELECT 1 FROM stored_document_files WHERE id = $id);",
                    file.Id, cancellationToken))
            {
                await transaction.RollbackAsync(CancellationToken.None);
                return DocumentFileRecoveryRegistrationResult.FileAlreadyRegistered;
            }

            if (file.Kind == StoredDocumentFileKind.Original &&
                await ExistsAsync(connection, transaction,
                    "SELECT EXISTS(SELECT 1 FROM stored_document_files WHERE edition_id = $id AND kind = $kind);",
                    file.EditionId, cancellationToken, ("$kind", (int)StoredDocumentFileKind.Original)))
            {
                await transaction.RollbackAsync(CancellationToken.None);
                return DocumentFileRecoveryRegistrationResult.OriginalAlreadyRegistered;
            }

            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO stored_document_files
                    (id, edition_id, kind, file_name, media_type, length, sha256, stored_at_utc)
                VALUES
                    ($id, $editionId, $kind, $fileName, $mediaType, $length, $sha256, $storedAt);
                """;
            command.Parameters.AddWithValue("$id", file.Id.ToString("D"));
            command.Parameters.AddWithValue("$editionId", file.EditionId.ToString("D"));
            command.Parameters.AddWithValue("$kind", (int)file.Kind);
            command.Parameters.AddWithValue("$fileName", file.FileName);
            command.Parameters.AddWithValue("$mediaType", file.MediaType);
            command.Parameters.AddWithValue("$length", file.Length);
            command.Parameters.AddWithValue("$sha256", file.Sha256);
            command.Parameters.AddWithValue("$storedAt", file.StoredAtUtc.ToString("O"));
            await command.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return DocumentFileRecoveryRegistrationResult.Registered;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private static async Task<bool> ExistsAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sql,
        Guid id,
        CancellationToken cancellationToken,
        (string Name, object Value)? extra = null)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        if (extra is { } parameter)
            command.Parameters.AddWithValue(parameter.Name, parameter.Value);
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken)) != 0;
    }
}
