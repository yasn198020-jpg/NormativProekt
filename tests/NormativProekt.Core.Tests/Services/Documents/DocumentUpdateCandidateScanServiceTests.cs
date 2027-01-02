using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;
using NormativProekt.Core.Services.Documents;

namespace NormativProekt.Core.Tests.Services.Documents;

[TestClass]
public sealed class DocumentUpdateCandidateScanServiceTests
{
    [TestMethod]
    public async Task ScanAsync_ProcessesAllPagesAndPersistsCandidates()
    {
        var source = new FakeSource(
            new RegulatoryDocumentSearchResult(
                [Hit("one"), Hit("two")], "page-2"),
            new RegulatoryDocumentSearchResult([Hit("three")]));
        var candidates = new FakeCandidateRepository();
        var service = new DocumentUpdateCandidateScanService(
            source, new FakeCatalogRepository(), candidates);

        var result = await service.ScanAsync("Постановление");

        Assert.AreEqual(3, result.PublicationsScanned);
        Assert.AreEqual(3, result.CandidatesAdded);
        Assert.AreEqual(0, result.ExistingCandidatesSkipped);
        Assert.AreEqual(2, source.Requests.Count);
        Assert.IsNull(source.Requests[0].ContinuationToken);
        Assert.AreEqual("page-2", source.Requests[1].ContinuationToken);
        Assert.AreEqual(3, candidates.Items.Count);
    }

    [TestMethod]
    public async Task ScanAsync_CountsExistingCandidatesWithoutOverwriting()
    {
        var source = new FakeSource(new RegulatoryDocumentSearchResult([Hit("one")]));
        var candidates = new FakeCandidateRepository { AlreadyExists = true };
        var service = new DocumentUpdateCandidateScanService(
            source, new FakeCatalogRepository(), candidates);

        var result = await service.ScanAsync("Постановление");

        Assert.AreEqual(1, result.PublicationsScanned);
        Assert.AreEqual(0, result.CandidatesAdded);
        Assert.AreEqual(1, result.ExistingCandidatesSkipped);
    }

    [TestMethod]
    public async Task ScanAsync_StopsWhenProviderRepeatsContinuationToken()
    {
        var source = new FakeSource(
            new RegulatoryDocumentSearchResult([Hit("one")], "same"),
            new RegulatoryDocumentSearchResult([Hit("two")], "same"));
        var service = new DocumentUpdateCandidateScanService(
            source, new FakeCatalogRepository(), new FakeCandidateRepository());

        await Assert.ThrowsExactlyAsync<InvalidDataException>(
            () => service.ScanAsync("Постановление"));
        Assert.AreEqual(2, source.Requests.Count);
    }

    [TestMethod]
    public async Task ScanAsync_RejectsReferenceFromAnotherProvider()
    {
        var foreignHit = new RegulatoryDocumentSearchHit(
            new RegulatoryDocumentReference("other-provider", "one"),
            "Публикация");
        var source = new FakeSource(new RegulatoryDocumentSearchResult([foreignHit]));
        var candidates = new FakeCandidateRepository();
        var service = new DocumentUpdateCandidateScanService(
            source, new FakeCatalogRepository(), candidates);

        await Assert.ThrowsExactlyAsync<InvalidDataException>(
            () => service.ScanAsync("Постановление"));
        Assert.AreEqual(0, candidates.Items.Count);
    }

    [TestMethod]
    public async Task ScanAsync_RejectsBlankQueryBeforeCallingDependencies()
    {
        var source = new FakeSource();
        var service = new DocumentUpdateCandidateScanService(
            source, new FakeCatalogRepository(), new FakeCandidateRepository());

        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.ScanAsync(" "));
        Assert.AreEqual(0, source.Requests.Count);
    }

    private static RegulatoryDocumentSearchHit Hit(string locator) =>
        new(new RegulatoryDocumentReference("test-source", locator), $"Публикация {locator}");

    private sealed class FakeSource(params RegulatoryDocumentSearchResult[] pages)
        : IRegulatoryDocumentSource
    {
        private readonly Queue<RegulatoryDocumentSearchResult> _pages = new(pages);
        public RegulatoryDocumentSourceInfo Info { get; } =
            new("test-source", "Test source", DocumentSourceType.Official);
        public List<RegulatoryDocumentSearchRequest> Requests { get; } = [];

        public Task<RegulatoryDocumentSearchResult> SearchAsync(
            RegulatoryDocumentSearchRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(_pages.Dequeue());
        }

        public Task<RegulatoryDocumentDownload> DownloadAsync(
            RegulatoryDocumentReference reference,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakeCatalogRepository : IDocumentCatalogRepository
    {
        public Task<IReadOnlyList<DocumentCatalogEntry>> SearchAsync(
            string? query = null,
            int pageSize = 50,
            int offset = 0,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DocumentCatalogEntry>>([]);
    }

    private sealed class FakeCandidateRepository : IDocumentUpdateCandidateRepository
    {
        public bool AlreadyExists { get; init; }
        public List<DocumentUpdateCandidate> Items { get; } = [];

        public Task<bool> AddAsync(
            DocumentUpdateCandidate candidate,
            CancellationToken cancellationToken = default)
        {
            Items.Add(candidate);
            return Task.FromResult(!AlreadyExists);
        }

        public Task<IReadOnlyList<DocumentUpdateCandidate>> GetPendingAsync(
            int pageSize = 50,
            int offset = 0,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DocumentUpdateCandidate>>(Items);
    }
}
