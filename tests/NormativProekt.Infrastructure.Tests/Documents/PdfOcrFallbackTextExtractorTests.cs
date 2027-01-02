using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;
using NormativProekt.Infrastructure.Windows.Documents;

namespace NormativProekt.Infrastructure.Tests.Documents;

[TestClass]
public sealed class PdfOcrFallbackTextExtractorTests
{
    [TestMethod]
    public async Task ExtractAsync_OcrsOnlyPagesWithoutSelectableText_AndPreservesPageOrder()
    {
        var source = new FakeTextExtractor(new PdfTextExtractionResult(
            PdfTextExtractionStatus.Succeeded,
            new[] { "Selectable page one", string.Empty, "  " },
            "Fake PDF text",
            metadata: new PdfDocumentMetadata(
                "Title", null, null, null, null, null, null, null, false, 1.7, null)));
        var ocr = new FakePageOcr((_, indexes, dpi, languages, _) =>
        {
            CollectionAssert.AreEqual(new[] { 1, 2 }, indexes.ToArray());
            Assert.AreEqual(300, dpi);
            Assert.AreEqual("rus", languages);
            return new PdfOcrBatchResult(
                "Fake OCR",
                "1.2",
                languages,
                dpi,
                new[]
                {
                    new PdfOcrPageResult(1, "Recognized page two", 87.5f),
                    new PdfOcrPageResult(2, string.Empty, 0f)
                });
        });
        var extractor = new PdfOcrFallbackTextExtractor(source, ocr);
        await using var input = new MemoryStream(new byte[] { 1, 2, 3, 4 });
        input.Position = 2;

        var result = await extractor.ExtractAsync(input);

        Assert.AreEqual(PdfTextExtractionStatus.Succeeded, result.Status);
        Assert.AreEqual(3, result.PageCount);
        Assert.AreEqual("Selectable page one", result.PageTexts[0]);
        Assert.AreEqual("Recognized page two", result.PageTexts[1]);
        Assert.AreEqual(string.Empty, result.PageTexts[2]);
        Assert.AreEqual(1.7, result.Metadata!.PdfVersion);
        Assert.AreEqual("Fake OCR", result.OcrMetadata!.Engine);
        Assert.AreEqual(300, result.OcrMetadata.Dpi);
        Assert.AreEqual(2, result.OcrMetadata.Pages.Count);
        Assert.AreEqual(87.5f, result.OcrMetadata.Pages[0].MeanConfidence);
        Assert.AreEqual(1, ocr.CallCount);
        Assert.AreEqual(2L, input.Position, "The caller-owned stream position must be restored.");
    }

    [TestMethod]
    public async Task ExtractAsync_WhenAllPagesAreScanned_UsesOcrAndReturnsRecognizedText()
    {
        var source = new FakeTextExtractor(new PdfTextExtractionResult(
            PdfTextExtractionStatus.NoTextLayer,
            new[] { string.Empty, string.Empty },
            "Fake PDF text"));
        var ocr = new FakePageOcr((_, indexes, dpi, languages, _) =>
            new PdfOcrBatchResult(
                "Fake OCR", "1.2", languages, dpi,
                new[]
                {
                    new PdfOcrPageResult(indexes[0], "Первый распознанный лист", 90f),
                    new PdfOcrPageResult(indexes[1], "Второй распознанный лист", 88f)
                }));
        var extractor = new PdfOcrFallbackTextExtractor(source, ocr);
        await using var input = new MemoryStream(new byte[] { 7, 8, 9 });

        var result = await extractor.ExtractAsync(input);

        Assert.AreEqual(PdfTextExtractionStatus.Succeeded, result.Status);
        Assert.AreEqual(2, result.PageCount);
        StringAssert.Contains(result.Text, "Первый распознанный лист");
        StringAssert.Contains(result.Text, "Второй распознанный лист");
        Assert.IsNotNull(result.OcrMetadata);
    }

    [TestMethod]
    public async Task ExtractAsync_WhenOcrFindsNoText_ReturnsNoTextLayer()
    {
        var source = new FakeTextExtractor(new PdfTextExtractionResult(
            PdfTextExtractionStatus.NoTextLayer,
            new[] { string.Empty },
            "Fake PDF text"));
        var ocr = new FakePageOcr((_, indexes, dpi, languages, _) =>
            new PdfOcrBatchResult(
                "Fake OCR", "1.2", languages, dpi,
                new[] { new PdfOcrPageResult(indexes[0], string.Empty, 0f) }));
        var extractor = new PdfOcrFallbackTextExtractor(source, ocr);

        var result = await extractor.ExtractAsync(new MemoryStream(new byte[] { 1 }));

        Assert.AreEqual(PdfTextExtractionStatus.NoTextLayer, result.Status);
        Assert.AreEqual(1, result.PageCount);
        Assert.IsNotNull(result.OcrMetadata);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Diagnostic));
    }

    [TestMethod]
    public async Task ExtractAsync_WhenOcrFailsOnScannedPdf_ReturnsFailedAndKeepsPageCount()
    {
        var source = new FakeTextExtractor(new PdfTextExtractionResult(
            PdfTextExtractionStatus.NoTextLayer,
            new[] { string.Empty, string.Empty },
            "Fake PDF text"));
        var ocr = new FakePageOcr((_, _, _, _, _) => throw new InvalidOperationException("OCR engine unavailable"));
        var extractor = new PdfOcrFallbackTextExtractor(source, ocr);

        var result = await extractor.ExtractAsync(new MemoryStream(new byte[] { 1 }));

        Assert.AreEqual(PdfTextExtractionStatus.Failed, result.Status);
        Assert.AreEqual(2, result.PageCount);
        Assert.AreEqual(0, result.CharacterCount);
        StringAssert.Contains(result.Diagnostic!, "OCR engine unavailable");
        Assert.AreEqual(2, result.OcrMetadata!.Pages.Count);
    }

    [TestMethod]
    public async Task ExtractAsync_WhenOcrFailsOnMixedPdf_PreservesSelectablePagesAndReportsDiagnostic()
    {
        var source = new FakeTextExtractor(new PdfTextExtractionResult(
            PdfTextExtractionStatus.Succeeded,
            new[] { "Selectable legal text", string.Empty },
            "Fake PDF text"));
        var ocr = new FakePageOcr((_, _, _, _, _) => throw new InvalidOperationException("missing traineddata"));
        var extractor = new PdfOcrFallbackTextExtractor(source, ocr);

        var result = await extractor.ExtractAsync(new MemoryStream(new byte[] { 1 }));

        Assert.AreEqual(PdfTextExtractionStatus.Succeeded, result.Status);
        Assert.AreEqual("Selectable legal text", result.PageTexts[0]);
        Assert.AreEqual(string.Empty, result.PageTexts[1]);
        StringAssert.Contains(result.Diagnostic!, "missing traineddata");
        Assert.IsNotNull(result.OcrMetadata);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.OcrMetadata.Pages[0].Diagnostic));
    }

    [TestMethod]
    public async Task ExtractAsync_DoesNotInvokeOcrWhenEveryPageHasSelectableText()
    {
        var source = new FakeTextExtractor(new PdfTextExtractionResult(
            PdfTextExtractionStatus.Succeeded,
            new[] { "Page one", "Page two" },
            "Fake PDF text"));
        var ocr = new FakePageOcr((_, _, _, _, _) =>
            throw new AssertFailedException("OCR must not run for pages with selectable text."));
        var extractor = new PdfOcrFallbackTextExtractor(source, ocr);

        var result = await extractor.ExtractAsync(new MemoryStream(new byte[] { 1 }));

        Assert.AreEqual(PdfTextExtractionStatus.Succeeded, result.Status);
        Assert.AreEqual(0, ocr.CallCount);
        Assert.IsNull(result.OcrMetadata);
    }

    [TestMethod]
    public async Task ExtractAsync_PropagatesCancellationFromOcr()
    {
        var source = new FakeTextExtractor(new PdfTextExtractionResult(
            PdfTextExtractionStatus.NoTextLayer,
            new[] { string.Empty },
            "Fake PDF text"));
        var ocr = new FakePageOcr((_, _, _, _, _) => throw new OperationCanceledException());
        var extractor = new PdfOcrFallbackTextExtractor(source, ocr);

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(async () =>
            await extractor.ExtractAsync(new MemoryStream(new byte[] { 1 })));
    }

    private sealed class FakeTextExtractor(PdfTextExtractionResult result) : IPdfTextExtractor
    {
        public Task<PdfTextExtractionResult> ExtractAsync(
            Stream pdfContent,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(result);
        }
    }

    private sealed class FakePageOcr(
        Func<Stream, IReadOnlyList<int>, int, string, CancellationToken, PdfOcrBatchResult> recognize)
        : IPdfPageOcr
    {
        public int CallCount { get; private set; }

        public Task<PdfOcrBatchResult> RecognizePagesAsync(
            Stream pdfContent,
            IReadOnlyList<int> pageIndexes,
            int dpi,
            string languages,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(recognize(pdfContent, pageIndexes, dpi, languages, cancellationToken));
        }
    }
}
