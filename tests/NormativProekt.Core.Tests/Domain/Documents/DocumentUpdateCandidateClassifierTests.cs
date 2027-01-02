using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;
using NormativProekt.Core.Services.Documents;

namespace NormativProekt.Core.Tests.Domain.Documents;

[TestClass]
public sealed class DocumentUpdateCandidateClassifierTests
{
    [TestMethod]
    public void Classify_MatchingDesignationSuggestsEditionWithoutLinkingIt()
    {
        var existing = CreateEntry("СП 42.13330.2016", "Градостроительство");
        var hit = CreateHit("publication-2", "СП 42.13330.2016", "Градостроительство. Новая публикация");

        var candidate = DocumentUpdateCandidateClassifier.Classify(
            hit,
            [existing],
            DateTimeOffset.Parse("2027-01-02T10:00:00Z"));

        Assert.AreEqual(DocumentUpdateCandidateKind.PossibleNewEdition, candidate.Kind);
        Assert.AreEqual(existing.Document.Id, candidate.SuggestedDocumentId);
        Assert.IsNull(candidate.KnownEditionId);
    }

    [TestMethod]
    public void Classify_ExactTitleWithoutDesignationDoesNotCreateIdentityMatch()
    {
        var existing = CreateEntry("СП 42.13330.2016", "Градостроительство");
        var hit = CreateHit("publication-2", null, "Градостроительство");

        var candidate = DocumentUpdateCandidateClassifier.Classify(
            hit,
            [existing],
            DateTimeOffset.UtcNow);

        Assert.AreEqual(DocumentUpdateCandidateKind.NewDocument, candidate.Kind);
        Assert.IsNull(candidate.SuggestedDocumentId);
    }

    [TestMethod]
    public void Classify_DuplicateDesignationAcrossDocumentsIsAmbiguous()
    {
        var first = CreateEntry("СП 42.13330.2016", "Первый документ");
        var second = CreateEntry("СП 42.13330.2016", "Второй документ");
        var hit = CreateHit("publication-3", "СП 42.13330.2016", "Обновлённая публикация");

        var candidate = DocumentUpdateCandidateClassifier.Classify(
            hit,
            [first, second],
            DateTimeOffset.UtcNow);

        Assert.AreEqual(DocumentUpdateCandidateKind.AmbiguousMatch, candidate.Kind);
        Assert.IsNull(candidate.SuggestedDocumentId);
        Assert.IsNull(candidate.KnownEditionId);
    }

    [TestMethod]
    public void Classify_UnknownDesignationIsNewDocumentCandidate()
    {
        var hit = CreateHit("publication-4", "ГОСТ 99999", "Новый стандарт");

        var candidate = DocumentUpdateCandidateClassifier.Classify(
            hit,
            [],
            DateTimeOffset.UtcNow);

        Assert.AreEqual(DocumentUpdateCandidateKind.NewDocument, candidate.Kind);
    }

    [TestMethod]
    public void Candidate_NormalizesDetectionTimestampToUtc()
    {
        var detected = new DateTimeOffset(2027, 1, 2, 13, 0, 0, TimeSpan.FromHours(3));
        var candidate = new DocumentUpdateCandidate(
            new RegulatoryDocumentReference("test-source", "item-1"),
            "Название",
            null,
            detected,
            DocumentUpdateCandidateKind.NewDocument);

        Assert.AreEqual(TimeSpan.Zero, candidate.DetectedAtUtc.Offset);
        Assert.AreEqual(detected.ToUniversalTime(), candidate.DetectedAtUtc);
    }

    private static RegulatoryDocumentSearchHit CreateHit(
        string locator,
        string? designation,
        string title) =>
        new(new RegulatoryDocumentReference("test-source", locator), title, designation);

    private static DocumentCatalogEntry CreateEntry(string designation, string title)
    {
        var document = new NormativeDocument(designation, title);
        var edition = new DocumentEdition(document.Id, "Исходная редакция");
        var source = new DocumentSource(
            edition.Id,
            "existing-locator",
            DocumentSourceType.Official,
            DateTimeOffset.UtcNow);

        return new DocumentCatalogEntry(document, edition, [source], originalFile: null);
    }
}
