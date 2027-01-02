namespace NormativProekt.Core.Contracts;

using NormativProekt.Core.Domain.Documents;

/// <summary>
/// Describes one external provider that can search for and retrieve normative documents.
/// This is a technical connector description, not the provenance record stored for an edition.
/// </summary>
public sealed record RegulatoryDocumentSourceInfo
{
    public RegulatoryDocumentSourceInfo(
        string code,
        string name,
        DocumentSourceType sourceType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (!Enum.IsDefined(sourceType))
        {
            throw new ArgumentOutOfRangeException(nameof(sourceType));
        }

        Code = code.Trim();
        Name = name.Trim();
        SourceType = sourceType;
    }

    /// <summary>A stable provider code, unique among registered source connectors.</summary>
    public string Code { get; }

    public string Name { get; }

    public DocumentSourceType SourceType { get; }
}

/// <summary>
/// Opaque address of a document within one provider.
/// The locator may be a URL, registry key or provider-specific identifier.
/// </summary>
public sealed record RegulatoryDocumentReference
{
    public RegulatoryDocumentReference(string sourceCode, string locator)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(locator);

        SourceCode = sourceCode.Trim();
        Locator = locator.Trim();
    }

    public string SourceCode { get; }

    public string Locator { get; }
}

/// <summary>
/// A provider-neutral text search request. Continuation tokens are opaque to the caller.
/// </summary>
public sealed record RegulatoryDocumentSearchRequest
{
    public RegulatoryDocumentSearchRequest(
        string query,
        int pageSize = 50,
        string? continuationToken = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);

        if (pageSize is < 1 or > 200)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize), "Page size must be between 1 and 200.");
        }

        if (continuationToken is not null && string.IsNullOrWhiteSpace(continuationToken))
        {
            throw new ArgumentException("Continuation token cannot be empty or whitespace.", nameof(continuationToken));
        }

        Query = query.Trim();
        PageSize = pageSize;
        ContinuationToken = continuationToken?.Trim();
    }

    public string Query { get; }

    public int PageSize { get; }

    public string? ContinuationToken { get; }
}

/// <summary>
/// A search result item. Metadata is descriptive only and does not establish legal validity
/// or verification of the document.
/// </summary>
public sealed record RegulatoryDocumentSearchHit
{
    public RegulatoryDocumentSearchHit(
        RegulatoryDocumentReference reference,
        string title,
        string? designation = null)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        if (designation is not null && string.IsNullOrWhiteSpace(designation))
        {
            throw new ArgumentException("Designation cannot be empty or whitespace.", nameof(designation));
        }

        Reference = reference;
        Title = title.Trim();
        Designation = designation?.Trim();
    }

    public RegulatoryDocumentReference Reference { get; }

    public string Title { get; }

    public string? Designation { get; }
}

/// <summary>
/// One page of provider search results. The returned collection is a defensive read-only copy.
/// </summary>
public sealed class RegulatoryDocumentSearchResult
{
    public RegulatoryDocumentSearchResult(
        IEnumerable<RegulatoryDocumentSearchHit> items,
        string? continuationToken = null)
    {
        ArgumentNullException.ThrowIfNull(items);

        if (continuationToken is not null && string.IsNullOrWhiteSpace(continuationToken))
        {
            throw new ArgumentException("Continuation token cannot be empty or whitespace.", nameof(continuationToken));
        }

        var copy = items.ToArray();
        if (copy.Any(item => item is null))
        {
            throw new ArgumentException("Search results cannot contain null items.", nameof(items));
        }

        Items = Array.AsReadOnly(copy);
        ContinuationToken = continuationToken?.Trim();
    }

    public IReadOnlyList<RegulatoryDocumentSearchHit> Items { get; }

    public string? ContinuationToken { get; }
}

/// <summary>
/// Downloaded original document content. The caller owns and must dispose Content.
/// The source adapter must not silently transform the downloaded bytes.
/// </summary>
public sealed record RegulatoryDocumentDownload
{
    public RegulatoryDocumentDownload(
        Stream content,
        string fileName,
        string mediaType,
        long? contentLength = null,
        Uri? sourceUri = null,
        DocumentAcquisitionTransport? transport = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!content.CanRead)
        {
            throw new ArgumentException("Content stream must be readable.", nameof(content));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (fileName.IndexOfAny(['/', '\\']) >= 0 || fileName is "." or "..")
        {
            throw new ArgumentException("File name must not contain a directory path.", nameof(fileName));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(mediaType);

        if (contentLength is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(contentLength));
        }

        if ((sourceUri is null) != (transport is null))
        {
            throw new ArgumentException("Source URI and acquisition transport must be provided together.");
        }

        if (sourceUri is not null)
        {
            if (!sourceUri.IsAbsoluteUri)
            {
                throw new ArgumentException("Source URI must be absolute.", nameof(sourceUri));
            }

            var expectedScheme = transport switch
            {
                DocumentAcquisitionTransport.Https => Uri.UriSchemeHttps,
                DocumentAcquisitionTransport.Http => Uri.UriSchemeHttp,
                _ => throw new ArgumentOutOfRangeException(nameof(transport))
            };

            if (!string.Equals(sourceUri.Scheme, expectedScheme, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("The acquisition transport does not match the source URI scheme.", nameof(transport));
            }
        }

        Content = content;
        FileName = fileName.Trim();
        MediaType = mediaType.Trim();
        ContentLength = contentLength;
        SourceUri = sourceUri;
        Transport = transport;
    }

    public Stream Content { get; }

    public string FileName { get; }

    public string MediaType { get; }

    public long? ContentLength { get; }

    public Uri? SourceUri { get; }

    public DocumentAcquisitionTransport? Transport { get; }

    public bool RequiresManualVerification => Transport == DocumentAcquisitionTransport.Http;
}

/// <summary>
/// Platform-independent contract for a connector to an external normative-document source.
/// Implementations belong to platform infrastructure; Core contains no HTTP, browser or
/// source-specific protocol code.
/// </summary>
/// <remarks>
/// Search results and provider references are discovery data only. They do not prove that a
/// document is official, current or legally applicable. The caller must persist provenance
/// separately and perform the required verification. A connector must reject references whose
/// SourceCode does not match its own Info.Code.
/// </remarks>
public interface IRegulatoryDocumentSource
{
    RegulatoryDocumentSourceInfo Info { get; }

    Task<RegulatoryDocumentSearchResult> SearchAsync(
        RegulatoryDocumentSearchRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads the original representation addressed by a reference returned by this source.
    /// The caller owns and must dispose the returned content stream.
    /// </summary>
    Task<RegulatoryDocumentDownload> DownloadAsync(
        RegulatoryDocumentReference reference,
        CancellationToken cancellationToken = default);
}
