using System.Net;
using System.Net.Http.Headers;
using System.Text;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;
using NormativProekt.Infrastructure.Windows.Sources;

namespace NormativProekt.Infrastructure.Tests.Sources;

[TestClass]
public sealed class PravoPublicationDocumentSourceTests
{
    private const string PublicationNumber = "0001202606250037";

    [TestMethod]
    public void Info_IdentifiesOfficialRussianLegalInformationPortal()
    {
        using var client = new HttpClient(new StubHttpMessageHandler(_ =>
            throw new AssertFailedException("No HTTP request was expected.")));
        var source = new PravoPublicationDocumentSource(client);

        Assert.AreEqual("ru-pravo-publication", source.Info.Code);
        Assert.AreEqual("Официальный интернет-портал правовой информации", source.Info.Name);
        Assert.AreEqual(DocumentSourceType.Official, source.Info.SourceType);
    }

    [TestMethod]
    public async Task SearchAsync_MapsPortalItemsAndKeepsProviderPublicationNumber()
    {
        var handler = new StubHttpMessageHandler(request =>
        {
            Assert.AreEqual("https", request.RequestUri!.Scheme);
            Assert.AreEqual("/api/Documents", request.RequestUri.AbsolutePath);
            StringAssert.Contains(request.RequestUri.Query, "Name=%D0%9F%D0%BE%D1%81%D1%82%D0%B0%D0%BD%D0%BE%D0%B2%D0%BB%D0%B5%D0%BD%D0%B8%D0%B5");
            StringAssert.Contains(request.RequestUri.Query, "PageSize=10");
            StringAssert.Contains(request.RequestUri.Query, "Index=1");

            return JsonResponse("""
                {
                  "items": [
                    {
                      "eoNumber": "0001202606250037",
                      "complexName": "Постановление Правительства Российской Федерации от 15.06.2026 № 741",
                      "number": "741",
                      "documentDate": "2026-06-15",
                      "publishDateShort": "2026-06-25"
                    }
                  ],
                  "itemsTotalCount": 1,
                  "itemsPerPage": 10,
                  "currentPage": 1,
                  "pagesTotalCount": 1
                }
                """);
        });

        using var client = new HttpClient(handler);
        var source = new PravoPublicationDocumentSource(client);

        var result = await source.SearchAsync(
            new RegulatoryDocumentSearchRequest("Постановление", pageSize: 1));

        Assert.AreEqual(1, result.Items.Count);
        Assert.AreEqual(
            "Постановление Правительства Российской Федерации от 15.06.2026 № 741",
            result.Items[0].Title);
        Assert.AreEqual("741", result.Items[0].Designation);
        Assert.AreEqual(source.Info.Code, result.Items[0].Reference.SourceCode);
        Assert.AreEqual(PublicationNumber, result.Items[0].Reference.Locator);
        Assert.IsNull(result.ContinuationToken);
    }

    [TestMethod]
    public async Task SearchAsync_UsesOpaqueContinuationTokenWithoutSkippingProviderPageItems()
    {
        var callCount = 0;
        var handler = new StubHttpMessageHandler(request =>
        {
            callCount++;
            Assert.AreEqual("/api/Documents", request.RequestUri!.AbsolutePath);
            StringAssert.Contains(request.RequestUri.Query, "PageSize=10");
            StringAssert.Contains(request.RequestUri.Query, "Index=1");

            return JsonResponse("""
                {
                  "items": [
                    { "eoNumber": "0001202606250037", "complexName": "Первый акт", "number": "1" },
                    { "eoNumber": "0001202606250038", "complexName": "Второй акт", "number": "2" }
                  ],
                  "itemsTotalCount": 2,
                  "itemsPerPage": 10,
                  "currentPage": 1,
                  "pagesTotalCount": 1
                }
                """);
        });

        using var client = new HttpClient(handler);
        var source = new PravoPublicationDocumentSource(client);

        var firstPage = await source.SearchAsync(
            new RegulatoryDocumentSearchRequest("акт", pageSize: 1));

        Assert.AreEqual("Первый акт", firstPage.Items.Single().Title);
        Assert.IsNotNull(firstPage.ContinuationToken);

        var secondPage = await source.SearchAsync(
            new RegulatoryDocumentSearchRequest(
                "акт",
                pageSize: 1,
                continuationToken: firstPage.ContinuationToken));

        Assert.AreEqual("Второй акт", secondPage.Items.Single().Title);
        Assert.IsNull(secondPage.ContinuationToken);
        Assert.AreEqual(2, callCount);
    }

    [TestMethod]
    public async Task SearchAsync_RejectsContinuationTokenForDifferentQuery()
    {
        using var client = new HttpClient(new StubHttpMessageHandler(_ =>
            throw new AssertFailedException("The invalid continuation token must be rejected before HTTP.")));
        var source = new PravoPublicationDocumentSource(client);

        var token = Convert.ToBase64String(Encoding.UTF8.GetBytes(
            "1|1|1|" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("other"u8))));

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            source.SearchAsync(new RegulatoryDocumentSearchRequest(
                "requested",
                pageSize: 1,
                continuationToken: token)));
    }

    [TestMethod]
    public async Task DownloadAsync_ReturnsOriginalPdfStreamAndDisposesResponseWithStream()
    {
        var callCount = 0;
        var handler = new StubHttpMessageHandler(request =>
        {
            callCount++;

            if (callCount == 1)
            {
                Assert.AreEqual("/api/Document", request.RequestUri!.AbsolutePath);
                StringAssert.Contains(request.RequestUri.Query, $"eoNumber={PublicationNumber}");
                return JsonResponse("""{ "pdfFileLength": 8 }""");
            }

            Assert.AreEqual("/File/Pdf", request.RequestUri!.AbsolutePath);
            StringAssert.Contains(request.RequestUri.Query, $"eoNumber={PublicationNumber}");

            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent("%PDF-1.7"u8.ToArray())
            };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            return response;
        });

        using var client = new HttpClient(handler);
        var source = new PravoPublicationDocumentSource(client);

        var download = await source.DownloadAsync(
            new RegulatoryDocumentReference(source.Info.Code, PublicationNumber));

        Assert.AreEqual($"{PublicationNumber}.pdf", download.FileName);
        Assert.AreEqual("application/pdf", download.MediaType);
        Assert.AreEqual(8L, download.ContentLength);

        await using (download.Content)
        using (var output = new MemoryStream())
        {
            await download.Content.CopyToAsync(output);
            CollectionAssert.AreEqual("%PDF-1.7"u8.ToArray(), output.ToArray());
        }

        Assert.AreEqual(2, callCount);
    }

    [TestMethod]
    public async Task SearchAsync_FallsBackToHttpAfterHttpsTransportFailure()
    {
        var schemes = new List<string>();
        var handler = new StubHttpMessageHandler(request =>
        {
            schemes.Add(request.RequestUri!.Scheme);
            if (request.RequestUri.Scheme == Uri.UriSchemeHttps)
                throw new HttpRequestException("Simulated TLS handshake failure.");

            return JsonResponse("""
                {
                  "items": [
                    { "eoNumber": "0001202606250037", "complexName": "Найденный акт", "number": "1" }
                  ],
                  "itemsTotalCount": 1,
                  "itemsPerPage": 10,
                  "currentPage": 1,
                  "pagesTotalCount": 1
                }
                """);
        });

        using var client = new HttpClient(handler);
        var source = new PravoPublicationDocumentSource(client);
        var result = await source.SearchAsync(new RegulatoryDocumentSearchRequest("акт", 1));

        Assert.AreEqual("Найденный акт", result.Items.Single().Title);
        CollectionAssert.AreEqual(new[] { "https", "http" }, schemes);
    }

    [TestMethod]
    public async Task SearchAsync_DoesNotFallbackForForbiddenHttpStatus()
    {
        var callCount = 0;
        var handler = new StubHttpMessageHandler(_ =>
        {
            callCount++;
            return new HttpResponseMessage(HttpStatusCode.Forbidden);
        });

        using var client = new HttpClient(handler);
        var source = new PravoPublicationDocumentSource(client);
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
            source.SearchAsync(new RegulatoryDocumentSearchRequest("акт", 1)));

        Assert.AreEqual(1, callCount);
    }

    [TestMethod]
    public async Task DownloadAsync_UsesHttpFallbackAndMarksUnprotectedOriginal()
    {
        var requests = new List<string>();
        var handler = new StubHttpMessageHandler(request =>
        {
            var uri = request.RequestUri!;
            requests.Add($"{uri.Scheme}:{uri.AbsolutePath}");
            if (uri.Scheme == Uri.UriSchemeHttps)
                throw new HttpRequestException("Simulated TLS handshake failure.");

            if (uri.AbsolutePath == "/api/Document")
                return JsonResponse("""{ "pdfFileLength": 8 }""");

            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent("%PDF-1.7"u8.ToArray())
            };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            return response;
        });

        using var client = new HttpClient(handler);
        var source = new PravoPublicationDocumentSource(client);
        var download = await source.DownloadAsync(
            new RegulatoryDocumentReference(source.Info.Code, PublicationNumber));

        Assert.AreEqual(DocumentAcquisitionTransport.Http, download.Transport);
        Assert.AreEqual("http", download.SourceUri!.Scheme);
        Assert.IsTrue(download.RequiresManualVerification);
        CollectionAssert.AreEqual(
            new[] { "https:/api/Document", "http:/api/Document", "https:/File/Pdf", "http:/File/Pdf" },
            requests);
        await download.Content.DisposeAsync();
    }

    [TestMethod]
    public async Task DownloadAsync_RejectsReferenceFromAnotherSourceWithoutHttp()
    {
        using var client = new HttpClient(new StubHttpMessageHandler(_ =>
            throw new AssertFailedException("A foreign reference must be rejected before HTTP.")));
        var source = new PravoPublicationDocumentSource(client);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            source.DownloadAsync(new RegulatoryDocumentReference("another-source", PublicationNumber)));
    }

    [TestMethod]
    public async Task DownloadAsync_RejectsPublicationWithoutPdfOriginal()
    {
        var handler = new StubHttpMessageHandler(_ =>
            JsonResponse("""{ "pdfFileLength": 0 }"""));
        using var client = new HttpClient(handler);
        var source = new PravoPublicationDocumentSource(client);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            source.DownloadAsync(new RegulatoryDocumentReference(source.Info.Code, PublicationNumber)));
    }

    [TestMethod]
    public async Task DownloadAsync_RejectsInvalidPublicationNumber()
    {
        using var client = new HttpClient(new StubHttpMessageHandler(_ =>
            throw new AssertFailedException("An invalid publication number must be rejected before HTTP.")));
        var source = new PravoPublicationDocumentSource(client);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            source.DownloadAsync(new RegulatoryDocumentReference(source.Info.Code, "../document")));
    }

    private static HttpResponseMessage JsonResponse(string json)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

        return response;
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
