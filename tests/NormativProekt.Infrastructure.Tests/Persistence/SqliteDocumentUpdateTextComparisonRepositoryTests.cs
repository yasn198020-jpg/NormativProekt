using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;
using NormativProekt.Infrastructure.Windows.Persistence;
using NormativProekt.Infrastructure.Windows.Storage;

namespace NormativProekt.Infrastructure.Tests.Persistence;

[TestClass]
public sealed class SqliteDocumentUpdateTextComparisonRepositoryTests
{
    private string _root = null!;
    private WindowsSqliteDatabase _database = null!;

    [TestInitialize]
    public async Task Initialize()
    {
        _root = Path.Combine(Path.GetTempPath(), "NormativProekt.TextComparisons", Guid.NewGuid().ToString("N"));
        _database = new WindowsSqliteDatabase(new WindowsStoragePaths(_root));
        await _database.InitializeAsync();
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [TestMethod]
    public async Task AddAndRead_PreservesAppendOnlyComparisonHistory()
    {
        var candidates = new SqliteDocumentUpdateCandidateRepository(_database);
        var candidate = new DocumentUpdateCandidate(new RegulatoryDocumentReference("test-source", "item-1"),
            "Publication", "СП TEST", DateTimeOffset.UtcNow, DocumentUpdateCandidateKind.NewDocument);
        Assert.IsTrue(await candidates.AddAsync(candidate));

        var repository = new SqliteDocumentUpdateTextComparisonRepository(_database);
        var first = new DocumentUpdateTextComparison(candidate.Id, DateTimeOffset.UtcNow,
            DocumentUpdateTextComparisonStatus.BaselineUnavailable,
            diagnostic: "No confirmed edition relationship.");
        var second = new DocumentUpdateTextComparison(candidate.Id, DateTimeOffset.UtcNow.AddSeconds(1),
            DocumentUpdateTextComparisonStatus.DownloadFailed,
            acquisitionUri: new Uri("http://example.test/file.pdf"),
            transport: DocumentAcquisitionTransport.Http,
            diagnostic: "Manual verification required.");

        await repository.AddAsync(first);
        await repository.AddAsync(second);

        var history = await repository.GetByCandidateAsync(candidate.Id);
        Assert.AreEqual(2, history.Count);
        Assert.AreEqual(second.Id, history[0].Id);
        Assert.AreEqual(first.Id, history[1].Id);
        Assert.AreEqual(DocumentAcquisitionTransport.Http, history[0].Transport);
        Assert.IsTrue(history[0].RequiresManualVerification);
        Assert.AreEqual("http://example.test/file.pdf", history[0].AcquisitionUri!.AbsoluteUri);
        Assert.AreEqual(second.Diagnostic, history[0].Diagnostic);
    }

    [TestMethod]
    public async Task AddAndRead_ComparedResultRoundTripsChangedFragments()
    {
        var candidate = new DocumentUpdateCandidate(new RegulatoryDocumentReference("test-source", "item-diff"),
            "Publication", "СП TEST", DateTimeOffset.UtcNow, DocumentUpdateCandidateKind.NewDocument);
        Assert.IsTrue(await new SqliteDocumentUpdateCandidateRepository(_database).AddAsync(candidate));

        var documentId = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        var originalId = Guid.NewGuid();
        var textFileId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow.ToString("O");
        await using (var connection = await _database.OpenConnectionAsync())
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO normative_documents (id, designation, title, created_at_utc, updated_at_utc)
                VALUES ($documentId, 'СП TEST', 'Test document', $now, $now);
                INSERT INTO document_editions (id, document_id, created_at_utc)
                VALUES ($editionId, $documentId, $now);
                INSERT INTO stored_document_files
                    (id, edition_id, kind, file_name, media_type, length, sha256, stored_at_utc)
                VALUES
                    ($originalId, $editionId, 1, 'original.pdf', 'application/pdf', 1, $originalHash, $now),
                    ($textFileId, $editionId, 2, 'original.txt', 'text/plain', 1, $textHash, $now);
                """;
            command.Parameters.AddWithValue("$documentId", documentId.ToString("D"));
            command.Parameters.AddWithValue("$editionId", editionId.ToString("D"));
            command.Parameters.AddWithValue("$originalId", originalId.ToString("D"));
            command.Parameters.AddWithValue("$textFileId", textFileId.ToString("D"));
            command.Parameters.AddWithValue("$originalHash", new string('a', 64));
            command.Parameters.AddWithValue("$textHash", new string('b', 64));
            command.Parameters.AddWithValue("$now", now);
            await command.ExecuteNonQueryAsync();
        }

        var segment = new DocumentTextDiffSegment(DocumentTextDiffKind.Changed, 12, 12, "old requirement", "new requirement");
        var comparison = new DocumentUpdateTextComparison(candidate.Id, DateTimeOffset.UtcNow,
            DocumentUpdateTextComparisonStatus.Compared, editionId, originalId, textFileId,
            new string('c', 64), new string('d', 64), 8, 8, "test-extractor", [segment]);
        var repository = new SqliteDocumentUpdateTextComparisonRepository(_database);
        await repository.AddAsync(comparison);

        var stored = (await repository.GetByCandidateAsync(candidate.Id)).Single();
        Assert.AreEqual(comparison.Id, stored.Id);
        Assert.AreEqual(DocumentUpdateTextComparisonStatus.Compared, stored.Status);
        Assert.AreEqual(1, stored.Segments.Count);
        Assert.AreEqual(DocumentTextDiffKind.Changed, stored.Segments[0].Kind);
        Assert.AreEqual(12, stored.Segments[0].OriginalStartLine);
        Assert.AreEqual("old requirement", stored.Segments[0].OriginalText);
        Assert.AreEqual("new requirement", stored.Segments[0].CurrentText);
    }

    [TestMethod]
    public async Task InitializeAsync_CreatesVersionEightTextComparisonTable()
    {
        await using var connection = await _database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
              (SELECT COUNT(*) FROM schema_migrations WHERE version = 8),
              (SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'document_update_text_comparisons');
            """;
        await using var reader = await command.ExecuteReaderAsync();
        Assert.IsTrue(await reader.ReadAsync());
        Assert.AreEqual(1, reader.GetInt32(0));
        Assert.AreEqual(1, reader.GetInt32(1));
    }
}
