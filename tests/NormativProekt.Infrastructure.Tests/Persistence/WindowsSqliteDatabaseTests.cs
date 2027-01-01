using System.Data;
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
        var foreignKeysEnabled = Convert.ToInt32(
            await foreignKeysCommand.ExecuteScalarAsync());

        Assert.AreEqual(1, foreignKeysEnabled);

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
