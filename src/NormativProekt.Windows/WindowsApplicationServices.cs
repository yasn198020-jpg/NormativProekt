using System.Net.Http;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Modules;
using NormativProekt.Core.Services.Documents;
using NormativProekt.Infrastructure.Windows.Documents;
using NormativProekt.Infrastructure.Windows.Logging;
using NormativProekt.Infrastructure.Windows.Persistence;
using NormativProekt.Infrastructure.Windows.Storage;
using NormativProekt.Infrastructure.Windows.Sources;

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
        IDocumentCandidateArtifactRepository candidateArtifacts,
        ICandidatePdfStorage candidatePdfStorage,
        IDocumentCandidateInspectionRepository candidateInspections,
        IDocumentUpdateCandidateReviewRepository documentUpdateCandidateReviews,
        DocumentUpdateCandidateReviewService documentUpdateCandidateReviewService,
        DocumentUpdateCandidateScanService documentUpdateCandidateScan,
        DocumentUpdateContentCheckService documentUpdateContentCheckService,
        DocumentUpdateTextComparisonService documentUpdateTextComparisonService,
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
        CandidateArtifacts = candidateArtifacts;
        CandidatePdfStorage = candidatePdfStorage;
        CandidateInspections = candidateInspections;
        CandidatePdfRenderer = new CandidatePdfPageRenderer();
        DocumentUpdateCandidateReviews = documentUpdateCandidateReviews;
        DocumentUpdateCandidateReview = documentUpdateCandidateReviewService;
        DocumentUpdateCandidateScan = documentUpdateCandidateScan;
        DocumentUpdateContentCheck = documentUpdateContentCheckService;
        DocumentUpdateTextComparison = documentUpdateTextComparisonService;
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

    public IDocumentCandidateArtifactRepository CandidateArtifacts { get; }

    public ICandidatePdfStorage CandidatePdfStorage { get; }

    public IDocumentCandidateInspectionRepository CandidateInspections { get; }

    public CandidatePdfPageRenderer CandidatePdfRenderer { get; }

    public IDocumentUpdateCandidateReviewRepository DocumentUpdateCandidateReviews { get; }

    public DocumentUpdateCandidateReviewService DocumentUpdateCandidateReview { get; }

    public DocumentUpdateCandidateScanService DocumentUpdateCandidateScan { get; }

    public DocumentUpdateContentCheckService DocumentUpdateContentCheck { get; }

    public DocumentUpdateTextComparisonService DocumentUpdateTextComparison { get; }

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
        IPdfTextExtractor pdfTextExtractor = new PdfOcrFallbackTextExtractor(
            new PdfPigTextExtractor(),
            new PdfToImageTesseractOcr());
        var pdfTextExtractionArchive = new PdfTextExtractionArchiveService(
            fileStorage,
            pdfTextExtractor,
            new SqlitePdfTextExtractionRepository(database));
        IDocumentCatalogRepository documentCatalog = new SqliteDocumentCatalogRepository(database);
        var candidateRepository = new SqliteDocumentUpdateCandidateRepository(database);
        IDocumentUpdateCandidateRepository documentUpdateCandidates = candidateRepository;
        IDocumentCandidateArtifactRepository candidateArtifacts = new SqliteDocumentCandidateArtifactRepository(database);
        ICandidatePdfStorage candidatePdfStorage = new WindowsCandidatePdfStorage(storagePaths);
        IDocumentCandidateInspectionRepository candidateInspections = new SqliteDocumentCandidateInspectionRepository(database);
        IDocumentUpdateCandidateReviewRepository documentUpdateCandidateReviews = candidateRepository;
        IDocumentUpdateContentCheckRepository documentUpdateContentChecks = new SqliteDocumentUpdateContentCheckRepository(database);
        IDocumentUpdateTextComparisonRepository documentUpdateTextComparisons = new SqliteDocumentUpdateTextComparisonRepository(database);
        var source = new PravoPublicationDocumentSource(new HttpClient { Timeout = TimeSpan.FromSeconds(90) });
        var documentUpdateCandidateReview = new DocumentUpdateCandidateReviewService(
            documentUpdateCandidateReviews, documentCatalog);
        var documentUpdateCandidateScan = new DocumentUpdateCandidateScanService(
            source, documentCatalog, documentUpdateCandidates);
        var documentUpdateContentCheck = new DocumentUpdateContentCheckService(
            source, documentCatalog, fileStorage, documentUpdateContentChecks,
            candidateArtifacts, candidatePdfStorage);
        var documentUpdateTextComparison = new DocumentUpdateTextComparisonService(
            source, documentCatalog, fileStorage, new SqlitePdfTextExtractionRepository(database),
            pdfTextExtractor, documentUpdateTextComparisons);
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
            candidateArtifacts,
            candidatePdfStorage,
            candidateInspections,
            documentUpdateCandidateReviews,
            documentUpdateCandidateReview,
            documentUpdateCandidateScan,
            documentUpdateContentCheck,
            documentUpdateTextComparison,
            documentUpdateContentChecks,
            documentUpdateTextComparisons,
            documentStorageReconciliation,
            documentFileRecovery,
            logger,
            errorHandler,
            calculationModules);
    }
}
