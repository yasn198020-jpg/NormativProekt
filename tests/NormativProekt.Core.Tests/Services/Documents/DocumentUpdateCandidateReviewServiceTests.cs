using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;
using NormativProekt.Core.Services.Documents;

namespace NormativProekt.Core.Tests.Services.Documents;

[TestClass]
public sealed class DocumentUpdateCandidateReviewServiceTests
{
    [TestMethod]
    public async Task ConfirmKnownEditionAsync_RequiresEditionFromLocalCatalog()
    {
        var candidate = CreateCandidate();
        var edition = new DocumentEdition(Guid.NewGuid(), "Archived");
        var repository = new FakeReviewRepository(candidate);
        var catalog = new FakeCatalog(new DocumentCatalogEntry(
            new NormativeDocument("СП TEST", "Test", edition.DocumentId), edition, [], null));
        var service = new DocumentUpdateCandidateReviewService(repository, catalog);

        Assert.IsTrue(await service.ConfirmKnownEditionAsync(candidate.Id, edition.Id));
        Assert.AreEqual(edition.Id, repository.ConfirmedEditionId);
        Assert.AreEqual(1, repository.ConfirmCalls);
    }

    [TestMethod]
    public async Task ConfirmKnownEditionAsync_RejectsUnknownEditionWithoutRecordingDecision()
    {
        var candidate = CreateCandidate();
        var repository = new FakeReviewRepository(candidate);
        var service = new DocumentUpdateCandidateReviewService(repository, new FakeCatalog());

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.ConfirmKnownEditionAsync(candidate.Id, Guid.NewGuid()));
        Assert.AreEqual(0, repository.ConfirmCalls);
    }

    [TestMethod]
    public async Task ConfirmKnownEditionAsync_DoesNotReplaceExistingConfirmation()
    {
        var candidate = new DocumentUpdateCandidate(
            new RegulatoryDocumentReference("source", "publication"), "Title", "СП TEST",
            DateTimeOffset.UtcNow, DocumentUpdateCandidateKind.KnownPublication,
            knownEditionId: Guid.NewGuid());
        var repository = new FakeReviewRepository(candidate);
        var service = new DocumentUpdateCandidateReviewService(repository, new FakeCatalog());

        Assert.IsFalse(await service.ConfirmKnownEditionAsync(candidate.Id, Guid.NewGuid()));
        Assert.AreEqual(0, repository.ConfirmCalls);
    }

    private static DocumentUpdateCandidate CreateCandidate() =>
        new(new RegulatoryDocumentReference("source", "publication"), "Title", "СП TEST",
            DateTimeOffset.UtcNow, DocumentUpdateCandidateKind.PossibleNewEdition, Guid.NewGuid());

    private sealed class FakeReviewRepository(DocumentUpdateCandidate? candidate)
        : IDocumentUpdateCandidateReviewRepository
    {
        public Guid? ConfirmedEditionId { get; private set; }
        public int ConfirmCalls { get; private set; }

        public Task<DocumentUpdateCandidate?> GetByIdAsync(Guid candidateId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(candidate?.Id == candidateId ? candidate : null);

        public Task<bool> ConfirmKnownEditionAsync(Guid candidateId, Guid editionId,
            DateTimeOffset confirmedAtUtc, CancellationToken cancellationToken = default)
        {
            ConfirmCalls++;
            ConfirmedEditionId = editionId;
            return Task.FromResult(true);
        }
    }

    private sealed class FakeCatalog(params DocumentCatalogEntry[] entries) : IDocumentCatalogRepository
    {
        public Task<IReadOnlyList<DocumentCatalogEntry>> SearchAsync(string? query = null, int pageSize = 50,
            int offset = 0, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DocumentCatalogEntry>>(entries.Skip(offset).Take(pageSize).ToArray());
    }
}
