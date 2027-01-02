using System.Data;
using Microsoft.Data.Sqlite;
using NormativProekt.Infrastructure.Windows.Persistence;
using NormativProekt.Infrastructure.Windows.Storage;

namespace NormativProekt.Infrastructure.Tests.Persistence;

[TestClass]
public sealed class WindowsSqliteDatabaseTests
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
    public async Task OpenConnectionAsync_CreatesDatabaseAndEnablesForeignKeys()
    {
        var database = new WindowsSqliteDatabase(_paths);
        Assert.IsFalse(Directory.Exists(_paths.DatabaseDirectory));

        await using var connection = await database.OpenConnectionAsync();
        Assert.AreEqual(ConnectionState.Open, connection.State);
        Assert.IsTrue(File.Exists(_paths.DatabaseFilePath));

        await using var foreignKeysCommand = connection.CreateCommand();
        foreignKeysCommand.CommandText = "PRAGMA foreign_keys;";
        Assert.AreEqual(1, Convert.ToInt32(
            await foreignKeysCommand.ExecuteScalarAsync()));

        await using var integrityCommand = connection.CreateCommand();
        integrityCommand.CommandText = "PRAGMA integrity_check;";
        Assert.AreEqual("ok", await integrityCommand.ExecuteScalarAsync());
    }

    [TestMethod]
    public async Task OpenConnectionAsync_ReopensDatabaseAndPreservesData()
    {
        var database = new WindowsSqliteDatabase(_paths);
        await using (var firstConnection = await database.OpenConnectionAsync())
        {
            await using var createCommand = firstConnection.CreateCommand();
            createCommand.CommandText =
                "CREATE TABLE persistence_probe (id INTEGER PRIMARY KEY, value TEXT NOT NULL);";
            await createCommand.ExecuteNonQueryAsync();

            await using var insertCommand = firstConnection.CreateCommand();
            insertCommand.CommandText =
                "INSERT INTO persistence_probe (value) VALUES ($value);";
            insertCommand.Parameters.AddWithValue("$value", "persisted");
            await insertCommand.ExecuteNonQueryAsync();
        }

        await using var reopenedConnection = await database.OpenConnectionAsync();
        await using var readCommand = reopenedConnection.CreateCommand();
        readCommand.CommandText = "SELECT value FROM persistence_probe WHERE id = 1;";
        Assert.AreEqual("persisted", await readCommand.ExecuteScalarAsync());
    }

    [TestMethod]
    public async Task InitializeAsync_CreatesCatalogSchemaAndRecordsMigration()
    {
        var database = new WindowsSqliteDatabase(_paths);

        await database.InitializeAsync();

        await using var connection = await database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT name FROM sqlite_master
            WHERE type = 'table' AND name IN (
                'schema_migrations', 'normative_documents', 'document_editions',
                'document_sources', 'stored_document_files', 'document_text_extractions',
                'document_update_candidates', 'document_update_content_checks', 'document_update_text_comparisons', 'document_update_candidate_reviews', 'document_candidate_artifacts', 'document_candidate_inspections')
            ORDER BY name;
            """;
        var names = new List<string>();
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                names.Add(reader.GetString(0));
            }
        }

        CollectionAssert.AreEqual(
            new[]
            {
                "document_editions",
                "document_sources",
                "document_text_extractions",
                "document_candidate_artifacts",\n                "document_candidate_inspections",\n                "document_update_candidate_reviews",
                "document_update_candidates",
                "document_update_content_checks",
                "document_update_text_comparisons",
                "normative_documents",
                "schema_migrations",
                "stored_document_files"
            },
            names);

        await using var ocrColumnCommand = connection.CreateCommand();
        ocrColumnCommand.CommandText = """
            SELECT COUNT(*)
            FROM pragma_table_info('document_text_extractions')
            WHERE name = 'ocr_metadata_json';
            """;
        Assert.AreEqual(1, Convert.ToInt32(await ocrColumnCommand.ExecuteScalarAsync()));

        await using var sourceCodeColumnCommand = connection.CreateCommand();
        sourceCodeColumnCommand.CommandText = """
            SELECT COUNT(*) FROM pragma_table_info('document_sources')
            WHERE name = 'source_code';
            """;
        Assert.AreEqual(1, Convert.ToInt32(await sourceCodeColumnCommand.ExecuteScalarAsync()));

        await using var migrationCommand = connection.CreateCommand();
        migrationCommand.CommandText =
            "SELECT COUNT(*) FROM schema_migrations WHERE version IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11);";
        Assert.AreEqual(11, Convert.ToInt32(
            await migrationCommand.ExecuteScalarAsync()));
    }

    [TestMethod]
    public async Task InitializeAsync_IsIdempotentAndPreservesCatalogData()
    {
        var database = new WindowsSqliteDatabase(_paths);
        await database.InitializeAsync();

        var documentId = Guid.NewGuid().ToString("D");
        await using (var connection = await database.OpenConnectionAsync())
        {
            await using var insertCommand = connection.CreateCommand();
            insertCommand.CommandText = """
                INSERT INTO normative_documents
                    (id, designation, title, created_at_utc, updated_at_utc)
                VALUES ($id, 'СП TEST', 'Test document', $now, $now);
                """;
            insertCommand.Parameters.AddWithValue("$id", documentId);
            insertCommand.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
            await insertCommand.ExecuteNonQueryAsync();
        }

        await database.InitializeAsync();

        await using var reopened = await database.OpenConnectionAsync();
        await using var readCommand = reopened.CreateCommand();
        readCommand.CommandText =
            "SELECT title FROM normative_documents WHERE id = $id;";
        readCommand.Parameters.AddWithValue("$id", documentId);
        Assert.AreEqual("Test document", await readCommand.ExecuteScalarAsync());
    }

    [TestMethod]
    public async Task CatalogSchema_EnforcesEditionAndOriginalFileRelationships()
    {
        var database = new WindowsSqliteDatabase(_paths);
        await database.InitializeAsync();

        await using var connection = await database.OpenConnectionAsync();
        var documentId = Guid.NewGuid().ToString("D");
        var editionId = Guid.NewGuid().ToString("D");
        var now = DateTimeOffset.UtcNow.ToString("O");

        await using (var documentCommand = connection.CreateCommand())
        {
            documentCommand.CommandText = """
                INSERT INTO normative_documents
                    (id, designation, title, created_at_utc, updated_at_utc)
                VALUES ($id, 'СП TEST', 'Test document', $now, $now);
                """;
            documentCommand.Parameters.AddWithValue("$id", documentId);
            documentCommand.Parameters.AddWithValue("$now", now);
            await documentCommand.ExecuteNonQueryAsync();
        }

        await using (var editionCommand = connection.CreateCommand())
        {
            editionCommand.CommandText = """
                INSERT INTO document_editions (id, document_id, created_at_utc)
                VALUES ($id, $documentId, $now);
                """;
            editionCommand.Parameters.AddWithValue("$id", editionId);
            editionCommand.Parameters.AddWithValue("$documentId", documentId);
            editionCommand.Parameters.AddWithValue("$now", now);
            await editionCommand.ExecuteNonQueryAsync();
        }

        await using (var fileCommand = connection.CreateCommand())
        {
            fileCommand.CommandText = """
                INSERT INTO stored_document_files
                    (id, edition_id, kind, file_name, media_type, length, sha256, stored_at_utc)
                VALUES ($id, $editionId, 1, 'source.pdf', 'application/pdf', 1, $hash, $now);
                """;
            fileCommand.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
            fileCommand.Parameters.AddWithValue("$editionId", editionId);
            fileCommand.Parameters.AddWithValue("$hash", new string('a', 64));
            fileCommand.Parameters.AddWithValue("$now", now);
            await fileCommand.ExecuteNonQueryAsync();
        }

        await using var duplicateCommand = connection.CreateCommand();
        duplicateCommand.CommandText = """
            INSERT INTO stored_document_files
                (id, edition_id, kind, file_name, media_type, length, sha256, stored_at_utc)
            VALUES ($id, $editionId, 1, 'second.pdf', 'application/pdf', 1, $hash, $now);
            """;
        duplicateCommand.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
        duplicateCommand.Parameters.AddWithValue("$editionId", editionId);
        duplicateCommand.Parameters.AddWithValue("$hash", new string('b', 64));
        duplicateCommand.Parameters.AddWithValue("$now", now);

        await Assert.ThrowsExactlyAsync<SqliteException>(async () =>
            await duplicateCommand.ExecuteNonQueryAsync());
    }

    [TestMethod]
    public async Task OpenConnectionAsync_ThrowsWhenAlreadyCancelled()
    {
        var database = new WindowsSqliteDatabase(_paths);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(async () =>
            await database.OpenConnectionAsync(cancellation.Token));

        Assert.IsFalse(Directory.Exists(_rootDirectory));
    }

    [TestMethod]
    public void Constructor_RejectsNullStoragePaths()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() =>
            new WindowsSqliteDatabase(null!));
    }
}
