using NormativProekt.Core.Contracts;

namespace NormativProekt.Core.Tests.Contracts;

[TestClass]
public sealed class StoredDocumentFileTests
{
    [TestMethod]
    public void Constructor_StoresMetadataAndNormalizesHashAndTimestamp()
    {
        var id = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        var storedAt = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.FromHours(3));

        var file = new StoredDocumentFile(
            id,
            editionId,
            StoredDocumentFileKind.Original,
            " document.pdf ",
            " application/pdf ",
            1234,
            new string('A', 64),
            storedAt);

        Assert.AreEqual(id, file.Id);
        Assert.AreEqual(editionId, file.EditionId);
        Assert.AreEqual(StoredDocumentFileKind.Original, file.Kind);
        Assert.AreEqual("document.pdf", file.FileName);
        Assert.AreEqual("application/pdf", file.MediaType);
        Assert.AreEqual(1234L, file.Length);
        Assert.AreEqual(new string('a', 64), file.Sha256);
        Assert.AreEqual(storedAt.ToUniversalTime(), file.StoredAtUtc);
        Assert.AreEqual(TimeSpan.Zero, file.StoredAtUtc.Offset);
    }

    [TestMethod]
    public void Constructor_RejectsEmptyIdentifiers()
    {
        Assert.ThrowsExactly<ArgumentException>(() => Create(id: Guid.Empty));
        Assert.ThrowsExactly<ArgumentException>(() => Create(editionId: Guid.Empty));
    }

    [TestMethod]
    public void Constructor_RejectsInvalidKind()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            Create(kind: (StoredDocumentFileKind)999));
    }

    [TestMethod]
    public void Constructor_RejectsMissingOrPathBasedFileName()
    {
        Assert.ThrowsExactly<ArgumentException>(() => Create(fileName: " "));
        Assert.ThrowsExactly<ArgumentException>(() => Create(fileName: "../document.pdf"));
        Assert.ThrowsExactly<ArgumentException>(() => Create(fileName: @"folder\\document.pdf"));
    }

    [TestMethod]
    public void Constructor_RejectsMissingMediaType()
    {
        Assert.ThrowsExactly<ArgumentException>(() => Create(mediaType: " "));
    }

    [TestMethod]
    public void Constructor_RejectsNegativeLength()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Create(length: -1));
    }

    [TestMethod]
    public void Constructor_RejectsInvalidSha256()
    {
        Assert.ThrowsExactly<ArgumentException>(() => Create(sha256: "invalid"));
        Assert.ThrowsExactly<ArgumentNullException>(() => Create(sha256: null!));
    }

    [TestMethod]
    public void Constructor_RejectsDefaultTimestamp()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Create(storedAtUtc: DateTimeOffset.MinValue));
    }

    private static StoredDocumentFile Create(
        Guid? id = null,
        Guid? editionId = null,
        StoredDocumentFileKind kind = StoredDocumentFileKind.Derived,
        string fileName = "derived.txt",
        string mediaType = "text/plain",
        long length = 10,
        string sha256 = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
        DateTimeOffset? storedAtUtc = null) =>
        new(
            id ?? Guid.NewGuid(),
            editionId ?? Guid.NewGuid(),
            kind,
            fileName,
            mediaType,
            length,
            sha256,
            storedAtUtc ?? DateTimeOffset.UtcNow);
}
