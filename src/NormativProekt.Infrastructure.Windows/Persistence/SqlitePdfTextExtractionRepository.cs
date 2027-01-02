using System.Text.Json;
using System.Globalization;
using Microsoft.Data.Sqlite;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Infrastructure.Windows.Persistence;

/// <summary>
/// Persists PDF text extraction provenance and, when present, its derived text file
/// metadata in one SQLite transaction.
/// </summary>
public sealed class SqlitePdfTextExtractionRepository
{
    private readonly WindowsSqliteDatabase _database;

    public SqlitePdfTextExtractionRepository(WindowsSqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _database = database;
    }

    public async Task SaveAsync(
        StoredDocumentFile originalFile,
        StoredDocumentFile? derivedFile,
        PdfTextExtractionResult result,
        DateTimeOffset extractedAtUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(originalFile);
        ArgumentNullException.ThrowIfNull(result);

        if (originalFile.Kind != StoredDocumentFileKind.Original)
            throw new ArgumentException("Extraction must refer to an original PDF file.", nameof(originalFile));
        if (derivedFile is not null &&
            (derivedFile.Kind != StoredDocumentFileKind.Derived ||
             derivedFile.EditionId != originalFile.EditionId ||
             result.Status != PdfTextExtractionStatus.Succeeded))
            throw new ArgumentException("The derived text file does not match the successful extraction.", nameof(derivedFile));
        if (result.Status == PdfTextExtractionStatus.Succeeded && derivedFile is null)
            throw new ArgumentException("Successful extraction must have a stored derived text file.", nameof(derivedFile));
        if (result.Status is PdfTextExtractionStatus.NoTextLayer or PdfTextExtractionStatus.Failed &&
            derivedFile is not null)
            throw new ArgumentException("Unsuccessful extraction results must not register a derived text file.", nameof(derivedFile));
        if (extractedAtUtc == default)
            throw new ArgumentOutOfRangeException(nameof(extractedAtUtc));

        await using var connection = await _database.OpenConnectionAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            await VerifyOriginalAsync(connection, transaction, originalFile, cancellationToken);
            if (derivedFile is not null)
                await InsertFileAsync(connection, transaction, derivedFile, cancellationToken);

            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO document_text_extractions
                    (id, edition_id, original_file_id, derived_file_id, status,
                     page_count, character_count, extractor, diagnostic,
                     extracted_at_utc, original_sha256, metadata_json, ocr_metadata_json)
                VALUES
                    ($id, $editionId, $originalId, $derivedId, $status,
                     $pageCount, $characterCount, $extractor, $diagnostic,
                     $extractedAt, $originalSha256, $metadataJson, $ocrMetadataJson);
                """;
            command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
            command.Parameters.AddWithValue("$editionId", originalFile.EditionId.ToString("D"));
            command.Parameters.AddWithValue("$originalId", originalFile.Id.ToString("D"));
            command.Parameters.AddWithValue("$derivedId", (object?)derivedFile?.Id.ToString("D") ?? DBNull.Value);
            command.Parameters.AddWithValue("$status", (int)result.Status);
            command.Parameters.AddWithValue("$pageCount", result.PageCount);
            command.Parameters.AddWithValue("$characterCount", result.CharacterCount);
            command.Parameters.AddWithValue("$extractor", result.Extractor);
            command.Parameters.AddWithValue("$diagnostic", (object?)result.Diagnostic ?? DBNull.Value);
            command.Parameters.AddWithValue("$extractedAt", extractedAtUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$originalSha256", originalFile.Sha256);
            command.Parameters.AddWithValue(
                "$metadataJson",
                (object?) (result.Metadata is null ? null : JsonSerializer.Serialize(result.Metadata)) ?? DBNull.Value);
            command.Parameters.AddWithValue(
                "$ocrMetadataJson",
                (object?)(result.OcrMetadata is null ? null : JsonSerializer.Serialize(result.OcrMetadata)) ?? DBNull.Value);
            await command.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private static async Task VerifyOriginalAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        StoredDocumentFile original,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT edition_id, kind, file_name, media_type, length, sha256
            FROM stored_document_files
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", original.Id.ToString("D"));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken) ||
            !string.Equals(reader.GetString(0), original.EditionId.ToString("D"), StringComparison.OrdinalIgnoreCase) ||
            reader.GetInt32(1) != (int)StoredDocumentFileKind.Original ||
            !string.Equals(reader.GetString(2), original.FileName, StringComparison.Ordinal) ||
            !string.Equals(reader.GetString(3), original.MediaType, StringComparison.Ordinal) ||
            reader.GetInt64(4) != original.Length ||
            !string.Equals(reader.GetString(5), original.Sha256, StringComparison.Ordinal))
            throw new InvalidOperationException("The original PDF metadata is not registered consistently in the document catalog.");
    }

    private static async Task InsertFileAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        StoredDocumentFile file,
        CancellationToken cancellationToken)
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
}
