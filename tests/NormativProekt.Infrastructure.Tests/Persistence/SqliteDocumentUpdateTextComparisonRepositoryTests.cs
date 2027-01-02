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
