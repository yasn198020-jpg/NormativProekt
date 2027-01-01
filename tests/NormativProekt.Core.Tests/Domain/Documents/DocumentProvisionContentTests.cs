using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Tests.Domain.Documents;

[TestClass]
public sealed class DocumentProvisionContentTests
{
    [TestMethod]
    public void Constructor_PreservesTextAndNormalizesMetadata()
    {
        var provisionId = Guid.NewGuid();
        var extractedAt = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.FromHours(3));
        const string text = "  Текст пункта.\nВторая строка.  ";

        var content = new DocumentProvisionContent(
            provisionId,
            text,
            DocumentContentExtractionMethod.PdfText,
            extractedAt,
            languageTag: " ru-RU ",
            extractor: " PDF parser 1.0 ");

        Assert.AreNotEqual(Guid.Empty, content.Id);
        Assert.AreEqual(provisionId, content.ProvisionId);
        Assert.AreEqual(text, content.Text);
        Assert.AreEqual("ru-RU", content.LanguageTag);
        Assert.AreEqual("PDF parser 1.0", content.Extractor);
        Assert.AreEqual(extractedAt.ToUniversalTime(), content.ExtractedAtUtc);
        Assert.AreEqual(ProvisionContentVerificationStatus.PendingReview, content.VerificationStatus);
        Assert.AreEqual(64, content.ContentSha256.Length);
    }

    [TestMethod]
    public void Constructor_ComputesStableHashFromExactText()
    {
        const string text = "Текст положения";

        var first = new DocumentProvisionContent(
            Guid.NewGuid(), text, DocumentContentExtractionMethod.ManualTranscription,
            DateTimeOffset.UtcNow);
        var second = new DocumentProvisionContent(
            Guid.NewGuid(), text, DocumentContentExtractionMethod.ManualTranscription,
            DateTimeOffset.UtcNow);

        Assert.AreEqual(first.ContentSha256, second.ContentSha256);
    }

    [TestMethod]
    public void Constructor_AllowsMissingOptionalMetadata()
    {
        var content = new DocumentProvisionContent(
            Guid.NewGuid(), "Текст", DocumentContentExtractionMethod.Other, DateTimeOffset.UtcNow);

        Assert.IsNull(content.LanguageTag);
        Assert.IsNull(content.Extractor);
        Assert.IsNull(content.PageNumber);
    }

    [TestMethod]
    public void Constructor_RejectsEmptyProvisionIdentifier()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new DocumentProvisionContent(
            Guid.Empty, "Текст", DocumentContentExtractionMethod.Other, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void Constructor_RejectsEmptyText()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new DocumentProvisionContent(
            Guid.NewGuid(), " ", DocumentContentExtractionMethod.Other, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void Constructor_RejectsDefaultExtractionTime()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new DocumentProvisionContent(
            Guid.NewGuid(), "Текст", DocumentContentExtractionMethod.Other, default));
    }

    [TestMethod]
    public void Constructor_RejectsInvalidEnumAndPageNumber()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new DocumentProvisionContent(
            Guid.NewGuid(), "Текст", (DocumentContentExtractionMethod)999, DateTimeOffset.UtcNow));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new DocumentProvisionContent(
            Guid.NewGuid(), "Текст", DocumentContentExtractionMethod.Other, DateTimeOffset.UtcNow,
            pageNumber: 0));
    }
}
