using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Tests.Domain.Documents;

[TestClass]
public sealed class DocumentSourceTests
{
    [TestMethod]
    public void Constructor_NormalizesRetrievalTimeToUtc()
    {
        var retrievedAt = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.FromHours(3));

        var source = new DocumentSource(
            Guid.NewGuid(),
            "https://example.test/document",
            DocumentSourceType.Official,
            retrievedAt);

        Assert.AreEqual(TimeSpan.Zero, source.RetrievedAtUtc.Offset);
        Assert.AreEqual(retrievedAt.ToUniversalTime(), source.RetrievedAtUtc);
        Assert.AreEqual(SourceVerificationStatus.PendingReview, source.VerificationStatus);
    }

    [TestMethod]
    public void Constructor_PreservesProviderCode()
    {
        var source = new DocumentSource(
            Guid.NewGuid(), "provider-locator", DocumentSourceType.Official,
            DateTimeOffset.UtcNow, sourceCode: " provider-code ");

        Assert.AreEqual("provider-code", source.SourceCode);
    }

    [TestMethod]
    public void Constructor_RejectsBlankProviderCode()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            new DocumentSource(
                Guid.NewGuid(), "provider-locator", DocumentSourceType.Official,
                DateTimeOffset.UtcNow, sourceCode: " "));
    }

    [TestMethod]
    public void Constructor_NormalizesSha256ToLowercase()
    {
        var hash = new string('A', 64);

        var source = new DocumentSource(
            Guid.NewGuid(),
            "registry:document-1",
            DocumentSourceType.ProfessionalReferenceSystem,
            DateTimeOffset.UtcNow,
            hash,
            SourceVerificationStatus.Verified);

        Assert.AreEqual(new string('a', 64), source.ContentSha256);
        Assert.AreEqual(SourceVerificationStatus.Verified, source.VerificationStatus);
    }

    [TestMethod]
    public void HttpSourceRequiresManualVerificationUntilExplicitlyVerified()
    {
        var source = new DocumentSource(
            Guid.NewGuid(),
            "http://publication.pravo.gov.ru/File/Pdf",
            DocumentSourceType.Official,
            DateTimeOffset.UtcNow,
            acquisitionUri: new Uri("http://publication.pravo.gov.ru/File/Pdf"),
            transport: DocumentAcquisitionTransport.Http);

        Assert.IsTrue(source.IsUnprotectedTransport);
        Assert.IsTrue(source.RequiresManualVerification);
        Assert.AreEqual(SourceVerificationStatus.PendingReview, source.VerificationStatus);
    }

    [TestMethod]
    public void VerifiedHttpSourceRetainsUnprotectedTransportEvidence()
    {
        var source = new DocumentSource(
            Guid.NewGuid(),
            "http://publication.pravo.gov.ru/File/Pdf",
            DocumentSourceType.Official,
            DateTimeOffset.UtcNow,
            verificationStatus: SourceVerificationStatus.Verified,
            acquisitionUri: new Uri("http://publication.pravo.gov.ru/File/Pdf"),
            transport: DocumentAcquisitionTransport.Http);

        Assert.IsTrue(source.IsUnprotectedTransport);
        Assert.IsFalse(source.RequiresManualVerification);
    }

    [TestMethod]
    public void Constructor_RejectsInvalidSha256()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            new DocumentSource(
                Guid.NewGuid(),
                "source",
                DocumentSourceType.Other,
                DateTimeOffset.UtcNow,
                "not-a-sha256"));
    }

    [TestMethod]
    public void Constructor_RejectsMissingRetrievalTimestamp()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new DocumentSource(
                Guid.NewGuid(),
                "source",
                DocumentSourceType.Other,
                default));
    }

    [TestMethod]
    public void Constructor_RejectsEmptyEditionIdentifier()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            new DocumentSource(
                Guid.Empty,
                "source",
                DocumentSourceType.Other,
                DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void Constructor_RejectsMissingLocator()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            new DocumentSource(
                Guid.NewGuid(),
                " ",
                DocumentSourceType.Other,
                DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void Constructor_RejectsUnknownSourceType()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new DocumentSource(
                Guid.NewGuid(),
                "source",
                (DocumentSourceType)999,
                DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void Constructor_RejectsUnknownVerificationStatus()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new DocumentSource(
                Guid.NewGuid(),
                "source",
                DocumentSourceType.Other,
                DateTimeOffset.UtcNow,
                verificationStatus: (SourceVerificationStatus)999));
    }
}
