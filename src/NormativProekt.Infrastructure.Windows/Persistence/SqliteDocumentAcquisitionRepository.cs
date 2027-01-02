using System.Globalization;
using Microsoft.Data.Sqlite;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Infrastructure.Windows.Persistence;

public sealed class SqliteDocumentAcquisitionRepository : IDocumentAcquisitionRepository
{
    private readonly WindowsSqliteDatabase _database;

    public SqliteDocumentAcquisitionRepository(WindowsSqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _database = database;
    }

    public async Task SaveAcquiredEditionAsync(
        NormativeDocument document,
        DocumentEdition edition,
        DocumentSource source,
        StoredDocumentFile originalFile,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(edition);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(originalFile);

        if (edition.DocumentId != document.Id)
            throw new ArgumentException("The edition does not belong to the supplied document.", nameof(edition));
        if (source.EditionId != edition.Id || originalFile.EditionId != edition.Id)
            throw new ArgumentException("The source and original file must belong to the supplied edition.");
        if (originalFile.Kind != StoredDocumentFileKind.Original)
            throw new ArgumentException("Only an original file can be registered as the acquired source.", nameof(originalFile));
        if (!string.Equals(source.ContentSha256, originalFile.Sha256, StringComparison.Ordinal))
            throw new ArgumentException("The source checksum must match the exact stored original bytes.", nameof(source));

        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            await EnsureDocumentAsync(connection, transaction, document, cancellationToken);
            await InsertEditionAsync(connection, transaction, edition, cancellationToken);
            await InsertSourceAsync(connection, transaction, source, cancellationToken);
            await InsertFileAsync(connection, transaction, originalFile, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private static async Task EnsureDocumentAsync(
        SqliteConnection connection, SqliteTransaction transaction,
        NormativeDocument document, CancellationToken cancellationToken)
    {
        await using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO normative_documents
                    (id, designation, title, created_at_utc, updated_at_utc)
                VALUES ($id, $designation, $title, $now, $now)
                ON CONFLICT(id) DO NOTHING;
                """;
            insert.Parameters.AddWithValue("$id", document.Id.ToString("D"));
            insert.Parameters.AddWithValue("$designation", document.Designation);
            insert.Parameters.AddWithValue("$title", document.Title);
            insert.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        bool matches;
        await using (var verify = connection.CreateCommand())
        {
            verify.Transaction = transaction;
            verify.CommandText = "SELECT designation, title FROM normative_documents WHERE id = $id;";
            verify.Parameters.AddWithValue("$id", document.Id.ToString("D"));
            await using var reader = await verify.ExecuteReaderAsync(cancellationToken);
            matches = await reader.ReadAsync(cancellationToken) &&
                string.Equals(reader.GetString(0), document.Designation, StringComparison.Ordinal) &&
                string.Equals(reader.GetString(1), document.Title, StringComparison.Ordinal);
        }

        if (!matches)
            throw new InvalidOperationException("The document identifier already exists with different immutable identity data.");
    }

    private static async Task InsertEditionAsync(
        SqliteConnection connection, SqliteTransaction transaction,
        DocumentEdition edition, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO document_editions
                (id, document_id, edition_label, adopted_on, published_on,
                 effective_from, ceased_on, created_at_utc)
            VALUES
                ($id, $documentId, $label, $adopted, $published,
                 $effective, $ceased, $created);
            """;
        command.Parameters.AddWithValue("$id", edition.Id.ToString("D"));
        command.Parameters.AddWithValue("$documentId", edition.DocumentId.ToString("D"));
        command.Parameters.AddWithValue("$label", (object?)edition.EditionLabel ?? DBNull.Value);
        command.Parameters.AddWithValue("$adopted", DateString(edition.AdoptedOn));
        command.Parameters.AddWithValue("$published", DateString(edition.PublishedOn));
        command.Parameters.AddWithValue("$effective", DateString(edition.EffectiveFrom));
        command.Parameters.AddWithValue("$ceased", DateString(edition.CeasedOn));
        command.Parameters.AddWithValue("$created", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task InsertSourceAsync(
        SqliteConnection connection, SqliteTransaction transaction,
        DocumentSource source, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO document_sources
                (id, edition_id, locator, source_type, retrieved_at_utc,
                 content_sha256, verification_status, acquisition_uri, transport, source_code)
            VALUES
                ($id, $editionId, $locator, $sourceType, $retrievedAt,
                 $sha256, $verification, $uri, $transport, $sourceCode);
            """;
        command.Parameters.AddWithValue("$id", source.Id.ToString("D"));
        command.Parameters.AddWithValue("$editionId", source.EditionId.ToString("D"));
        command.Parameters.AddWithValue("$locator", source.Locator);
        command.Parameters.AddWithValue("$sourceType", (int)source.SourceType);
        command.Parameters.AddWithValue("$retrievedAt", source.RetrievedAtUtc.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$sha256", (object?)source.ContentSha256 ?? DBNull.Value);
        command.Parameters.AddWithValue("$verification", (int)source.VerificationStatus);
        command.Parameters.AddWithValue("$uri", (object?)source.AcquisitionUri?.AbsoluteUri ?? DBNull.Value);
        command.Parameters.AddWithValue("$transport", source.Transport is null ? DBNull.Value : (object)(int)source.Transport.Value);
        command.Parameters.AddWithValue("$sourceCode", (object?)source.SourceCode ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task InsertFileAsync(
        SqliteConnection connection, SqliteTransaction transaction,
        StoredDocumentFile file, CancellationToken cancellationToken)
    {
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
        command.Parameters.AddWithValue("$storedAt", file.StoredAtUtc.ToString("O", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static object DateString(DateOnly? value) =>
        (object?)value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? DBNull.Value;
}
