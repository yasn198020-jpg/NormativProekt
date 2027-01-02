using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;
using NormativProekt.Infrastructure.Windows.Documents;
using NormativProekt.Infrastructure.Windows.Persistence;
using NormativProekt.Infrastructure.Windows.Storage;

namespace NormativProekt.Infrastructure.Tests.Persistence;

[TestClass]
public sealed class DocumentArchiveServiceTests
{
    private string _rootDirectory = null!;
    private WindowsStoragePaths _paths = null!;
    private WindowsSqliteDatabase _database = null!;

    [TestInitialize]
    public async Task Initialize()
    {
        _rootDirectory = Path.Combine(Path.GetTempPath(), "NormativProekt.Infrastructure.Tests", Guid.NewGuid().ToString("N"));
        _paths = new WindowsStoragePaths(_rootDirectory);
        _database = new WindowsSqliteDatabase(_paths);
        await _database.InitializeAsync();
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_rootDirectory))
            Directory.Delete(_rootDirectory, recursive: true);
    }

    [TestMethod]
    public async Task StoreOriginalAsync_PreservesFileAndCommitsCatalogProvenance()
    {
        var storage = new WindowsFileStorage(_paths);
        var service = new DocumentArchiveService(storage, new SqliteDocumentAcquisitionRepository(_database));
        var document = new NormativeDocument("СП TEST", "Тестовый документ");
        var edition = new DocumentEdition(document.Id, "Редакция для теста", publishedOn: new DateOnly(2026, 12, 1));
        var sourceInfo = new RegulatoryDocumentSourceInfo(
            "ru-pravo-publication", "Официальный интернет-портал правовой информации", DocumentSourceType.Official);
        var reference = new RegulatoryDocumentReference(sourceInfo.Code, "3500202701010001");
        var bytes = "%PDF-1.7 test original"u8.ToArray();
        using var content = new MemoryStream(bytes);
        var download = new RegulatoryDocumentDownload(
            content, "3500202701010001.pdf", "application/pdf", bytes.Length,
            new Uri("http://publication.pravo.gov.ru/File/Pdf?eoNumber=3500202701010001"),
            DocumentAcquisitionTransport.Http);

        var stored = await service.StoreOriginalAsync(document, edition, sourceInfo, reference, download, DateTimeOffset.UtcNow);
        Assert.AreEqual(StoredDocumentFileKind.Original, stored.Kind);
        Assert.AreEqual((long)bytes.Length, stored.Length);
        Assert.AreEqual(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant(), stored.Sha256);

        await using (var connection = await _database.OpenConnectionAsync())
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT d.designation, e.edition_label, s.locator, s.source_type,
                       s.verification_status, s.acquisition_uri, s.transport,
                       s.content_sha256, s.source_code, f.file_name, f.media_type, f.length, f.sha256
                FROM normative_documents d
                JOIN document_editions e ON e.document_id = d.id
                JOIN document_sources s ON s.edition_id = e.id
                JOIN stored_document_files f ON f.edition_id = e.id
                WHERE d.id = $documentId AND e.id = $editionId;
                """;
            command.Parameters.AddWithValue("$documentId", document.Id.ToString("D"));
            command.Parameters.AddWithValue("$editionId", edition.Id.ToString("D"));
            await using var reader = await command.ExecuteReaderAsync();
            Assert.IsTrue(await reader.ReadAsync());
            Assert.AreEqual(document.Designation, reader.GetString(0));
            Assert.AreEqual(edition.EditionLabel, reader.GetString(1));
            Assert.AreEqual(reference.Locator, reader.GetString(2));
            Assert.AreEqual((int)DocumentSourceType.Official, reader.GetInt32(3));
            Assert.AreEqual((int)SourceVerificationStatus.PendingReview, reader.GetInt32(4));
            Assert.AreEqual(download.SourceUri!.AbsoluteUri, reader.GetString(5));
            Assert.AreEqual((int)DocumentAcquisitionTransport.Http, reader.GetInt32(6));
            Assert.AreEqual(stored.Sha256, reader.GetString(7));
            Assert.AreEqual(reference.SourceCode, reader.GetString(8));
            Assert.AreEqual(stored.FileName, reader.GetString(9));
            Assert.AreEqual(stored.MediaType, reader.GetString(10));
            Assert.AreEqual(stored.Length, reader.GetInt64(11));
            Assert.AreEqual(stored.Sha256, reader.GetString(12));
        }

        Assert.AreEqual(stored, await new WindowsFileStorage(_paths).GetMetadataAsync(stored.Id));
        await using var original = await storage.OpenReadAsync(stored.Id);
        using var output = new MemoryStream();
        await original.CopyToAsync(output);
        CollectionAssert.AreEqual(bytes, output.ToArray());
    }

    [TestMethod]
    public async Task StoreOriginalAsync_CatalogFailureExposesPreservedFileForReconciliation()
    {
        var document = new NormativeDocument("СП DUP", "Документ с конфликтом редакции");
        var edition = new DocumentEdition(document.Id, id: Guid.NewGuid());
        await using (var connection = await _database.OpenConnectionAsync())
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO normative_documents
                    (id, designation, title, created_at_utc, updated_at_utc)
                VALUES ($documentId, $designation, $title, $now, $now);
                INSERT INTO document_editions (id, document_id, created_at_utc)
                VALUES ($editionId, $documentId, $now);
                """;
            var now = DateTimeOffset.UtcNow.ToString("O");
            command.Parameters.AddWithValue("$documentId", document.Id.ToString("D"));
            command.Parameters.AddWithValue("$designation", document.Designation);
            command.Parameters.AddWithValue("$title", document.Title);
            command.Parameters.AddWithValue("$editionId", edition.Id.ToString("D"));
            command.Parameters.AddWithValue("$now", now);
            await command.ExecuteNonQueryAsync();
        }

        var storage = new WindowsFileStorage(_paths);
        var service = new DocumentArchiveService(storage, new SqliteDocumentAcquisitionRepository(_database));
        var sourceInfo = new RegulatoryDocumentSourceInfo("test-source", "Test source", DocumentSourceType.UserProvided);
        var bytes = new byte[] { 1, 2, 3, 4 };
        using var content = new MemoryStream(bytes);
        var download = new RegulatoryDocumentDownload(content, "original.bin", "application/octet-stream", bytes.Length);

        var exception = await Assert.ThrowsExactlyAsync<DocumentArchivePersistenceException>(
            async () => await service.StoreOriginalAsync(
                document, edition, sourceInfo, new RegulatoryDocumentReference(sourceInfo.Code, "test-locator"),
                download, DateTimeOffset.UtcNow));

        Assert.AreEqual((long)bytes.Length, exception.StoredFile.Length);
        Assert.AreEqual(exception.StoredFile, await storage.GetMetadataAsync(exception.StoredFile.Id));
        await using var file = await storage.OpenReadAsync(exception.StoredFile.Id);
        using var output = new MemoryStream();
        await file.CopyToAsync(output);
        CollectionAssert.AreEqual(bytes, output.ToArray());

        await using var verifyConnection = await _database.OpenConnectionAsync();
        await using var verifyCommand = verifyConnection.CreateCommand();
        verifyCommand.CommandText = "SELECT COUNT(*) FROM stored_document_files WHERE id = $fileId;";
        verifyCommand.Parameters.AddWithValue("$fileId", exception.StoredFile.Id.ToString("D"));
        Assert.AreEqual(0, Convert.ToInt32(await verifyCommand.ExecuteScalarAsync()));
    }

    [TestMethod]
    public async Task CatalogSearchAsync_ReturnsEditionProvenanceAndOriginalFileMetadata()
    {
        var document = new NormativeDocument("СП CATALOG", "Каталоговый документ для поиска");
        var edition = new DocumentEdition(
            document.Id, "Редакция каталога", publishedOn: new DateOnly(2026, 11, 15));
        var sourceInfo = new RegulatoryDocumentSourceInfo(
            "catalog-test", "Тестовый официальный источник", DocumentSourceType.Official);
        var reference = new RegulatoryDocumentReference(sourceInfo.Code, "registry-item-42");
        var bytes = "%PDF-1.7 catalog test"u8.ToArray();
        using var content = new MemoryStream(bytes);
        var download = new RegulatoryDocumentDownload(
            content,
            "catalog-original.pdf",
            "application/pdf",
            bytes.Length,
            new Uri("https://example.test/documents/42.pdf"),
            DocumentAcquisitionTransport.Https);

        var storage = new WindowsFileStorage(_paths);
        var archive = new DocumentArchiveService(
            storage, new SqliteDocumentAcquisitionRepository(_database));
        var stored = await archive.StoreOriginalAsync(
            document, edition, sourceInfo, reference, download, DateTimeOffset.UtcNow);

        var catalog = new SqliteDocumentCatalogRepository(_database);
        var results = await catalog.SearchAsync("каталоговый");

        Assert.AreEqual(1, results.Count);
        var result = results[0];
        Assert.AreEqual(document.Id, result.Document.Id);
        Assert.AreEqual(document.Designation, result.Document.Designation);
        Assert.AreEqual(edition.Id, result.Edition.Id);
        Assert.AreEqual(edition.EditionLabel, result.Edition.EditionLabel);
        Assert.AreEqual(1, result.Sources.Count);
        Assert.AreEqual(reference.Locator, result.Sources[0].Locator);
        Assert.AreEqual(reference.SourceCode, result.Sources[0].SourceCode);
        Assert.AreEqual(SourceVerificationStatus.PendingReview, result.Sources[0].VerificationStatus);
        Assert.AreEqual(DocumentAcquisitionTransport.Https, result.Sources[0].Transport);
        Assert.IsNotNull(result.OriginalFile);
        var originalFile = result.OriginalFile!;
        Assert.AreEqual(stored.Id, originalFile.Id);
        Assert.AreEqual(stored.Sha256, originalFile.Sha256);

        Assert.AreEqual(0, (await catalog.SearchAsync("нет такого документа")).Count);
    }
}
