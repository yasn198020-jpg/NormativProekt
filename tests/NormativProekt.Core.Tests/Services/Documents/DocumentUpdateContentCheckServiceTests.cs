using System.Security.Cryptography;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;
using NormativProekt.Core.Services.Documents;

namespace NormativProekt.Core.Tests.Services.Documents;

[TestClass]
public sealed class DocumentUpdateContentCheckServiceTests
{
    [TestMethod]
    public async Task CheckAsync_KnownPublicationWithSameBytesReportsIdentical()
    {
        var bytes = "same-original"u8.ToArray();
        var setup = CreateKnown(bytes, bytes);
        var result = await setup.Service.CheckAsync(setup.Candidate);

        Assert.AreEqual(DocumentUpdateContentCheckStatus.IdenticalToArchivedOriginal, result.Status);
        Assert.AreEqual(Hash(bytes), result.CandidateSha256);
        Assert.AreEqual(setup.File.Id, result.BaselineFileId);
        Assert.AreEqual(bytes.Length, result.CandidateLength);
        Assert.AreEqual(1, setup.Checks.Items.Count);
    }

    [TestMethod]
    public async Task CheckAsync_KnownPublicationWithDifferentBytesReportsDifferenceWithoutChangingOriginal()
    {
        var original = "old-original"u8.ToArray();
        var current = "new-publication"u8.ToArray();
        var setup = CreateKnown(original, current);
        var result = await setup.Service.CheckAsync(setup.Candidate);

        Assert.AreEqual(DocumentUpdateContentCheckStatus.DifferentFromArchivedOriginal, result.Status);
        Assert.AreEqual(Hash(original), setup.File.Sha256);
        Assert.AreEqual(Hash(current), result.CandidateSha256);
    }

    [TestMethod]
    public async Task CheckAsync_NewCandidateFingerprintsWithoutClaimingEquality()
    {
        var source = new FakeSource("candidate-bytes"u8.ToArray());
        var checks = new FakeChecks();
        var service = new DocumentUpdateContentCheckService(source, new FakeCatalog(),
            new FakeFiles(true), checks);
        var candidate = CreateCandidate(DocumentUpdateCandidateKind.NewDocument, null);

        var result = await service.CheckAsync(candidate);

        Assert.AreEqual(DocumentUpdateContentCheckStatus.DownloadedWithoutBaseline, result.Status);
        Assert.IsNull(result.BaselineSha256);
        Assert.IsNotNull(result.CandidateSha256);
    }

    [TestMethod]
    public async Task CheckAsync_DamagedArchivedOriginalNeverProducesEqualityConclusion()
    {
        var bytes = "original"u8.ToArray();
        var setup = CreateKnown(bytes, bytes, integrity: false);
        var result = await setup.Service.CheckAsync(setup.Candidate);

        Assert.AreEqual(DocumentUpdateContentCheckStatus.BaselineIntegrityFailed, result.Status);
        Assert.IsNotNull(result.CandidateSha256);
        Assert.IsNotNull(result.Diagnostic);
    }

    [TestMethod]
    public async Task CheckAsync_RejectsCandidateFromAnotherConnector()
    {
        var source = new FakeSource("bytes"u8.ToArray());
        var service = new DocumentUpdateContentCheckService(source, new FakeCatalog(),
            new FakeFiles(true), new FakeChecks());
        var candidate = new DocumentUpdateCandidate(
            new RegulatoryDocumentReference("other-source", "item"), "Title", null,
            DateTimeOffset.UtcNow, DocumentUpdateCandidateKind.NewDocument);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.CheckAsync(candidate));
        Assert.AreEqual(0, source.DownloadCount);
    }

    [TestMethod]
    public async Task CheckAsync_RejectsProviderLengthMismatch()
    {
        var source = new FakeSource("bytes"u8.ToArray(), declaredLength: 99);
        var checks = new FakeChecks();
        var service = new DocumentUpdateContentCheckService(source, new FakeCatalog(),
            new FakeFiles(true), checks);

        var result = await service.CheckAsync(CreateCandidate(DocumentUpdateCandidateKind.NewDocument, null));

        Assert.AreEqual(DocumentUpdateContentCheckStatus.InvalidDownload, result.Status);
        Assert.IsNotNull(result.CandidateSha256);
    }

    private static (DocumentUpdateContentCheckService Service, DocumentUpdateCandidate Candidate,
        StoredDocumentFile File, FakeChecks Checks) CreateKnown(byte[] original, byte[] downloaded, bool integrity = true)
    {
        var document = new NormativeDocument("СП TEST", "Test document");
        var edition = new DocumentEdition(document.Id, "Original");
        var file = new StoredDocumentFile(Guid.NewGuid(), edition.Id, StoredDocumentFileKind.Original,
            "original.pdf", "application/pdf", original.Length, Hash(original), DateTimeOffset.UtcNow);
        var entry = new DocumentCatalogEntry(document, edition, [], file);
        var source = new FakeSource(downloaded);
        var checks = new FakeChecks();
        var service = new DocumentUpdateContentCheckService(source, new FakeCatalog(entry),
            new FakeFiles(integrity), checks);
        return (service, CreateCandidate(DocumentUpdateCandidateKind.KnownPublication, edition.Id), file, checks);
    }

    private static DocumentUpdateCandidate CreateCandidate(DocumentUpdateCandidateKind kind, Guid? editionId) =>
        new(new RegulatoryDocumentReference("test-source", "item-1"), "Publication", "СП TEST",
            DateTimeOffset.UtcNow, kind, knownEditionId: editionId);

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private sealed class FakeSource(byte[] bytes, long? declaredLength = null) : IRegulatoryDocumentSource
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
            var content = new MemoryStream(bytes, writable: false);
            return Task.FromResult(new RegulatoryDocumentDownload(content, "candidate.pdf", "application/pdf",
                declaredLength ?? bytes.Length, new Uri("https://example.test/candidate.pdf"), DocumentAcquisitionTransport.Https));
        }
    }

    private sealed class FakeCatalog(params DocumentCatalogEntry[] entries) : IDocumentCatalogRepository
    {
        public Task<IReadOnlyList<DocumentCatalogEntry>> SearchAsync(string? query = null, int pageSize = 50,
            int offset = 0, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DocumentCatalogEntry>>(entries.Skip(offset).Take(pageSize).ToArray());
    }

    private sealed class FakeFiles(bool integrity) : IFileStorage
    {
        public Task<bool> VerifyIntegrityAsync(Guid fileId, CancellationToken cancellationToken = default) =>
            Task.FromResult(integrity);
        public Task<Stream> OpenReadAsync(Guid fileId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<StoredDocumentFile?> GetMetadataAsync(Guid fileId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<StoredDocumentFile> StoreOriginalAsync(Guid editionId, string fileName, string mediaType,
            Stream content, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<StoredDocumentFile> StoreDerivedAsync(Guid editionId, string fileName, string mediaType,
            Stream content, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakeChecks : IDocumentUpdateContentCheckRepository
    {
        public List<DocumentUpdateContentCheck> Items { get; } = [];
        public Task AddAsync(DocumentUpdateContentCheck check, CancellationToken cancellationToken = default)
        { Items.Add(check); return Task.CompletedTask; }
        public Task<IReadOnlyList<DocumentUpdateContentCheck>> GetByCandidateAsync(Guid candidateId,
            int pageSize = 50, int offset = 0, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DocumentUpdateContentCheck>>(Items.Where(x => x.CandidateId == candidateId).ToArray());
    }
}
