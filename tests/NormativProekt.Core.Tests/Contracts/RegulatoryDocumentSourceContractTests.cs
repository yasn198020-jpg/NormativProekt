using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Tests.Contracts;

[TestClass]
public sealed class RegulatoryDocumentSourceContractTests
{
    [TestMethod]
    public void SourceInfo_TrimsValuesAndKeepsSourceType()
    {
        var info = new RegulatoryDocumentSourceInfo(
            "  official-register  ",
            "  Official register  ",
            DocumentSourceType.Official);

        Assert.AreEqual("official-register", info.Code);
        Assert.AreEqual("Official register", info.Name);
        Assert.AreEqual(DocumentSourceType.Official, info.SourceType);
    }

    [TestMethod]
    public void SourceInfo_RejectsMissingCodeOrName()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            new RegulatoryDocumentSourceInfo(" ", "Name", DocumentSourceType.Official));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new RegulatoryDocumentSourceInfo("code", " ", DocumentSourceType.Official));
    }

    [TestMethod]
    public void SourceInfo_RejectsUnknownSourceType()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new RegulatoryDocumentSourceInfo("code", "Name", (DocumentSourceType)999));
    }

    [TestMethod]
    public void Reference_TrimsOpaqueProviderAddress()
    {
        var reference = new RegulatoryDocumentReference(" provider ", " registry:item-42 ");

        Assert.AreEqual("provider", reference.SourceCode);
        Assert.AreEqual("registry:item-42", reference.Locator);
    }

    [TestMethod]
    public void SearchRequest_UsesDefaultPageSizeAndTrimsQuery()
    {
        var request = new RegulatoryDocumentSearchRequest("  СП 42.13330  ");

        Assert.AreEqual("СП 42.13330", request.Query);
        Assert.AreEqual(50, request.PageSize);
        Assert.IsNull(request.ContinuationToken);
    }

    [TestMethod]
    public void SearchRequest_PreservesPagingInformation()
    {
        var request = new RegulatoryDocumentSearchRequest("парковки", 25, " next-page ");

        Assert.AreEqual(25, request.PageSize);
        Assert.AreEqual("next-page", request.ContinuationToken);
    }

    [TestMethod]
    public void SearchRequest_RejectsInvalidQueryAndPageSize()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new RegulatoryDocumentSearchRequest(" "));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new RegulatoryDocumentSearchRequest("query", 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new RegulatoryDocumentSearchRequest("query", 201));
        Assert.ThrowsExactly<ArgumentException>(() => new RegulatoryDocumentSearchRequest("query", continuationToken: " "));
    }

    [TestMethod]
    public void SearchHit_RequiresReferenceAndTitle()
    {
        var reference = new RegulatoryDocumentReference("provider", "doc:1");

        Assert.ThrowsExactly<ArgumentNullException>(() =>
            new RegulatoryDocumentSearchHit(null!, "Title"));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new RegulatoryDocumentSearchHit(reference, " "));
    }

    [TestMethod]
    public void SearchResult_CopiesItemsAndExposesReadOnlyCollection()
    {
        var hit = new RegulatoryDocumentSearchHit(
            new RegulatoryDocumentReference("provider", "doc:1"),
            "Document");
        var sourceItems = new List<RegulatoryDocumentSearchHit> { hit };
        var result = new RegulatoryDocumentSearchResult(sourceItems, "next");

        sourceItems.Clear();

        Assert.AreEqual(1, result.Items.Count);
        Assert.AreSame(hit, result.Items[0]);
        Assert.AreEqual("next", result.ContinuationToken);
        Assert.ThrowsExactly<NotSupportedException>(() =>
            ((IList<RegulatoryDocumentSearchHit>)result.Items).Add(hit));
    }

    [TestMethod]
    public void SearchResult_RejectsNullCollectionOrNullItem()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() =>
            new RegulatoryDocumentSearchResult(null!));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new RegulatoryDocumentSearchResult(new RegulatoryDocumentSearchHit[] { null! }));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new RegulatoryDocumentSearchResult([], " "));
    }

    [TestMethod]
    public void Download_PreservesReadableStreamAndMetadata()
    {
        using var stream = new MemoryStream([1, 2, 3]);

        var download = new RegulatoryDocumentDownload(
            stream,
            "document.pdf",
            " application/pdf ",
            3);

        Assert.AreSame(stream, download.Content);
        Assert.AreEqual("document.pdf", download.FileName);
        Assert.AreEqual("application/pdf", download.MediaType);
        Assert.AreEqual(3L, download.ContentLength);
        Assert.IsTrue(download.Content.CanRead);
    }

    [TestMethod]
    public void Download_RecordsHttpTransportAndRequiresManualVerification()
    {
        using var stream = new MemoryStream([1]);
        var download = new RegulatoryDocumentDownload(
            stream, "document.pdf", "application/pdf", 1,
            new Uri("http://publication.pravo.gov.ru/File/Pdf"),
            DocumentAcquisitionTransport.Http);

        Assert.AreEqual(DocumentAcquisitionTransport.Http, download.Transport);
        Assert.AreEqual("http", download.SourceUri!.Scheme);
        Assert.IsTrue(download.RequiresManualVerification);
    }

    [TestMethod]
    public void Download_RejectsTransportThatDoesNotMatchSourceUri()
    {
        using var stream = new MemoryStream([1]);
        Assert.ThrowsExactly<ArgumentException>(() =>
            new RegulatoryDocumentDownload(
                stream, "document.pdf", "application/pdf", 1,
                new Uri("http://example.test/document"),
                DocumentAcquisitionTransport.Https));
    }

    [TestMethod]
    public void Download_RejectsInvalidStreamOrMetadata()
    {
        using var unreadable = new MemoryStream([1, 2, 3]);
        unreadable.Dispose();

        Assert.ThrowsExactly<ArgumentNullException>(() =>
            new RegulatoryDocumentDownload(null!, "file.pdf", "application/pdf"));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new RegulatoryDocumentDownload(unreadable, "file.pdf", "application/pdf"));
        using var stream = new MemoryStream();
        Assert.ThrowsExactly<ArgumentException>(() =>
            new RegulatoryDocumentDownload(stream, "../file.pdf", "application/pdf"));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new RegulatoryDocumentDownload(stream, "file.pdf", " "));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new RegulatoryDocumentDownload(stream, "file.pdf", "application/pdf", -1));
    }
}
