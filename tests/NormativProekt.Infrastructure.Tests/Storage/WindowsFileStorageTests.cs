using System.Security.Cryptography;
using NormativProekt.Core.Contracts;
using NormativProekt.Infrastructure.Windows.Storage;
using NormativProekt.Infrastructure.Windows.Persistence;

namespace NormativProekt.Infrastructure.Tests.Storage;

[TestClass]
public sealed class WindowsFileStorageTests
{
    private string _rootDirectory = null!;
    private WindowsStoragePaths _paths = null!;

    [TestInitialize]
    public void Initialize()
    {
        _rootDirectory = Path.Combine(
            Path.GetTempPath(),
            "NormativProekt.Infrastructure.Tests",
            Guid.NewGuid().ToString("N"));

        _paths = new WindowsStoragePaths(_rootDirectory);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_rootDirectory))
        {
            Directory.Delete(_rootDirectory, recursive: true);
        }
    }

    [TestMethod]
    public void WindowsStoragePaths_ResolvesAllDirectoriesUnderConfiguredRoot()
    {
        Assert.AreEqual(Path.GetFullPath(_rootDirectory), _paths.RootDirectory);
        Assert.AreEqual(Path.Combine(_rootDirectory, "Database"), _paths.DatabaseDirectory);
        Assert.AreEqual(
            Path.Combine(_rootDirectory, "Database", "normativproekt.db"),
            _paths.DatabaseFilePath);
        Assert.AreEqual(
            Path.Combine(_rootDirectory, "Documents", "Originals"),
            _paths.OriginalsDirectory);
        Assert.AreEqual(
            Path.Combine(_rootDirectory, "Documents", "Derived"),
            _paths.DerivedDirectory);
        Assert.AreEqual(
            Path.Combine(_rootDirectory, "Documents", "Metadata"),
            _paths.MetadataDirectory);
        Assert.IsFalse(Directory.Exists(_rootDirectory));
    }

    [TestMethod]
    public async Task StoreOriginalAsync_PreservesBytesAndPersistsMetadata()
    {
        var storage = CreateStorage();
        var editionId = Guid.NewGuid();
        var bytes = new byte[] { 0, 1, 2, 3, 10, 13, 127, 128, 255 };
        await using var input = new MemoryStream(bytes);

        var stored = await storage.StoreOriginalAsync(
            editionId,
            "source document.pdf",
            "application/pdf",
            input);

        Assert.AreEqual(editionId, stored.EditionId);
        Assert.AreEqual(StoredDocumentFileKind.Original, stored.Kind);
        Assert.AreEqual("source document.pdf", stored.FileName);
        Assert.AreEqual("application/pdf", stored.MediaType);
        Assert.AreEqual((long)bytes.Length, stored.Length);
        Assert.AreEqual(
            Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            stored.Sha256);
        Assert.AreEqual(TimeSpan.Zero, stored.StoredAtUtc.Offset);
        Assert.IsTrue(input.CanRead, "The input stream remains owned by the caller.");

        var reloadedMetadata = await CreateStorage().GetMetadataAsync(stored.Id);
        Assert.AreEqual(stored, reloadedMetadata);
        Assert.IsTrue(await storage.VerifyIntegrityAsync(stored.Id));

        await using var opened = await storage.OpenReadAsync(stored.Id);
        using var output = new MemoryStream();
        await opened.CopyToAsync(output);
        CollectionAssert.AreEqual(bytes, output.ToArray());
    }

    [TestMethod]
    public async Task StoreOriginalAsync_RejectsSecondOriginalForSameEdition()
    {
        var storage = CreateStorage();
        var editionId = Guid.NewGuid();
        var originalBytes = new byte[] { 1, 2, 3 };

        var stored = await storage.StoreOriginalAsync(
            editionId,
            "first.pdf",
            "application/pdf",
            new MemoryStream(originalBytes));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await storage.StoreOriginalAsync(
                editionId,
                "second.pdf",
                "application/pdf",
                new MemoryStream([9, 8, 7])));

        await using var opened = await storage.OpenReadAsync(stored.Id);
        using var output = new MemoryStream();
        await opened.CopyToAsync(output);
        CollectionAssert.AreEqual(originalBytes, output.ToArray());
    }

    [TestMethod]
    public async Task StoreDerivedAsync_AllowsMultipleFilesForSameEdition()
    {
        var storage = CreateStorage();
        var editionId = Guid.NewGuid();

        var first = await storage.StoreDerivedAsync(
            editionId,
            "extracted.txt",
            "text/plain",
            new MemoryStream("first"u8.ToArray()));

        var second = await storage.StoreDerivedAsync(
            editionId,
            "converted.txt",
            "text/plain",
            new MemoryStream("second"u8.ToArray()));

        Assert.AreNotEqual(first.Id, second.Id);
        Assert.AreEqual(StoredDocumentFileKind.Derived, first.Kind);
        Assert.AreEqual(StoredDocumentFileKind.Derived, second.Kind);
        Assert.AreEqual(editionId, first.EditionId);
        Assert.AreEqual(editionId, second.EditionId);

        await using var firstStream = await storage.OpenReadAsync(first.Id);
        using var firstOutput = new MemoryStream();
        await firstStream.CopyToAsync(firstOutput);
        Assert.AreEqual("first", System.Text.Encoding.UTF8.GetString(firstOutput.ToArray()));

        await using var secondStream = await storage.OpenReadAsync(second.Id);
        using var secondOutput = new MemoryStream();
        await secondStream.CopyToAsync(secondOutput);
        Assert.AreEqual("second", System.Text.Encoding.UTF8.GetString(secondOutput.ToArray()));
    }

    [TestMethod]
    public async Task GetMetadataAsync_ReturnsNullForUnknownIdentifier()
    {
        var storage = CreateStorage();

        Assert.IsNull(await storage.GetMetadataAsync(Guid.NewGuid()));
        Assert.IsNull(await storage.GetMetadataAsync(Guid.Empty));
        Assert.IsFalse(await storage.VerifyIntegrityAsync(Guid.NewGuid()));
        Assert.IsFalse(await storage.VerifyIntegrityAsync(Guid.Empty));
        await Assert.ThrowsExactlyAsync<FileNotFoundException>(async () =>
            await storage.OpenReadAsync(Guid.NewGuid()));
    }

    [TestMethod]
    public async Task VerifyIntegrityAsync_ReturnsFalseWhenStoredBytesAreChanged()
    {
        var storage = CreateStorage();
        var editionId = Guid.NewGuid();
        var stored = await storage.StoreOriginalAsync(
            editionId,
            "original.pdf",
            "application/pdf",
            new MemoryStream([1, 2, 3, 4, 5]));

        var contentPath = Path.Combine(
            _paths.OriginalsDirectory,
            editionId.ToString("N"),
            $"{stored.Id:N}.bin");
        await File.WriteAllBytesAsync(contentPath, [1, 2, 3, 4, 6]);

        Assert.IsFalse(await storage.VerifyIntegrityAsync(stored.Id));
    }

    [TestMethod]
    public async Task StoreOriginalAsync_RejectsInvalidArgumentsBeforeCreatingFiles()
    {
        var storage = CreateStorage();

        await Assert.ThrowsExactlyAsync<ArgumentException>(async () =>
            await storage.StoreOriginalAsync(
                Guid.Empty,
                "document.pdf",
                "application/pdf",
                new MemoryStream()));

        await Assert.ThrowsExactlyAsync<ArgumentException>(async () =>
            await storage.StoreOriginalAsync(
                Guid.NewGuid(),
                "../document.pdf",
                "application/pdf",
                new MemoryStream()));

        await Assert.ThrowsExactlyAsync<ArgumentException>(async () =>
            await storage.StoreOriginalAsync(
                Guid.NewGuid(),
                "document.pdf",
                " ",
                new MemoryStream()));

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () =>
            await storage.StoreOriginalAsync(
                Guid.NewGuid(),
                "document.pdf",
                "application/pdf",
                null!));

        Assert.IsFalse(Directory.Exists(_rootDirectory));
    }

    [TestMethod]
    public async Task StoreOriginalAsync_RejectsUnreadableInputStream()
    {
        var storage = CreateStorage();
        using var stream = new MemoryStream([1, 2, 3]);
        stream.Dispose();

        await Assert.ThrowsExactlyAsync<ArgumentException>(async () =>
            await storage.StoreOriginalAsync(
                Guid.NewGuid(),
                "document.pdf",
                "application/pdf",
                stream));

        Assert.IsFalse(Directory.Exists(_rootDirectory));
    }

    [TestMethod]
    public async Task Reconciliation_FindsPayloadWithoutCatalogRowAndPreservesIt()
    {
        var database = new WindowsSqliteDatabase(_paths);
        await database.InitializeAsync();
        var storage = CreateStorage();
        var editionId = Guid.NewGuid();
        var bytes = new byte[] { 10, 20, 30, 40, 50 };
        var stored = await storage.StoreOriginalAsync(
            editionId,
            "orphan-original.pdf",
            "application/pdf",
            new MemoryStream(bytes));

        var reconciliation = new WindowsDocumentStorageReconciliation(_paths, database);
        var found = await reconciliation.FindUncatalogedFilesAsync();

        Assert.AreEqual(1, found.Count);
        Assert.AreEqual(stored.Id, found[0].Id);
        Assert.AreEqual(editionId, found[0].EditionId);
        Assert.AreEqual(StoredDocumentFileKind.Original, found[0].Kind);
        Assert.AreEqual((long)bytes.Length, found[0].ActualLength);
        Assert.AreEqual(
            Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            found[0].ActualSha256);
        Assert.AreEqual(stored, found[0].Metadata);
        Assert.IsTrue(await storage.VerifyIntegrityAsync(stored.Id));
    }

    [TestMethod]
    public async Task Reconciliation_FindsPayloadEvenWhenMetadataIndexIsMissing()
    {
        var database = new WindowsSqliteDatabase(_paths);
        await database.InitializeAsync();
        var editionId = Guid.NewGuid();
        var fileId = Guid.NewGuid();
        var bytes = new byte[] { 7, 8, 9 };
        var editionDirectory = Path.Combine(_paths.OriginalsDirectory, editionId.ToString("N"));
        Directory.CreateDirectory(editionDirectory);
        await File.WriteAllBytesAsync(
            Path.Combine(editionDirectory, $"{fileId:N}.bin"), bytes);

        var reconciliation = new WindowsDocumentStorageReconciliation(_paths, database);
        var found = await reconciliation.FindUncatalogedFilesAsync();

        Assert.AreEqual(1, found.Count);
        Assert.AreEqual(fileId, found[0].Id);
        Assert.AreEqual(editionId, found[0].EditionId);
        Assert.IsNull(found[0].Metadata);
        Assert.AreEqual((long)bytes.Length, found[0].ActualLength);
        Assert.AreEqual(
            Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            found[0].ActualSha256);
        CollectionAssert.AreEqual(bytes, await File.ReadAllBytesAsync(
            Path.Combine(editionDirectory, $"{fileId:N}.bin")));
    }


    [TestMethod]
    public async Task Reconciliation_ReportsUnexpectedPayloadPathsAndTemporaryArtifacts()
    {
        var database = new WindowsSqliteDatabase(_paths);
        await database.InitializeAsync();

        var unexpectedDirectory = Path.Combine(_paths.OriginalsDirectory, "not-an-edition");
        Directory.CreateDirectory(unexpectedDirectory);
        await File.WriteAllBytesAsync(
            Path.Combine(unexpectedDirectory, "not-a-guid.bin"), [1, 2, 3]);

        var editionId = Guid.NewGuid();
        var canonicalDirectory = Path.Combine(_paths.OriginalsDirectory, editionId.ToString("N"));
        Directory.CreateDirectory(canonicalDirectory);
        var temporaryPath = Path.Combine(canonicalDirectory, ".interrupted-write.tmp");
        await File.WriteAllBytesAsync(temporaryPath, [4, 5, 6]);

        var report = await new WindowsDocumentStorageReconciliation(_paths, database).InspectAsync();

        Assert.IsTrue(report.Issues.Any(issue =>
            issue.Kind == DocumentStorageIssueKind.UnexpectedPayloadPath &&
            issue.Path.EndsWith("not-a-guid.bin", StringComparison.Ordinal)));
        Assert.IsTrue(report.Issues.Any(issue =>
            issue.Kind == DocumentStorageIssueKind.TemporaryStorageArtifact &&
            issue.Path == temporaryPath));
        Assert.IsTrue(File.Exists(temporaryPath));
    }

    [TestMethod]
    public async Task Reconciliation_ReportsCorruptedMetadataAndMetadataWithoutPayload()
    {
        var database = new WindowsSqliteDatabase(_paths);
        await database.InitializeAsync();
        var storage = CreateStorage();
        var stored = await storage.StoreOriginalAsync(
            Guid.NewGuid(), "missing-payload.pdf", "application/pdf", new MemoryStream([1, 2, 3]));

        var payloadPath = Path.Combine(
            _paths.OriginalsDirectory,
            stored.EditionId.ToString("N"),
            $"{stored.Id:N}.bin");
        File.Delete(payloadPath);

        var corruptedMetadataId = Guid.NewGuid();
        Directory.CreateDirectory(_paths.MetadataDirectory);
        var corruptedMetadataPath = Path.Combine(
            _paths.MetadataDirectory, $"{corruptedMetadataId:N}.json");
        await File.WriteAllTextAsync(corruptedMetadataPath, "{ invalid json");

        var report = await new WindowsDocumentStorageReconciliation(_paths, database).InspectAsync();

        Assert.IsTrue(report.Issues.Any(issue =>
            issue.Kind == DocumentStorageIssueKind.MetadataWithoutPayload &&
            issue.FileId == stored.Id));
        Assert.IsTrue(report.Issues.Any(issue =>
            issue.Kind == DocumentStorageIssueKind.CorruptedMetadata &&
            issue.FileId == corruptedMetadataId));
        Assert.IsTrue(File.Exists(corruptedMetadataPath));
    }

    [TestMethod]
    public async Task Reconciliation_ReportsDuplicateMetadataIdentifiers()
    {
        var database = new WindowsSqliteDatabase(_paths);
        await database.InitializeAsync();
        var storage = CreateStorage();
        var stored = await storage.StoreOriginalAsync(
            Guid.NewGuid(), "duplicate-metadata.pdf", "application/pdf", new MemoryStream([6, 7, 8]));

        var originalMetadataPath = Path.Combine(_paths.MetadataDirectory, $"{stored.Id:N}.json");
        var duplicateMetadataPath = Path.Combine(
            _paths.MetadataDirectory, $"{Guid.NewGuid():N}.json");
        await File.Copy(originalMetadataPath, duplicateMetadataPath);

        var report = await new WindowsDocumentStorageReconciliation(_paths, database).InspectAsync();

        Assert.IsTrue(report.Issues.Any(issue =>
            issue.Kind == DocumentStorageIssueKind.DuplicateMetadata &&
            issue.FileId == stored.Id));
        Assert.IsTrue(File.Exists(originalMetadataPath));
        Assert.IsTrue(File.Exists(duplicateMetadataPath));
    }

    [TestMethod]
    public async Task Reconciliation_ReportsMismatchBetweenSqliteAndJsonMetadata()
    {
        var database = new WindowsSqliteDatabase(_paths);
        await database.InitializeAsync();
        var editionId = Guid.NewGuid();
        await SeedEditionAsync(database, editionId);
        var storage = CreateStorage();
        var stored = await storage.StoreOriginalAsync(
            editionId, "metadata-mismatch.pdf", "application/pdf", new MemoryStream([3, 5, 7]));
        await InsertCatalogedFileAsync(database, stored);

        await using (var connection = await database.OpenConnectionAsync())
        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                "UPDATE stored_document_files SET sha256 = $sha256 WHERE id = $id;";
            command.Parameters.AddWithValue("$sha256", new string('f', 64));
            command.Parameters.AddWithValue("$id", stored.Id.ToString("D"));
            await command.ExecuteNonQueryAsync();
        }

        var report = await new WindowsDocumentStorageReconciliation(_paths, database).InspectAsync();

        Assert.IsTrue(report.Issues.Any(issue =>
            issue.Kind == DocumentStorageIssueKind.CatalogMetadataMismatch &&
            issue.FileId == stored.Id));
    }

    [TestMethod]
    public async Task Reconciliation_ReportsIntegrityMismatchForCatalogedPayload()
    {
        var database = new WindowsSqliteDatabase(_paths);
        await database.InitializeAsync();
        var editionId = Guid.NewGuid();
        await SeedEditionAsync(database, editionId);
        var storage = CreateStorage();
        var stored = await storage.StoreOriginalAsync(
            editionId, "cataloged.pdf", "application/pdf", new MemoryStream([10, 20, 30]));
        await InsertCatalogedFileAsync(database, stored);

        var payloadPath = Path.Combine(
            _paths.OriginalsDirectory, editionId.ToString("N"), $"{stored.Id:N}.bin");
        await File.WriteAllBytesAsync(payloadPath, [10, 20, 31]);

        var report = await new WindowsDocumentStorageReconciliation(_paths, database).InspectAsync();

        Assert.IsTrue(report.Issues.Any(issue =>
            issue.Kind == DocumentStorageIssueKind.PayloadIntegrityMismatch &&
            issue.FileId == stored.Id));
        Assert.AreEqual(0, report.UncatalogedFiles.Count);
    }

    [TestMethod]
    public async Task Recovery_RegistersOnlyVerifiedOrphanForExistingEdition()
    {
        var database = new WindowsSqliteDatabase(_paths);
        await database.InitializeAsync();
        var editionId = Guid.NewGuid();
        await SeedEditionAsync(database, editionId);
        var storage = CreateStorage();
        var stored = await storage.StoreOriginalAsync(
            editionId, "recoverable.pdf", "application/pdf", new MemoryStream([1, 3, 5, 7]));

        var reconciliation = new WindowsDocumentStorageReconciliation(_paths, database);
        var candidate = (await reconciliation.FindUncatalogedFilesAsync()).Single();
        var recovery = new DocumentFileRecoveryService(
            storage, new SqliteDocumentFileRecoveryRepository(database));

        var result = await recovery.RecoverAsync(candidate);

        Assert.AreEqual(DocumentFileRecoveryStatus.Recovered, result.Status);
        Assert.AreEqual(stored.Id, result.FileId);
        Assert.IsTrue(await storage.VerifyIntegrityAsync(stored.Id));

        await using var connection = await database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM stored_document_files WHERE id = $id;";
        command.Parameters.AddWithValue("$id", stored.Id.ToString("D"));
        Assert.AreEqual(1L, Convert.ToInt64(await command.ExecuteScalarAsync()));
    }

    [TestMethod]
    public async Task Recovery_RejectsChangedBytesAndDoesNotRegisterFile()
    {
        var database = new WindowsSqliteDatabase(_paths);
        await database.InitializeAsync();
        var editionId = Guid.NewGuid();
        await SeedEditionAsync(database, editionId);
        var storage = CreateStorage();
        var stored = await storage.StoreOriginalAsync(
            editionId, "changed.pdf", "application/pdf", new MemoryStream([2, 4, 6]));

        var candidate = (await new WindowsDocumentStorageReconciliation(_paths, database)
            .FindUncatalogedFilesAsync()).Single();
        var payloadPath = Path.Combine(
            _paths.OriginalsDirectory, editionId.ToString("N"), $"{stored.Id:N}.bin");
        await File.WriteAllBytesAsync(payloadPath, [2, 4, 9]);

        var recovery = new DocumentFileRecoveryService(
            storage, new SqliteDocumentFileRecoveryRepository(database));
        var result = await recovery.RecoverAsync(candidate);

        Assert.AreEqual(DocumentFileRecoveryStatus.RequiresReview, result.Status);
        await using var connection = await database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM stored_document_files WHERE id = $id;";
        command.Parameters.AddWithValue("$id", stored.Id.ToString("D"));
        Assert.AreEqual(0L, Convert.ToInt64(await command.ExecuteScalarAsync()));
    }

    [TestMethod]
    public async Task Recovery_RefusesWhenEditionIsMissing()
    {
        var database = new WindowsSqliteDatabase(_paths);
        await database.InitializeAsync();
        var storage = CreateStorage();
        var stored = await storage.StoreOriginalAsync(
            Guid.NewGuid(), "orphan.pdf", "application/pdf", new MemoryStream([8, 6, 4]));
        var candidate = (await new WindowsDocumentStorageReconciliation(_paths, database)
            .FindUncatalogedFilesAsync()).Single();
        var recovery = new DocumentFileRecoveryService(
            storage, new SqliteDocumentFileRecoveryRepository(database));

        var result = await recovery.RecoverAsync(candidate);

        Assert.AreEqual(DocumentFileRecoveryStatus.EditionNotFound, result.Status);
        Assert.AreEqual(stored.Id, result.FileId);
    }

    [TestMethod]
    public async Task Recovery_RequiresManualReviewWhenMetadataIsMissing()
    {
        var database = new WindowsSqliteDatabase(_paths);
        await database.InitializeAsync();
        var editionId = Guid.NewGuid();
        var fileId = Guid.NewGuid();
        var directory = Path.Combine(_paths.OriginalsDirectory, editionId.ToString("N"));
        Directory.CreateDirectory(directory);
        await File.WriteAllBytesAsync(Path.Combine(directory, $"{fileId:N}.bin"), [4, 5, 6]);
        var candidate = (await new WindowsDocumentStorageReconciliation(_paths, database)
            .FindUncatalogedFilesAsync()).Single();
        var recovery = new DocumentFileRecoveryService(
            CreateStorage(), new SqliteDocumentFileRecoveryRepository(database));

        var result = await recovery.RecoverAsync(candidate);

        Assert.AreEqual(DocumentFileRecoveryStatus.RequiresReview, result.Status);
        Assert.AreEqual(fileId, result.FileId);
    }

    private static async Task InsertCatalogedFileAsync(
        WindowsSqliteDatabase database,
        StoredDocumentFile file)
    {
        await using var connection = await database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO stored_document_files
                (id, edition_id, kind, file_name, media_type, length, sha256, stored_at_utc)
            VALUES
                ($id, $editionId, $kind, $fileName, $mediaType, $length, $sha256, $storedAtUtc);
            """;
        command.Parameters.AddWithValue("$id", file.Id.ToString("D"));
        command.Parameters.AddWithValue("$editionId", file.EditionId.ToString("D"));
        command.Parameters.AddWithValue("$kind", (int)file.Kind);
        command.Parameters.AddWithValue("$fileName", file.FileName);
        command.Parameters.AddWithValue("$mediaType", file.MediaType);
        command.Parameters.AddWithValue("$length", file.Length);
        command.Parameters.AddWithValue("$sha256", file.Sha256);
        command.Parameters.AddWithValue("$storedAtUtc", file.StoredAtUtc.ToString("O"));
        await command.ExecuteNonQueryAsync();
    }

    private static async Task SeedEditionAsync(WindowsSqliteDatabase database, Guid editionId)
    {
        var documentId = Guid.NewGuid();
        await using var connection = await database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO normative_documents
                (id, designation, title, created_at_utc, updated_at_utc)
            VALUES ($documentId, 'TEST-1', 'Тестовый документ', $now, $now);
            INSERT INTO document_editions
                (id, document_id, edition_label, created_at_utc)
            VALUES ($editionId, $documentId, 'Тестовая редакция', $now);
            """;
        command.Parameters.AddWithValue("$documentId", documentId.ToString("D"));
        command.Parameters.AddWithValue("$editionId", editionId.ToString("D"));
        command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync();
    }

    private WindowsFileStorage CreateStorage() => new(_paths);
}
