using NormativProekt.Core.Contracts;
using NormativProekt.Core.Modules;
using NormativProekt.Infrastructure.Windows.Documents;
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
        DocumentArchiveService documentArchive,
        PdfTextExtractionArchiveService pdfTextExtractionArchive,
        IDocumentCatalogRepository documentCatalog,
        IDocumentUpdateCandidateRepository documentUpdateCandidates,
        IDocumentUpdateContentCheckRepository documentUpdateContentChecks,
        IDocumentUpdateTextComparisonRepository documentUpdateTextComparisons,
        WindowsDocumentStorageReconciliation documentStorageReconciliation,
        DocumentFileRecoveryService documentFileRecovery,
        WindowsApplicationLogger logger,
        WindowsErrorHandler errorHandler,
        ICalculationModuleRegistry calculationModules)
    {
        StoragePaths = storagePaths;
        Database = database;
        FileStorage = fileStorage;
        DocumentArchive = documentArchive;
        PdfTextExtractionArchive = pdfTextExtractionArchive;
        DocumentCatalog = documentCatalog;
        DocumentUpdateCandidates = documentUpdateCandidates;
        DocumentUpdateContentChecks = documentUpdateContentChecks;
        DocumentUpdateTextComparisons = documentUpdateTextComparisons;
        DocumentStorageReconciliation = documentStorageReconciliation;
        DocumentFileRecovery = documentFileRecovery;
        Logger = logger;
        ErrorHandler = errorHandler;
        CalculationModules = calculationModules;
    }

    public WindowsStoragePaths StoragePaths { get; }

    public WindowsSqliteDatabase Database { get; }

    public IFileStorage FileStorage { get; }

    public DocumentArchiveService DocumentArchive { get; }

    public PdfTextExtractionArchiveService PdfTextExtractionArchive { get; }

    public IDocumentCatalogRepository DocumentCatalog { get; }

    public IDocumentUpdateCandidateRepository DocumentUpdateCandidates { get; }

    public IDocumentUpdateContentCheckRepository DocumentUpdateContentChecks { get; }

    public IDocumentUpdateTextComparisonRepository DocumentUpdateTextComparisons { get; }

    public WindowsDocumentStorageReconciliation DocumentStorageReconciliation { get; }

    public DocumentFileRecoveryService DocumentFileRecovery { get; }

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
        var acquisitionRepository = new SqliteDocumentAcquisitionRepository(database);
        var documentArchive = new DocumentArchiveService(fileStorage, acquisitionRepository);
        var pdfTextExtractionArchive = new PdfTextExtractionArchiveService(
            fileStorage,
            new PdfOcrFallbackTextExtractor(
                new PdfPigTextExtractor(),
                new PdfToImageTesseractOcr()),
            new SqlitePdfTextExtractionRepository(database));
        IDocumentCatalogRepository documentCatalog = new SqliteDocumentCatalogRepository(database);
        IDocumentUpdateCandidateRepository documentUpdateCandidates = new SqliteDocumentUpdateCandidateRepository(database);
        IDocumentUpdateContentCheckRepository documentUpdateContentChecks = new SqliteDocumentUpdateContentCheckRepository(database);
        IDocumentUpdateTextComparisonRepository documentUpdateTextComparisons = new SqliteDocumentUpdateTextComparisonRepository(database);
        var documentStorageReconciliation = new WindowsDocumentStorageReconciliation(storagePaths, database);
        var documentFileRecovery = new DocumentFileRecoveryService(
            fileStorage, new SqliteDocumentFileRecoveryRepository(database));

        // No production calculation module exists yet. Do not register a fake
        // Parking implementation merely to populate the application registry.
        ICalculationModuleRegistry calculationModules =
            new CalculationModuleRegistry(Array.Empty<ICalculationModule>());

        await database.InitializeAsync(cancellationToken);

        await logger.LogInformationAsync(
            "APP_STARTUP_COMPLETED",
            "Приложение и локальная инфраструктура инициализированы.",
            cancellationToken);

        return new WindowsApplicationServices(
            storagePaths,
            database,
            fileStorage,
            documentArchive,
            pdfTextExtractionArchive,
            documentCatalog,
            documentUpdateCandidates,
            documentUpdateContentChecks,
            documentUpdateTextComparisons,
            documentStorageReconciliation,
            documentFileRecovery,
            logger,
            errorHandler,
            calculationModules);
    }
}
