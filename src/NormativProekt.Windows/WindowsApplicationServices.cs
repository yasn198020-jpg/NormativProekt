using NormativProekt.Core.Contracts;
using NormativProekt.Core.Modules;
using NormativProekt.Infrastructure.Windows.Logging;
using NormativProekt.Infrastructure.Windows.Persistence;
using NormativProekt.Infrastructure.Windows.Storage;

namespace NormativProekt.Windows;

/// <summary>
/// Owns the Windows-specific services composed for one application process.
/// </summary>
public sealed class WindowsApplicationServices
{
    private WindowsApplicationServices(
        WindowsStoragePaths storagePaths,
        WindowsSqliteDatabase database,
        IFileStorage fileStorage,
        WindowsApplicationLogger logger,
        WindowsErrorHandler errorHandler,
        ICalculationModuleRegistry calculationModules)
    {
        StoragePaths = storagePaths;
        Database = database;
        FileStorage = fileStorage;
        Logger = logger;
        ErrorHandler = errorHandler;
        CalculationModules = calculationModules;
    }

    public WindowsStoragePaths StoragePaths { get; }

    public WindowsSqliteDatabase Database { get; }

    public IFileStorage FileStorage { get; }

    public WindowsApplicationLogger Logger { get; }

    public WindowsErrorHandler ErrorHandler { get; }

    public ICalculationModuleRegistry CalculationModules { get; }

    public static async Task<WindowsApplicationServices> CreateAsync(
        CancellationToken cancellationToken = default)
    {
        var storagePaths = new WindowsStoragePaths();
        var logger = new WindowsApplicationLogger(storagePaths);
        var errorHandler = new WindowsErrorHandler(logger);
        var database = new WindowsSqliteDatabase(storagePaths);
        var fileStorage = new WindowsFileStorage(storagePaths);

        // No production calculation module exists yet. Do not register a fake
        // Parking implementation merely to populate the application registry.
        ICalculationModuleRegistry calculationModules =
            new CalculationModuleRegistry(Array.Empty<ICalculationModule>());

        await using (var connection = await database.OpenConnectionAsync(cancellationToken))
        {
            // Opening the database is the only database initialization in this stage.
            // Domain tables and schema migrations are intentionally deferred.
        }

        await logger.LogInformationAsync(
            "APP_STARTUP_COMPLETED",
            "Приложение и локальная инфраструктура инициализированы.",
            cancellationToken);

        return new WindowsApplicationServices(
            storagePaths,
            database,
            fileStorage,
            logger,
            errorHandler,
            calculationModules);
    }
}
