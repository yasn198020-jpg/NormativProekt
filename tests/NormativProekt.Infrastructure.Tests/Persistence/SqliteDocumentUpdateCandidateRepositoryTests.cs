using Microsoft.Data.Sqlite;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;
using NormativProekt.Infrastructure.Windows.Persistence;
using NormativProekt.Infrastructure.Windows.Storage;

namespace NormativProekt.Infrastructure.Tests.Persistence;

[TestClass]
public sealed class SqliteDocumentUpdateCandidateRepositoryTests
{
    private string _root = null!;
    private WindowsSqliteDatabase _database = null!;

    [TestInitialize]
    public async Task Initialize()
    {
        _root = Path.Combine(Path.GetTempPath(), "NormativProekt.UpdateCandidates", Guid.NewGuid().ToString("N"));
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
    public async Task AddAsync_PersistsCandidateAndProviderIdentity()
    {
        var repository = new SqliteDocumentUpdateCandidateRepository(_database);
        var candidate = CreateCandidate("pravo-publication", "3500202701010001");

        Assert.IsTrue(await repository.AddAsync(candidate));

        var pending = await repository.GetPendingAsync();
        Assert.AreEqual(1, pending.Count);
        Assert.AreEqual(candidate.Id, pending[0].Id);
        Assert.AreEqual(candidate.Reference.SourceCode, pending[0].Reference.SourceCode);
        Assert.AreEqual(candidate.Reference.Locator, pending[0].Reference.Locator);
        Assert.AreEqual(candidate.Title, pending[0].Title);
        Assert.AreEqual(candidate.Designation, pending[0].Designation);
        Assert.AreEqual(candidate.Kind, pending[0].Kind);
    }

    [TestMethod]
    public async Task AddAsync_DuplicateProviderReferenceDoesNotOverwriteOriginalCandidate()
    {
        var repository = new SqliteDocumentUpdateCandidateRepository(_database);
        var first = CreateCandidate("pravo-publication", "same-locator", "Первое название");
        var second = CreateCandidate("PRAVO-PUBLICATION", "same-locator", "Изменённое название");

        Assert.IsTrue(await repository.AddAsync(first));
        Assert.IsFalse(await repository.AddAsync(second));

        var pending = await repository.GetPendingAsync();
        Assert.AreEqual(1, pending.Count);
        Assert.AreEqual(first.Id, pending[0].Id);
        Assert.AreEqual("Первое название", pending[0].Title);
    }

    [TestMethod]
    public async Task AddAsync_DifferentProvidersMayUseSameLocator()
    {
        var repository = new SqliteDocumentUpdateCandidateRepository(_database);

        Assert.IsTrue(await repository.AddAsync(CreateCandidate("provider-a", "item-1")));
        Assert.IsTrue(await repository.AddAsync(CreateCandidate("provider-b", "item-1")));

        Assert.AreEqual(2, (await repository.GetPendingAsync()).Count);
    }

    [TestMethod]
    public async Task GetPendingAsync_PagesInDetectionOrder()
    {
        var repository = new SqliteDocumentUpdateCandidateRepository(_database);
        var older = CreateCandidate("source", "older", detectedAt: DateTimeOffset.Parse("2027-01-01T00:00:00Z"));
        var newer = CreateCandidate("source", "newer", detectedAt: DateTimeOffset.Parse("2027-01-02T00:00:00Z"));
        await repository.AddAsync(newer);
        await repository.AddAsync(older);

        var firstPage = await repository.GetPendingAsync(pageSize: 1);
        var secondPage = await repository.GetPendingAsync(pageSize: 1, offset: 1);

        Assert.AreEqual(older.Id, firstPage[0].Id);
        Assert.AreEqual(newer.Id, secondPage[0].Id);
    }

    [TestMethod]
    public async Task InitializeAsync_RecordsMigrationFiveAndCandidateTable()
    {
        await _database.InitializeAsync();
        await using var connection = await _database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                (SELECT COUNT(*) FROM schema_migrations WHERE version = 5),
                (SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'document_update_candidates');
            """;
        await using var reader = await command.ExecuteReaderAsync();
        Assert.IsTrue(await reader.ReadAsync());
        Assert.AreEqual(1, reader.GetInt32(0));
        Assert.AreEqual(1, reader.GetInt32(1));
    }

    [TestMethod]
    public async Task AddAsync_RejectsInvalidCandidateKindStoredDirectly()
    {
        await using var connection = await _database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO document_update_candidates
                (id, source_code, locator, title, detected_at_utc, candidate_kind)
            VALUES ($id, 'source', 'locator', 'Title', $date, 99);
            """;
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
        command.Parameters.AddWithValue("$date", DateTimeOffset.UtcNow.ToString("O"));
        await Assert.ThrowsExactlyAsync<SqliteException>(async () => await command.ExecuteNonQueryAsync());
    }

    private static DocumentUpdateCandidate CreateCandidate(
        string sourceCode,
        string locator,
        string title = "Найденная публикация",
        DateTimeOffset? detectedAt = null) =>
        new(
            new RegulatoryDocumentReference(sourceCode, locator),
            title,
            "СП 42.13330.2016",
            detectedAt ?? DateTimeOffset.Parse("2027-01-02T10:00:00Z"),
            DocumentUpdateCandidateKind.NewDocument);
}
