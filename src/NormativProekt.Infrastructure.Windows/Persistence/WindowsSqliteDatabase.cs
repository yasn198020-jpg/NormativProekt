using Microsoft.Data.Sqlite;
using NormativProekt.Infrastructure.Windows.Storage;

namespace NormativProekt.Infrastructure.Windows.Persistence;

/// <summary>
/// Opens the local SQLite database for this Windows installation.
/// Database files are created under the approved Windows data root.
/// </summary>
public sealed class WindowsSqliteDatabase
{
    private readonly WindowsStoragePaths _paths;
    private readonly string _connectionString;

    public WindowsSqliteDatabase(WindowsStoragePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _paths.DatabaseFilePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = false
        };

        _connectionString = connectionString.ToString();
    }

    /// <summary>
    /// Opens the local database, creating its directory and file when necessary.
    /// The caller owns and must dispose the returned connection.
    /// </summary>
    public async Task<SqliteConnection> OpenConnectionAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Directory.CreateDirectory(_paths.DatabaseDirectory);

        var connection = new SqliteConnection(_connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
