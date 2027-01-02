using System.Text.Json;
using System.Globalization;
using System.Text;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;
using NormativProekt.Infrastructure.Windows.Documents;
using NormativProekt.Infrastructure.Windows.Persistence;
using NormativProekt.Infrastructure.Windows.Storage;

namespace NormativProekt.Infrastructure.Tests.Persistence;

[TestClass]
public sealed class PdfTextExtractionArchiveServiceTests
{
    private string _rootDirectory = null!;
    private WindowsStoragePaths _paths = null!;
    private WindowsSqliteDatabase _database = null!;
    private WindowsFileStorage _storage = null!;
    private Guid _editionId;

    [TestInitialize]
    public async Task Initialize()
    {
        _rootDirectory = Path.Combine(Path.GetTempPath(), "NormativProekt.Infrastructure.Tests", Guid.NewGuid().ToString("N"));
        _paths = new WindowsStoragePaths(_rootDirectory);
        _database = new WindowsSqliteDatabase(_paths);
        await _database.InitializeAsync();
        _storage = new WindowsFileStorage(_paths);
        _editionId = Guid.NewGuid();
        await SeedEditionAsync();
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_rootDirectory))
            Directory.Delete(_rootDirectory, recursive: true);
    }

    [TestMethod]
    public async Task ExtractAndStoreAsync_PersistsDerivedTextAndLinksExactOriginal()
    {
        var originalBytes = CreatePdf("Parking requirements", "Minimum number of spaces");
        var original = await StoreAndRegisterOriginalAsync(originalBytes);
        var service = CreateService();

        var result = await service.ExtractAndStoreAsync(original.Id);

        Assert.AreEqual(original, result.OriginalFile);
        Assert.AreEqual(PdfTextExtractionStatus.Succeeded, result.Extraction.Status);
        Assert.IsNotNull(result.DerivedFile);
        Assert.AreEqual(StoredDocumentFileKind.Derived, result.DerivedFile.Kind);
        Assert.AreEqual(_editionId, result.DerivedFile.EditionId);
        Assert.IsTrue(await _storage.VerifyIntegrityAsync(result.DerivedFile.Id));
        Assert.IsTrue(await _storage.VerifyIntegrityAsync(original.Id));

        await using var textStream = await _storage.OpenReadAsync(result.DerivedFile.Id);
        using var reader = new StreamReader(textStream, Encoding.UTF8);
        var storedText = await reader.ReadToEndAsync();
        Assert.AreEqual(result.Extraction.Text, storedText);

        await using var connection = await _database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT x.edition_id, x.original_file_id, x.derived_file_id, x.status,
                   x.page_count, x.character_count, x.extractor, x.original_sha256,
                   x.metadata_json, f.kind, f.media_type
            FROM document_text_extractions x
            JOIN stored_document_files f ON f.id = x.derived_file_id
            WHERE x.original_file_id = $originalId;
            """;
        command.Parameters.AddWithValue("$originalId", original.Id.ToString("D"));
        await using var dbReader = await command.ExecuteReaderAsync();
        Assert.IsTrue(await dbReader.ReadAsync());
        Assert.AreEqual(_editionId.ToString("D"), dbReader.GetString(0));
        Assert.AreEqual(original.Id.ToString("D"), dbReader.GetString(1));
        Assert.AreEqual(result.DerivedFile.Id.ToString("D"), dbReader.GetString(2));
        Assert.AreEqual(1, dbReader.GetInt32(3));
        Assert.AreEqual(2, dbReader.GetInt32(4));
        Assert.AreEqual(result.Extraction.CharacterCount, dbReader.GetInt32(5));
        Assert.AreEqual(result.Extraction.Extractor, dbReader.GetString(6));
        Assert.AreEqual(original.Sha256, dbReader.GetString(7));
        Assert.IsFalse(dbReader.IsDBNull(8), "PDF metadata must be persisted with the extraction record.");
        using (var metadataDocument = JsonDocument.Parse(dbReader.GetString(8)))
        {
            Assert.AreEqual("Archive test document", metadataDocument.RootElement.GetProperty("Title").GetString());
            Assert.AreEqual("Archive test author", metadataDocument.RootElement.GetProperty("Author").GetString());
            Assert.AreEqual(1.4d, metadataDocument.RootElement.GetProperty("PdfVersion").GetDouble());
            Assert.IsFalse(metadataDocument.RootElement.GetProperty("IsEncrypted").GetBoolean());
        }
        Assert.AreEqual((int)StoredDocumentFileKind.Derived, dbReader.GetInt32(9));
        Assert.AreEqual("text/plain; charset=utf-8", dbReader.GetString(10));
    }

    [TestMethod]
    public async Task ExtractAndStoreAsync_PersistsOcrEngineAndPageConfidenceMetadata()
    {
        var original = await StoreAndRegisterOriginalAsync(CreatePdf("OCR archive metadata"));
        var extraction = new PdfTextExtractionResult(
            PdfTextExtractionStatus.Succeeded,
            new[] { "Распознанный текст нормативного документа" },
            "PdfPig; Tesseract OCR 5.5.0",
            metadata: null,
            ocrMetadata: new PdfOcrMetadata(
                "Tesseract OCR",
                "5.5.0",
                "rus",
                300,
                new[] { new PdfOcrPageMetadata(0, 92.4f, null) }));
        var service = new PdfTextExtractionArchiveService(
            _storage,
            new FixedPdfTextExtractor(extraction),
            new SqlitePdfTextExtractionRepository(_database));

        var result = await service.ExtractAndStoreAsync(original.Id);

        Assert.IsNotNull(result.DerivedFile);
        await using var connection = await _database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT ocr_metadata_json
            FROM document_text_extractions
            WHERE original_file_id = $originalId;
            """;
        command.Parameters.AddWithValue("$originalId", original.Id.ToString("D"));
        var json = (string?)await command.ExecuteScalarAsync();
        Assert.IsNotNull(json);
        using var metadata = JsonDocument.Parse(json);
        Assert.AreEqual("Tesseract OCR", metadata.RootElement.GetProperty("Engine").GetString());
        Assert.AreEqual("rus", metadata.RootElement.GetProperty("Languages").GetString());
        Assert.AreEqual(300, metadata.RootElement.GetProperty("Dpi").GetInt32());
        var page = metadata.RootElement.GetProperty("Pages")[0];
        Assert.AreEqual(0, page.GetProperty("PageIndex").GetInt32());
        Assert.AreEqual(92.4f, page.GetProperty("MeanConfidence").GetSingle());
    }

    [TestMethod]
    public async Task ExtractAndStoreAsync_WhenCatalogCommitFails_PreservesDerivedFileForReconciliation()
    {
        var original = await StoreAndRegisterOriginalAsync(CreatePdf("Persisted payload before catalog commit"));
        await using (var connection = await _database.OpenConnectionAsync())
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "DELETE FROM stored_document_files WHERE id = $id;";
            command.Parameters.AddWithValue("$id", original.Id.ToString("D"));
            Assert.AreEqual(1, await command.ExecuteNonQueryAsync());
        }

        PdfTextExtractionArchivePersistenceException? captured = null;
        try
        {
            await CreateService().ExtractAndStoreAsync(original.Id);
            Assert.Fail("Expected catalog persistence to fail after the derived file was stored.");
        }
        catch (PdfTextExtractionArchivePersistenceException exception)
        {
            captured = exception;
        }

        Assert.IsNotNull(captured);
        Assert.AreEqual(original.Id, captured.OriginalFile.Id);
        Assert.AreEqual(PdfTextExtractionStatus.Succeeded, captured.Extraction.Status);
        Assert.AreEqual(StoredDocumentFileKind.Derived, captured.DerivedFile.Kind);
        Assert.IsTrue(await _storage.VerifyIntegrityAsync(captured.DerivedFile.Id));
        Assert.IsNotNull(await _storage.GetMetadataAsync(captured.DerivedFile.Id));

        await using var verifyConnection = await _database.OpenConnectionAsync();
        await using var verifyCommand = verifyConnection.CreateCommand();
        verifyCommand.CommandText = """
            SELECT COUNT(*)
            FROM document_text_extractions
            WHERE original_file_id = $originalId;
            """;
        verifyCommand.Parameters.AddWithValue("$originalId", original.Id.ToString("D"));
        Assert.AreEqual(0L, (long)(await verifyCommand.ExecuteScalarAsync())!);

        // Simulate resolving the catalog inconsistency, then retry using the exact
        // preserved extraction result instead of parsing or rewriting either file.
        await using (var restoreConnection = await _database.OpenConnectionAsync())
        await using (var restoreCommand = restoreConnection.CreateCommand())
        {
            restoreCommand.CommandText = """
                INSERT INTO stored_document_files
                    (id, edition_id, kind, file_name, media_type, length, sha256, stored_at_utc)
                VALUES
                    ($id, $editionId, $kind, $fileName, $mediaType, $length, $sha256, $storedAt);
                """;
            restoreCommand.Parameters.AddWithValue("$id", original.Id.ToString("D"));
            restoreCommand.Parameters.AddWithValue("$editionId", original.EditionId.ToString("D"));
            restoreCommand.Parameters.AddWithValue("$kind", (int)original.Kind);
            restoreCommand.Parameters.AddWithValue("$fileName", original.FileName);
            restoreCommand.Parameters.AddWithValue("$mediaType", original.MediaType);
            restoreCommand.Parameters.AddWithValue("$length", original.Length);
            restoreCommand.Parameters.AddWithValue("$sha256", original.Sha256);
            restoreCommand.Parameters.AddWithValue("$storedAt", original.StoredAtUtc.ToString("O", CultureInfo.InvariantCulture));
            Assert.AreEqual(1, await restoreCommand.ExecuteNonQueryAsync());
        }

        var recovered = await CreateService().RecoverPersistenceFailureAsync(captured!);
        Assert.AreEqual(original.Id, recovered.OriginalFile.Id);
        Assert.AreEqual(captured!.DerivedFile.Id, recovered.DerivedFile!.Id);
        Assert.AreEqual(captured.ExtractedAtUtc, recovered.ExtractedAtUtc);
        Assert.IsTrue(await _storage.VerifyIntegrityAsync(original.Id));
        Assert.IsTrue(await _storage.VerifyIntegrityAsync(recovered.DerivedFile.Id));

        await using var recoveredConnection = await _database.OpenConnectionAsync();
        await using var recoveredCommand = recoveredConnection.CreateCommand();
        recoveredCommand.CommandText = """
            SELECT COUNT(*)
            FROM document_text_extractions
            WHERE original_file_id = $originalId AND derived_file_id = $derivedId;
            """;
        recoveredCommand.Parameters.AddWithValue("$originalId", original.Id.ToString("D"));
        recoveredCommand.Parameters.AddWithValue("$derivedId", recovered.DerivedFile.Id.ToString("D"));
        Assert.AreEqual(1L, (long)(await recoveredCommand.ExecuteScalarAsync())!);
    }

    [TestMethod]
    public async Task RecoverPersistenceFailureAsync_WhenDerivedBytesChanged_RejectsRecovery()
    {
        var original = await StoreAndRegisterOriginalAsync(CreatePdf("Recovery integrity guard"));
        await using (var connection = await _database.OpenConnectionAsync())
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "DELETE FROM stored_document_files WHERE id = $id;";
            command.Parameters.AddWithValue("$id", original.Id.ToString("D"));
            Assert.AreEqual(1, await command.ExecuteNonQueryAsync());
        }

        PdfTextExtractionArchivePersistenceException? failure = null;
        try
        {
            await CreateService().ExtractAndStoreAsync(original.Id);
            Assert.Fail("Expected catalog persistence to fail.");
        }
        catch (PdfTextExtractionArchivePersistenceException exception)
        {
            failure = exception;
        }

        Assert.IsNotNull(failure);
        var derivedPath = Path.Combine(
            _paths.DerivedDirectory,
            failure!.DerivedFile.EditionId.ToString("N"),
            $"{failure.DerivedFile.Id:N}.bin");
        await File.WriteAllBytesAsync(derivedPath, Encoding.UTF8.GetBytes("tampered text"));

        var rejected = false;
        try
        {
            await CreateService().RecoverPersistenceFailureAsync(failure);
        }
        catch (InvalidDataException)
        {
            rejected = true;
        }

        Assert.IsTrue(rejected, "Recovery must reject a derived file whose bytes changed.");
        await using var verifyConnection = await _database.OpenConnectionAsync();
        await using var verifyCommand = verifyConnection.CreateCommand();
        verifyCommand.CommandText = """
            SELECT COUNT(*)
            FROM document_text_extractions
            WHERE original_file_id = $originalId;
            """;
        verifyCommand.Parameters.AddWithValue("$originalId", original.Id.ToString("D"));
        Assert.AreEqual(0L, (long)(await verifyCommand.ExecuteScalarAsync())!);
    }

    [TestMethod]
    public async Task ExtractAndStoreAsync_ReprocessingAppendsNewDerivedFilesAndHistory()
    {
        var original = await StoreAndRegisterOriginalAsync(CreatePdf("Repeated extraction"));
        var service = CreateService();

        var first = await service.ExtractAndStoreAsync(original.Id);
        var second = await service.ExtractAndStoreAsync(original.Id);

        Assert.AreEqual(PdfTextExtractionStatus.Succeeded, first.Extraction.Status);
        Assert.AreEqual(PdfTextExtractionStatus.Succeeded, second.Extraction.Status);
        Assert.IsNotNull(first.DerivedFile);
        Assert.IsNotNull(second.DerivedFile);
        Assert.AreNotEqual(first.DerivedFile.Id, second.DerivedFile.Id);
        Assert.AreEqual(original.Id, first.OriginalFile.Id);
        Assert.AreEqual(original.Id, second.OriginalFile.Id);
        Assert.IsTrue(await _storage.VerifyIntegrityAsync(original.Id));
        Assert.IsTrue(await _storage.VerifyIntegrityAsync(first.DerivedFile.Id));
        Assert.IsTrue(await _storage.VerifyIntegrityAsync(second.DerivedFile.Id));

        await using var connection = await _database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*), COUNT(DISTINCT derived_file_id)
            FROM document_text_extractions
            WHERE original_file_id = $originalId AND status = 1;
            """;
        command.Parameters.AddWithValue("$originalId", original.Id.ToString("D"));
        await using var reader = await command.ExecuteReaderAsync();
        Assert.IsTrue(await reader.ReadAsync());
        Assert.AreEqual(2, reader.GetInt32(0));
        Assert.AreEqual(2, reader.GetInt32(1));
    }

    [TestMethod]
    public async Task ExtractAndStoreAsync_RecordsNoTextLayerWithoutCreatingDerivedFile()
    {
        var original = await StoreAndRegisterOriginalAsync(CreatePdf(string.Empty));
        var result = await CreateService().ExtractAndStoreAsync(original.Id);

        Assert.AreEqual(PdfTextExtractionStatus.NoTextLayer, result.Extraction.Status);
        Assert.IsNull(result.DerivedFile);
        Assert.IsTrue(await _storage.VerifyIntegrityAsync(original.Id));

        await using var connection = await _database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT status, derived_file_id, page_count, character_count, original_sha256
            FROM document_text_extractions
            WHERE original_file_id = $originalId;
            """;
        command.Parameters.AddWithValue("$originalId", original.Id.ToString("D"));
        await using var reader = await command.ExecuteReaderAsync();
        Assert.IsTrue(await reader.ReadAsync());
        Assert.AreEqual(2, reader.GetInt32(0));
        Assert.IsTrue(reader.IsDBNull(1));
        Assert.AreEqual(1, reader.GetInt32(2));
        Assert.AreEqual(0, reader.GetInt32(3));
        Assert.AreEqual(original.Sha256, reader.GetString(4));
    }

    [TestMethod]
    public async Task ExtractAndStoreAsync_RecordsMalformedPdfFailureWithoutDerivedFile()
    {
        var original = await StoreAndRegisterOriginalAsync(Encoding.ASCII.GetBytes("not a PDF"));
        var result = await CreateService().ExtractAndStoreAsync(original.Id);

        Assert.AreEqual(PdfTextExtractionStatus.Failed, result.Extraction.Status);
        Assert.IsNull(result.DerivedFile);
        Assert.IsTrue(await _storage.VerifyIntegrityAsync(original.Id));

        await using var connection = await _database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT status, derived_file_id, page_count, character_count, diagnostic
            FROM document_text_extractions
            WHERE original_file_id = $originalId;
            """;
        command.Parameters.AddWithValue("$originalId", original.Id.ToString("D"));
        await using var reader = await command.ExecuteReaderAsync();
        Assert.IsTrue(await reader.ReadAsync());
        Assert.AreEqual(3, reader.GetInt32(0));
        Assert.IsTrue(reader.IsDBNull(1));
        Assert.AreEqual(0, reader.GetInt32(2));
        Assert.AreEqual(0, reader.GetInt32(3));
        Assert.IsFalse(reader.IsDBNull(4));
        Assert.IsFalse(string.IsNullOrWhiteSpace(reader.GetString(4)));
    }

    [TestMethod]
    public async Task ExtractAndStoreAsync_WhenOriginalIntegrityFails_DoesNotInvokeExtractorOrRecordAttempt()
    {
        var original = await StoreAndRegisterOriginalAsync(CreatePdf("Original integrity check"));
        var originalPath = Path.Combine(
            _paths.OriginalsDirectory,
            original.EditionId.ToString("N"),
            $"{original.Id:N}.bin");
        await File.WriteAllBytesAsync(originalPath, Encoding.ASCII.GetBytes("tampered"));

        var extractor = new UnexpectedPdfTextExtractor();
        var service = new PdfTextExtractionArchiveService(
            _storage,
            extractor,
            new SqlitePdfTextExtractionRepository(_database));

        var rejected = false;
        try
        {
            await service.ExtractAndStoreAsync(original.Id);
        }
        catch (InvalidDataException)
        {
            rejected = true;
        }

        Assert.IsTrue(rejected, "A modified original must be rejected before extraction.");
        Assert.IsFalse(extractor.WasInvoked);

        await using var connection = await _database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*)
            FROM document_text_extractions
            WHERE original_file_id = $originalId;
            """;
        command.Parameters.AddWithValue("$originalId", original.Id.ToString("D"));
        Assert.AreEqual(0L, (long)(await command.ExecuteScalarAsync())!);
    }

    [TestMethod]
    public async Task ExtractAndStoreAsync_WhenExtractionIsCanceled_DoesNotRecordFailedAttempt()
    {
        var original = await StoreAndRegisterOriginalAsync(CreatePdf("Canceled extraction"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var service = new PdfTextExtractionArchiveService(
            _storage,
            new CanceledPdfTextExtractor(),
            new SqlitePdfTextExtractionRepository(_database));

        var canceled = false;
        try
        {
            await service.ExtractAndStoreAsync(original.Id, cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            canceled = true;
        }

        Assert.IsTrue(canceled, "Cancellation must be propagated to the caller.");
        Assert.IsTrue(await _storage.VerifyIntegrityAsync(original.Id));

        await using var connection = await _database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*)
            FROM document_text_extractions
            WHERE original_file_id = $originalId;
            """;
        command.Parameters.AddWithValue("$originalId", original.Id.ToString("D"));
        Assert.AreEqual(0L, (long)(await command.ExecuteScalarAsync())!);
    }

    private PdfTextExtractionArchiveService CreateService() =>
        new(_storage, new PdfPigTextExtractor(), new SqlitePdfTextExtractionRepository(_database));

    private async Task<StoredDocumentFile> StoreAndRegisterOriginalAsync(byte[] bytes)
    {
        var stored = await _storage.StoreOriginalAsync(
            _editionId, "source.pdf", "application/pdf", new MemoryStream(bytes));
        await using var connection = await _database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO stored_document_files
                (id, edition_id, kind, file_name, media_type, length, sha256, stored_at_utc)
            VALUES
                ($id, $editionId, $kind, $fileName, $mediaType, $length, $sha256, $storedAt);
            """;
        command.Parameters.AddWithValue("$id", stored.Id.ToString("D"));
        command.Parameters.AddWithValue("$editionId", stored.EditionId.ToString("D"));
        command.Parameters.AddWithValue("$kind", (int)stored.Kind);
        command.Parameters.AddWithValue("$fileName", stored.FileName);
        command.Parameters.AddWithValue("$mediaType", stored.MediaType);
        command.Parameters.AddWithValue("$length", stored.Length);
        command.Parameters.AddWithValue("$sha256", stored.Sha256);
        command.Parameters.AddWithValue("$storedAt", stored.StoredAtUtc.ToString("O", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync();
        return stored;
    }

    private async Task SeedEditionAsync()
    {
        var documentId = Guid.NewGuid();
        await using var connection = await _database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO normative_documents
                (id, designation, title, created_at_utc, updated_at_utc)
            VALUES ($documentId, 'СП TEST', 'Тестовый документ', $now, $now);
            INSERT INTO document_editions (id, document_id, edition_label, created_at_utc)
            VALUES ($editionId, $documentId, 'Тестовая редакция', $now);
            """;
        command.Parameters.AddWithValue("$documentId", documentId.ToString("D"));
        command.Parameters.AddWithValue("$editionId", _editionId.ToString("D"));
        command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync();
    }

    private sealed class FixedPdfTextExtractor(PdfTextExtractionResult result) : IPdfTextExtractor
    {
        public Task<PdfTextExtractionResult> ExtractAsync(Stream pdfContent, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(result);
        }
    }

    private sealed class UnexpectedPdfTextExtractor : IPdfTextExtractor
    {
        public bool WasInvoked { get; private set; }

        public Task<PdfTextExtractionResult> ExtractAsync(Stream pdfContent, CancellationToken cancellationToken)
        {
            WasInvoked = true;
            throw new InvalidOperationException("The extractor must not be invoked for a modified original.");
        }
    }

    private sealed class CanceledPdfTextExtractor : IPdfTextExtractor
    {
        public Task<PdfTextExtractionResult> ExtractAsync(Stream pdfContent, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidOperationException("The test expects a canceled token.");
        }
    }

    private static byte[] CreatePdf(params string[] pageTexts)
    {
        var objects = new List<(int Id, string Body)> { (1, "<< /Type /Catalog /Pages 2 0 R >>") };
        var pageIds = Enumerable.Range(0, pageTexts.Length).Select(i => 3 + i).ToArray();
        var contentIds = Enumerable.Range(0, pageTexts.Length).Select(i => 3 + pageTexts.Length + i).ToArray();
        var fontId = 3 + (2 * pageTexts.Length);
        objects.Add((2, $"<< /Type /Pages /Kids [{string.Join(" ", pageIds.Select(id => $"{id} 0 R"))}] /Count {pageTexts.Length} >>"));
        for (var i = 0; i < pageTexts.Length; i++)
        {
            objects.Add((pageIds[i], $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 {fontId} 0 R >> >> /Contents {contentIds[i]} 0 R >>"));
            var escaped = pageTexts[i].Replace("\\", "\\\\", StringComparison.Ordinal).Replace("(", "\\(", StringComparison.Ordinal).Replace(")", "\\)", StringComparison.Ordinal);
            var commands = string.IsNullOrEmpty(escaped) ? string.Empty : $"BT /F1 12 Tf 72 720 Td ({escaped}) Tj ET";
            objects.Add((contentIds[i], $"<< /Length {Encoding.ASCII.GetByteCount(commands)} >>\nstream\n{commands}\nendstream"));
        }
        objects.Add((fontId, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"));
        var infoId = fontId + 1;
        objects.Add((infoId, "<< /Title (Archive test document) /Author (Archive test author) /Subject (PDF metadata persistence) /Keywords (archive; metadata) /Creator (NormativProekt tests) /Producer (PdfPig fixture) /CreationDate (D:20250102030405Z) /ModDate (D:20250103040506Z) >>"));
        using var output = new MemoryStream();
        WriteAscii(output, "%PDF-1.4\n");
        var offsets = new long[infoId + 1];
        foreach (var item in objects.OrderBy(item => item.Id))
        {
            offsets[item.Id] = output.Position;
            WriteAscii(output, $"{item.Id.ToString(CultureInfo.InvariantCulture)} 0 obj\n{item.Body}\nendobj\n");
        }
        var xrefOffset = output.Position;
        WriteAscii(output, $"xref\n0 {infoId + 1}\n0000000000 65535 f \n");
        for (var id = 1; id <= infoId; id++)
            WriteAscii(output, $"{offsets[id].ToString("D10", CultureInfo.InvariantCulture)} 00000 n \n");
        WriteAscii(output, $"trailer\n<< /Size {infoId + 1} /Root 1 0 R /Info {infoId} 0 R >>\nstartxref\n{xrefOffset.ToString(CultureInfo.InvariantCulture)}\n%%EOF");
        return output.ToArray();
    }

    private static void WriteAscii(Stream stream, string value)
    {
        var bytes = Encoding.ASCII.GetBytes(value);
        stream.Write(bytes, 0, bytes.Length);
    }
}
