using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Infrastructure.Windows.Sources;

/// <summary>
/// Read-only connector for documents officially published by the Russian Official
/// Internet Portal of Legal Information.
/// </summary>
/// <remarks>
/// The portal's public API is used only for discovery and retrieval of the published
/// original. Search results do not establish that an act is currently in force or
/// applicable to a particular project.
/// </remarks>
public sealed class PravoPublicationDocumentSource : IRegulatoryDocumentSource
{
    private static readonly Uri BaseUri = new("https://publication.pravo.gov.ru/");
    private static readonly int[] SupportedPageSizes = [10, 30, 100, 200];

    private readonly HttpClient _httpClient;

    public PravoPublicationDocumentSource(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;
    }

    public RegulatoryDocumentSourceInfo Info { get; } = new(
        "ru-pravo-publication",
        "Официальный интернет-портал правовой информации",
        DocumentSourceType.Official);

    public async Task<RegulatoryDocumentSearchResult> SearchAsync(
        RegulatoryDocumentSearchRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var apiPageSize = SupportedPageSizes.First(size => size >= request.PageSize);
        var (pageIndex, offset) = ReadContinuationToken(request);
        var query = Uri.EscapeDataString(request.Query);
        var uri = new Uri(
            BaseUri,
            $"api/Documents?Name={query}&PageSize={apiPageSize}&Index={pageIndex}");

        var payload = await GetJsonAsync(uri, cancellationToken);
        if (!payload.TryGetProperty("items", out var itemsElement) ||
            itemsElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("The legal information portal returned an invalid search response.");
        }

        var providerItems = itemsElement.EnumerateArray().ToArray();
        var hits = new List<RegulatoryDocumentSearchHit>();

        foreach (var item in providerItems.Skip(offset).Take(request.PageSize))
        {
            var eoNumber = GetString(item, "eoNumber");
            var title = GetString(item, "complexName")
                ?? GetString(item, "title")
                ?? GetString(item, "name");

            if (string.IsNullOrWhiteSpace(eoNumber) || string.IsNullOrWhiteSpace(title))
            {
                throw new InvalidDataException("The legal information portal returned a document without its publication number or title.");
            }

            var designation = GetString(item, "number");
            hits.Add(new RegulatoryDocumentSearchHit(
                new RegulatoryDocumentReference(Info.Code, eoNumber),
                title,
                string.IsNullOrWhiteSpace(designation) ? null : designation));
        }

        var totalPages = GetInt32(payload, "pagesTotalCount")
            ?? CalculateTotalPages(payload, apiPageSize, providerItems.Length, pageIndex);

        var nextOffset = offset + hits.Count;
        string? nextToken = null;

        if (nextOffset < providerItems.Length)
        {
            nextToken = CreateContinuationToken(request, pageIndex, nextOffset);
        }
        else if (providerItems.Length > 0 && pageIndex < totalPages)
        {
            nextToken = CreateContinuationToken(request, pageIndex + 1, 0);
        }

        return new RegulatoryDocumentSearchResult(hits, nextToken);
    }

    public async Task<RegulatoryDocumentDownload> DownloadAsync(
        RegulatoryDocumentReference reference,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reference);

        if (!string.Equals(reference.SourceCode, Info.Code, StringComparison.Ordinal))
        {
            throw new ArgumentException("The document reference belongs to a different source.", nameof(reference));
        }

        var eoNumber = reference.Locator;
        if (eoNumber.Length is < 8 or > 32 || eoNumber.Any(character => !char.IsAsciiDigit(character)))
        {
            throw new ArgumentException("The portal publication number is invalid.", nameof(reference));
        }

        var detailsUri = new Uri(
            BaseUri,
            $"api/Document?eoNumber={Uri.EscapeDataString(eoNumber)}");
        var details = await GetJsonAsync(detailsUri, cancellationToken);
        var expectedPdfLength = GetInt64(details, "pdfFileLength");

        if (expectedPdfLength is null or <= 0)
        {
            throw new InvalidOperationException("The portal does not provide a PDF original for this publication.");
        }

        var pdfUri = new Uri(
            BaseUri,
            $"File/Pdf?eoNumber={Uri.EscapeDataString(eoNumber)}");
        var response = await SendWithFallbackAsync(
            pdfUri,
            uri =>
            {
                var request = new HttpRequestMessage(HttpMethod.Get, uri);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/pdf"));
                return request;
            },
            cancellationToken);

        try
        {
            response.EnsureSuccessStatusCode();

            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (mediaType is not null &&
                !string.Equals(mediaType, "application/pdf", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(mediaType, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("The portal returned a file that is not identified as a PDF document.");
            }

            var content = await response.Content.ReadAsStreamAsync(cancellationToken);
            var ownedContent = new ResponseOwnedStream(content, response);
            var contentLength = response.Content.Headers.ContentLength ?? expectedPdfLength.Value;
            var sourceUri = response.RequestMessage?.RequestUri ?? pdfUri;

            return new RegulatoryDocumentDownload(
                ownedContent,
                $"{eoNumber}.pdf",
                mediaType ?? "application/pdf",
                contentLength,
                sourceUri,
                GetTransport(sourceUri));
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private async Task<JsonElement> GetJsonAsync(Uri uri, CancellationToken cancellationToken)
    {
        using var response = await SendWithFallbackAsync(
            uri,
            requestUri =>
            {
                var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                return request;
            },
            cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(
            stream,
            cancellationToken: cancellationToken);

        return document.RootElement.Clone();
    }

    private async Task<HttpResponseMessage> SendWithFallbackAsync(
        Uri secureUri,
        Func<Uri, HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
    {
        try
        {
            return await SendAndValidateAsync(secureUri, secureUri, requestFactory, cancellationToken);
        }
        catch (HttpRequestException) when (!cancellationToken.IsCancellationRequested)
        {
            // HTTP status errors are checked by the caller and do not enter this fallback.
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // A timeout may use TaskCanceledException; caller cancellation is never retried.
        }
        catch (IOException) when (!cancellationToken.IsCancellationRequested)
        {
            // Transport-level I/O failure before response headers.
        }

        var insecureUri = new UriBuilder(secureUri)
        {
            Scheme = Uri.UriSchemeHttp,
            Port = -1
        }.Uri;

        return await SendAndValidateAsync(insecureUri, insecureUri, requestFactory, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAndValidateAsync(
        Uri requestUri,
        Uri originalUri,
        Func<Uri, HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
    {
        using var request = requestFactory(requestUri);
        var response = await _httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        try
        {
            // Custom handlers used by tests may not populate RequestMessage.
            // Preserve the actual URI used for this request so transport provenance
            // cannot incorrectly fall back to the original HTTPS URI.
            response.RequestMessage ??= request;

            var finalUri = response.RequestMessage.RequestUri ?? requestUri;
            if (!string.Equals(finalUri.Host, BaseUri.Host, StringComparison.OrdinalIgnoreCase) ||
                !finalUri.IsDefaultPort ||
                !string.IsNullOrEmpty(finalUri.UserInfo) ||
                (finalUri.Scheme != Uri.UriSchemeHttps && finalUri.Scheme != Uri.UriSchemeHttp))
            {
                throw new InvalidOperationException("The portal redirected the request outside its approved origin.");
            }

            if (originalUri.Scheme == Uri.UriSchemeHttps && finalUri.Scheme != Uri.UriSchemeHttps)
            {
                throw new InvalidOperationException("The portal attempted an automatic HTTPS-to-HTTP downgrade.");
            }

            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private static DocumentAcquisitionTransport GetTransport(Uri uri) =>
        uri.Scheme switch
        {
            "https" => DocumentAcquisitionTransport.Https,
            "http" => DocumentAcquisitionTransport.Http,
            _ => throw new InvalidDataException("The portal returned an unsupported transport scheme.")
        };

    private static int CalculateTotalPages(
        JsonElement payload,
        int apiPageSize,
        int currentItemCount,
        int currentPage)
    {
        var totalItems = GetInt32(payload, "itemsTotalCount");
        if (totalItems is not null)
        {
            return (int)Math.Ceiling(totalItems.Value / (double)apiPageSize);
        }

        return currentItemCount == apiPageSize ? currentPage + 1 : currentPage;
    }

    private static (int PageIndex, int Offset) ReadContinuationToken(
        RegulatoryDocumentSearchRequest request)
    {
        if (request.ContinuationToken is null)
        {
            return (1, 0);
        }

        try
        {
            var token = Encoding.UTF8.GetString(
                Convert.FromBase64String(request.ContinuationToken));
            var parts = token.Split('|');

            if (parts.Length != 4 ||
                !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var pageIndex) ||
                !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var offset) ||
                !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var pageSize) ||
                pageIndex < 1 ||
                offset < 0 ||
                pageSize != request.PageSize ||
                !string.Equals(parts[3], GetQueryHash(request.Query), StringComparison.Ordinal))
            {
                throw new ArgumentException("The continuation token does not match this search request.", nameof(request));
            }

            return (pageIndex, offset);
        }
        catch (FormatException exception)
        {
            throw new ArgumentException("The continuation token is invalid.", nameof(request), exception);
        }
    }

    private static string CreateContinuationToken(
        RegulatoryDocumentSearchRequest request,
        int pageIndex,
        int offset)
    {
        var value = string.Join(
            '|',
            pageIndex.ToString(CultureInfo.InvariantCulture),
            offset.ToString(CultureInfo.InvariantCulture),
            request.PageSize.ToString(CultureInfo.InvariantCulture),
            GetQueryHash(request.Query));

        return Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
    }

    private static string GetQueryHash(string query) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(query)));

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
    }

    private static int? GetInt32(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
        {
            return number;
        }

        return value.ValueKind == JsonValueKind.String &&
            int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number)
                ? number
                : null;
    }

    private static long? GetInt64(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number))
        {
            return number;
        }

        return value.ValueKind == JsonValueKind.String &&
            long.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number)
                ? number
                : null;
    }

    private sealed class ResponseOwnedStream(Stream inner, HttpResponseMessage response) : Stream
    {
        private HttpResponseMessage? _response = response;

        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => inner.Length;

        public override long Position
        {
            get => inner.Position;
            set => inner.Position = value;
        }

        public override void Flush() => inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) =>
            inner.Read(buffer, offset, count);

        public override int Read(Span<byte> buffer) => inner.Read(buffer);

        public override Task<int> ReadAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken) =>
            inner.ReadAsync(buffer, offset, count, cancellationToken);

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default) =>
            inner.ReadAsync(buffer, cancellationToken);

        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

        public override void SetLength(long value) => inner.SetLength(value);

        public override void Write(byte[] buffer, int offset, int count) =>
            inner.Write(buffer, offset, count);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
                Interlocked.Exchange(ref _response, null)?.Dispose();
            }

            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            await inner.DisposeAsync().ConfigureAwait(false);
            Interlocked.Exchange(ref _response, null)?.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
