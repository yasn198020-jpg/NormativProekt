using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;
using NormativProekt.Infrastructure.Windows.Persistence;
using NormativProekt.Infrastructure.Windows.Storage;

namespace NormativProekt.Infrastructure.Tests.Persistence;

[TestClass]
public sealed class SqliteDocumentUpdateContentCheckRepositoryTests
{
    private string _root = null!;
    private WindowsSqliteDatabase _database = null!;

    [TestInitialize]
    public async Task Initialize()
    {
        _root = Path.Combine(Path.GetTempPath(), "NormativProekt.ContentChecks", Guid.NewGuid().ToString("N"));
        _database = new WindowsSqliteDatabase(new WindowsStoragePaths(_root));
        await _database.InitializeAsync();
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [TestMethod]
    public async Task AddAndRead_PreservesAppendOnlyCheckHistoryAndTransportProvenance()
    {
        var candidates = new SqliteDocumentUpdateCandidateRepository(_database);
        var candidate = new DocumentUpdateCandidate(new RegulatoryDocumentReference("test-source", "item-1"),
            "Publication", "СП TEST", DateTimeOffset.UtcNow, DocumentUpdateCandidateKind.NewDocument);
        Assert.IsTrue(await candidates.AddAsync(candidate));

        var repository = new SqliteDocumentUpdateContentCheckRepository(_database);
        var first = new DocumentUpdateContentCheck(candidate.Id, DateTimeOffset.UtcNow,
            DocumentUpdateContentCheckStatus.DownloadedWithoutBaseline, 4, new string('a', 64),
            acquisitionUri: new Uri("http://example.test/file.pdf"), transport: DocumentAcquisitionTransport.Http,
            diagnostic: "Manual verification required.");
        var second = new DocumentUpdateContentCheck(candidate.Id, DateTimeOffset.UtcNow.AddSeconds(1),
            DocumentUpdateContentCheckStatus.DownloadedWithoutBaseline, 4, new string('b', 64));

        await repository.AddAsync(first);
        await repository.AddAsync(second);

        var history = await repository.GetByCandidateAsync(candidate.Id);
        Assert.AreEqual(2, history.Count);
        Assert.AreEqual(second.Id, history[0].Id);
        Assert.AreEqual(first.Id, history[1].Id);
        Assert.AreEqual(DocumentAcquisitionTransport.Http, history[1].Transport);
        Assert.AreEqual("http://example.test/file.pdf", history[1].AcquisitionUri!.AbsoluteUri);
        Assert.AreEqual(first.Diagnostic, history[1].Diagnostic);
    }

    [TestMethod]
    public async Task InitializeAsync_CreatesVersionSevenHistoryTable()
    {
        await using var connection = await _database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
              (SELECT COUNT(*) FROM schema_migrations WHERE version = 7),
              (SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'document_update_content_checks');
            """;
        await using var reader = await command.ExecuteReaderAsync();
        Assert.IsTrue(await reader.ReadAsync());
        Assert.AreEqual(1, reader.GetInt32(0));
        Assert.AreEqual(1, reader.GetInt32(1));
    }
}
