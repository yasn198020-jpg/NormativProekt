using System.Security.Cryptography;
using System.Text;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;
using NormativProekt.Core.Services.Documents;

namespace NormativProekt.Core.Tests.Services.Documents;

[TestClass]
public sealed class DocumentUpdateTextComparisonServiceTests
{
    [TestMethod]
    public async Task CompareAsync_StoresLineDiffAgainstExactArchivedExtraction()
    {
        var setup = CreateKnown("Old rule\nUnchanged", "New rule\nUnchanged");
        var result = await setup.Service.CompareAsync(setup.Candidate);

        Assert.AreEqual(DocumentUpdateTextComparisonStatus.Compared, result.Status);
        Assert.AreEqual(1, result.ChangedFragmentCount);
        Assert.AreEqual("Old rule", result.Segments[0].OriginalText);
        Assert.AreEqual("New rule", result.Segments[0].CurrentText);
        Assert.AreEqual(1, setup.Source.DownloadCount);
        Assert.AreEqual(1, setup.Repository.Items.Count);
    }

    [TestMethod]
    public async Task CompareAsync_WithoutConfirmedEditionDoesNotDownloadOrInferRelationship()
    {
        var source = new FakeSource();
        var repository = new FakeComparisons();
        var service = new DocumentUpdateTextComparisonService(source, new FakeCatalog(), new FakeFiles(Guid.NewGuid()),
            new FakeTextExtractions(null), new FakeExtractor("candidate"), repository);

        var result = await service.CompareAsync(CreateCandidate(null));

        Assert.AreEqual(DocumentUpdateTextComparisonStatus.BaselineUnavailable, result.Status);
        Assert.AreEqual(0, source.DownloadCount);
        Assert.AreEqual(1, repository.Items.Count);
    }

    [TestMethod]
    public async Task CompareAsync_DamagedOriginalBlocksComparison()
    {
        var setup = CreateKnown("Old rule", "New rule", originalIntegrity: false);
        var result = await setup.Service.CompareAsync(setup.Candidate);

        Assert.AreEqual(DocumentUpdateTextComparisonStatus.BaselineIntegrityFailed, result.Status);
        Assert.AreEqual(0, setup.Source.DownloadCount);
    }

    [TestMethod]
    public async Task CompareAsync_MissingArchivedTextDoesNotSilentlyExtractOrCompare()
    {
        var setup = CreateKnown("Old rule", "New rule", includeExtraction: false);
        var result = await setup.Service.CompareAsync(setup.Candidate);

        Assert.AreEqual(DocumentUpdateTextComparisonStatus.BaselineTextUnavailable, result.Status);
        Assert.AreEqual(0, setup.Source.DownloadCount);
    }

    [TestMethod]
    public async Task CompareAsync_RejectsCandidateFromAnotherSource()
    {
        var setup = CreateKnown("Old rule", "New rule");
        var wrong = new DocumentUpdateCandidate(new RegulatoryDocumentReference("other", "x"),
            "Publication", "СП TEST", DateTimeOffset.UtcNow, DocumentUpdateCandidateKind.KnownPublication,
            knownEditionId: setup.Edition.Id);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => setup.Service.CompareAsync(wrong));
        Assert.AreEqual(0, setup.Source.DownloadCount);
    }

    private static Setup CreateKnown(string baselineText, string candidateText,
        bool originalIntegrity = true, bool includeExtraction = true)
    {
        var document = new NormativeDocument("СП TEST", "Test document");
        var edition = new DocumentEdition(document.Id, "Archived edition");
        var originalBytes = "original-pdf"u8.ToArray();
        var original = new StoredDocumentFile(Guid.NewGuid(), edition.Id, StoredDocumentFileKind.Original,
            "original.pdf", "application/pdf", originalBytes.Length, Hash(originalBytes), DateTimeOffset.UtcNow);
        var derivedBytes = Encoding.UTF8.GetBytes(baselineText);
        var derived = new StoredDocumentFile(Guid.NewGuid(), edition.Id, StoredDocumentFileKind.Derived,
            "original.extracted.txt", "text/plain; charset=utf-8", derivedBytes.Length, Hash(derivedBytes), DateTimeOffset.UtcNow);
        var extraction = includeExtraction
            ? new ArchivedPdfTextExtraction(original.Id, original.Sha256, derived, 1,
                baselineText.Length, "test-extractor", DateTimeOffset.UtcNow)
            : null;
        var entry = new DocumentCatalogEntry(document, edition, [], original);
        var source = new FakeSource();
        var files = new FakeFiles(original.Id, originalIntegrity);
        files.Add(derived.Id, derivedBytes);
        var repository = new FakeComparisons();
        var service = new DocumentUpdateTextComparisonService(source, new FakeCatalog(entry), files,
            new FakeTextExtractions(extraction), new FakeExtractor(candidateText), repository);
        return new Setup(service, CreateCandidate(edition.Id), source, repository, edition);
    }

    private static DocumentUpdateCandidate CreateCandidate(Guid? editionId) =>
        new(new RegulatoryDocumentReference("test-source", "publication-1"), "Publication", "СП TEST",
            DateTimeOffset.UtcNow, editionId is null ? DocumentUpdateCandidateKind.NewDocument :
                DocumentUpdateCandidateKind.KnownPublication, knownEditionId: editionId);

    private static string Hash(byte[] bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private sealed record Setup(DocumentUpdateTextComparisonService Service, DocumentUpdateCandidate Candidate,
        FakeSource Source, FakeComparisons Repository, DocumentEdition Edition);

    private sealed class FakeSource : IRegulatoryDocumentSource
    {
        public int DownloadCount { get; private set; }
        public RegulatoryDocumentSourceInfo Info { get; } =
            new("test-source", "Test source", DocumentSourceType.Official);
        public Task<RegulatoryDocumentSearchResult> SearchAsync(RegulatoryDocumentSearchRequest request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<RegulatoryDocumentDownload> DownloadAsync(RegulatoryDocumentReference reference,
            CancellationToken cancellationToken = default)
        {
            DownloadCount++;
            var bytes = "candidate-pdf"u8.ToArray();
            return Task.FromResult(new RegulatoryDocumentDownload(new MemoryStream(bytes, writable: false),
                "candidate.pdf", "application/pdf", bytes.Length,
                new Uri("https://example.test/candidate.pdf"), DocumentAcquisitionTransport.Https));
        }
    }

    private sealed class FakeExtractor(string text) : IPdfTextExtractor
    {
        public Task<PdfTextExtractionResult> ExtractAsync(Stream pdfContent, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PdfTextExtractionResult(PdfTextExtractionStatus.Succeeded, [text], "test-extractor"));
    }

    private sealed class FakeCatalog(params DocumentCatalogEntry[] entries) : IDocumentCatalogRepository
    {
        public Task<IReadOnlyList<DocumentCatalogEntry>> SearchAsync(string? query = null, int pageSize = 50,
            int offset = 0, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DocumentCatalogEntry>>(entries.Skip(offset).Take(pageSize).ToArray());
    }

    private sealed class FakeTextExtractions(ArchivedPdfTextExtraction? extraction) : IDocumentTextExtractionRepository
    {
        public Task<ArchivedPdfTextExtraction?> GetLatestSuccessfulAsync(Guid originalFileId,
            CancellationToken cancellationToken = default) => Task.FromResult(extraction);
    }

    private sealed class FakeFiles(Guid originalFileId, bool originalIntegrity = true) : IFileStorage
    {
        private readonly Dictionary<Guid, byte[]> _contents = [];
        public void Add(Guid id, byte[] bytes) => _contents[id] = bytes;
        public Task<bool> VerifyIntegrityAsync(Guid fileId, CancellationToken cancellationToken = default) =>
            Task.FromResult(fileId != originalFileId || originalIntegrity);
        public Task<Stream> OpenReadAsync(Guid fileId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream>(new MemoryStream(_contents[fileId], writable: false));
        public Task<StoredDocumentFile?> GetMetadataAsync(Guid fileId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<StoredDocumentFile> StoreOriginalAsync(Guid editionId, string fileName, string mediaType,
            Stream content, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<StoredDocumentFile> StoreDerivedAsync(Guid editionId, string fileName, string mediaType,
            Stream content, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakeComparisons : IDocumentUpdateTextComparisonRepository
    {
        public List<DocumentUpdateTextComparison> Items { get; } = [];
        public Task AddAsync(DocumentUpdateTextComparison comparison, CancellationToken cancellationToken = default)
        { Items.Add(comparison); return Task.CompletedTask; }
        public Task<IReadOnlyList<DocumentUpdateTextComparison>> GetByCandidateAsync(Guid candidateId,
            int pageSize = 50, int offset = 0, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DocumentUpdateTextComparison>>(Items.Where(x => x.CandidateId == candidateId)
                .Skip(offset).Take(pageSize).ToArray());
    }
}
