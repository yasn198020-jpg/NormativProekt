using System.Text;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;
using NormativProekt.Infrastructure.Windows.Persistence;

namespace NormativProekt.Infrastructure.Windows.Documents;

/// <summary>
/// Extracts selectable PDF text, stores it as an immutable UTF-8 derived artifact,
/// and records the relationship to the exact original file and edition.
/// </summary>
public sealed class PdfTextExtractionArchiveService
{
    private readonly IFileStorage _fileStorage;
    private readonly IPdfTextExtractor _extractor;
    private readonly SqlitePdfTextExtractionRepository _repository;

    public PdfTextExtractionArchiveService(
        IFileStorage fileStorage,
        IPdfTextExtractor extractor,
        SqlitePdfTextExtractionRepository repository)
    {
        ArgumentNullException.ThrowIfNull(fileStorage);
        ArgumentNullException.ThrowIfNull(extractor);
        ArgumentNullException.ThrowIfNull(repository);
        _fileStorage = fileStorage;
        _extractor = extractor;
        _repository = repository;
    }

    public async Task<PdfTextExtractionArchiveResult> ExtractAndStoreAsync(
        Guid originalFileId,
        CancellationToken cancellationToken = default)
    {
        if (originalFileId == Guid.Empty)
            throw new ArgumentException("Original file identifier cannot be empty.", nameof(originalFileId));

        var original = await _fileStorage.GetMetadataAsync(originalFileId, cancellationToken)
            ?? throw new FileNotFoundException($"Original document file '{originalFileId:D}' was not found.");
        if (original.Kind != StoredDocumentFileKind.Original)
            throw new ArgumentException("Only an original document file can be used as PDF extraction input.", nameof(originalFileId));
        if (!string.Equals(original.MediaType, "application/pdf", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(Path.GetExtension(original.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The selected original file is not identified as a PDF.", nameof(originalFileId));

        if (!await _fileStorage.VerifyIntegrityAsync(originalFileId, cancellationToken))
            throw new InvalidDataException("The original PDF is missing or its bytes do not match the archived SHA-256 metadata.");

        PdfTextExtractionResult extraction;
        await using (var input = await _fileStorage.OpenReadAsync(originalFileId, cancellationToken))
        {
            extraction = await _extractor.ExtractAsync(input, cancellationToken);
        }

        StoredDocumentFile? derivedFile = null;
        if (extraction.Status == PdfTextExtractionStatus.Succeeded)
        {
            var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(extraction.Text);
            await using var content = new MemoryStream(bytes, writable: false);
            derivedFile = await _fileStorage.StoreDerivedAsync(
                original.EditionId,
                $"{Path.GetFileNameWithoutExtension(original.FileName)}.extracted.txt",
                "text/plain; charset=utf-8",
                content,
                cancellationToken);
        }

        var extractedAtUtc = DateTimeOffset.UtcNow;
        try
        {
            await _repository.SaveAsync(original, derivedFile, extraction, extractedAtUtc, cancellationToken);
        }
        catch (Exception exception)
        {
            if (derivedFile is not null)
                throw new PdfTextExtractionArchivePersistenceException(
                    original, derivedFile, extraction, extractedAtUtc, exception);
            throw;
        }

        return new PdfTextExtractionArchiveResult(original, derivedFile, extraction, extractedAtUtc);
    }

    /// <summary>
    /// Retries the catalog transaction for a preserved extraction after the cause of
    /// the original persistence failure has been resolved. Both physical files and
    /// their immutable metadata are revalidated before any SQLite write.
    /// </summary>
    public async Task<PdfTextExtractionArchiveResult> RecoverPersistenceFailureAsync(
        PdfTextExtractionArchivePersistenceException failure,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(failure);

        var currentOriginal = await _fileStorage.GetMetadataAsync(
            failure.OriginalFile.Id, cancellationToken);
        var currentDerived = await _fileStorage.GetMetadataAsync(
            failure.DerivedFile.Id, cancellationToken);

        if (currentOriginal != failure.OriginalFile ||
            currentDerived != failure.DerivedFile)
            throw new InvalidDataException(
                "Stored file metadata changed after the extraction persistence failure; recovery is blocked.");

        if (!await _fileStorage.VerifyIntegrityAsync(failure.OriginalFile.Id, cancellationToken))
            throw new InvalidDataException(
                "The original PDF failed its integrity check; extraction recovery is blocked.");

        if (!await _fileStorage.VerifyIntegrityAsync(failure.DerivedFile.Id, cancellationToken))
            throw new InvalidDataException(
                "The derived text file failed its integrity check; extraction recovery is blocked.");

        await _repository.SaveAsync(
            failure.OriginalFile,
            failure.DerivedFile,
            failure.Extraction,
            failure.ExtractedAtUtc,
            cancellationToken);

        return new PdfTextExtractionArchiveResult(
            failure.OriginalFile,
            failure.DerivedFile,
            failure.Extraction,
            failure.ExtractedAtUtc);
    }
}

/// <summary>Extraction artifact bytes were stored, but their catalog transaction failed.</summary>
public sealed class PdfTextExtractionArchivePersistenceException : Exception
{
    public PdfTextExtractionArchivePersistenceException(
        StoredDocumentFile originalFile,
        StoredDocumentFile derivedFile,
        PdfTextExtractionResult extraction,
        DateTimeOffset extractedAtUtc,
        Exception innerException)
        : base("The extracted text file was stored, but its provenance could not be committed. The derived file is preserved for reconciliation.", innerException)
    {
        OriginalFile = originalFile;
        DerivedFile = derivedFile;
        Extraction = extraction;
        ExtractedAtUtc = extractedAtUtc;
    }

    public StoredDocumentFile OriginalFile { get; }
    public StoredDocumentFile DerivedFile { get; }
    public PdfTextExtractionResult Extraction { get; }
    public DateTimeOffset ExtractedAtUtc { get; }
}

public sealed record PdfTextExtractionArchiveResult(
    StoredDocumentFile OriginalFile,
    StoredDocumentFile? DerivedFile,
    PdfTextExtractionResult Extraction,
    DateTimeOffset ExtractedAtUtc);
