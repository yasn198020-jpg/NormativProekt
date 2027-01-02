using System.Globalization;
using System.Text;
using NormativProekt.Core.Domain.Documents;
using NormativProekt.Infrastructure.Windows.Documents;

namespace NormativProekt.Infrastructure.Tests.Documents;

[TestClass]
public sealed class PdfPigTextExtractorTests
{
    [TestMethod]
    public async Task ExtractAsync_ExtractsSelectableTextAndPreservesPageBoundaries()
    {
        var extractor = new PdfPigTextExtractor();
        await using var input = new MemoryStream(CreatePdf(
            "Parking requirements",
            "Minimum number of spaces"));

        var result = await extractor.ExtractAsync(input);

        Assert.AreEqual(PdfTextExtractionStatus.Succeeded, result.Status);
        Assert.AreEqual(2, result.PageCount);
        Assert.AreEqual(2, result.PageTexts.Count);
        StringAssert.Contains(result.PageTexts[0], "Parking requirements");
        StringAssert.Contains(result.PageTexts[1], "Minimum number of spaces");
        StringAssert.Contains(result.Text, "\f");
        Assert.AreEqual(result.Text.Length, result.CharacterCount);
        Assert.AreEqual(PdfPigTextExtractor.ExtractorName, result.Extractor);
        Assert.IsTrue(input.CanRead, "The extractor must not dispose the caller-owned stream.");
    }

    [TestMethod]
    public async Task ExtractAsync_ReturnsNoTextLayerInsteadOfSuccessfulEmptyText()
    {
        var extractor = new PdfPigTextExtractor();
        await using var input = new MemoryStream(CreatePdf(string.Empty));

        var result = await extractor.ExtractAsync(input);

        Assert.AreEqual(PdfTextExtractionStatus.NoTextLayer, result.Status);
        Assert.AreEqual(1, result.PageCount);
        Assert.AreEqual(0, result.CharacterCount);
        Assert.AreEqual(string.Empty, result.Text);
        StringAssert.Contains(result.Diagnostic!, "OCR");
    }

    [TestMethod]
    public async Task ExtractAsync_ReturnsFailedForMalformedPdf()
    {
        var extractor = new PdfPigTextExtractor();
        await using var input = new MemoryStream(Encoding.ASCII.GetBytes("not a PDF"));

        var result = await extractor.ExtractAsync(input);

        Assert.AreEqual(PdfTextExtractionStatus.Failed, result.Status);
        Assert.AreEqual(0, result.PageCount);
        Assert.AreEqual(0, result.CharacterCount);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Diagnostic));
    }

    [TestMethod]
    public async Task ExtractAsync_ObservesCancellationBeforeOpeningPdf()
    {
        var extractor = new PdfPigTextExtractor();
        await using var input = new MemoryStream(CreatePdf("Cancellation test"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await AssertThrowsAsync<OperationCanceledException>(
            () => extractor.ExtractAsync(input, cancellation.Token));
    }

    [TestMethod]
    public async Task ExtractAsync_RejectsUnreadableStream()
    {
        var extractor = new PdfPigTextExtractor();
        await using var input = new MemoryStream(CreatePdf("Unreadable test"));
        input.Dispose();

        await AssertThrowsAsync<ArgumentException>(
            () => extractor.ExtractAsync(input));
    }

    private static async Task AssertThrowsAsync<TException>(Func<Task> action)
        where TException : Exception
    {
        try
        {
            await action();
        }
        catch (TException)
        {
            return;
        }

        Assert.Fail($"Expected exception of type {typeof(TException).Name}.");
    }

    private static byte[] CreatePdf(params string[] pageTexts)
    {
        if (pageTexts.Length == 0)
        {
            throw new ArgumentException("At least one page is required.", nameof(pageTexts));
        }

        var objects = new List<(int Id, string Body)>
        {
            (1, "<< /Type /Catalog /Pages 2 0 R >>")
        };

        var pageIds = Enumerable.Range(0, pageTexts.Length)
            .Select(index => 3 + index)
            .ToArray();
        var contentIds = Enumerable.Range(0, pageTexts.Length)
            .Select(index => 3 + pageTexts.Length + index)
            .ToArray();
        var fontId = 3 + (2 * pageTexts.Length);

        objects.Add((2,
            $"<< /Type /Pages /Kids [{string.Join(" ", pageIds.Select(id => $"{id} 0 R"))}] /Count {pageTexts.Length} >>"));

        for (var index = 0; index < pageTexts.Length; index++)
        {
            objects.Add((pageIds[index],
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] " +
                $"/Resources << /Font << /F1 {fontId} 0 R >> >> /Contents {contentIds[index]} 0 R >>"));

            var escapedText = EscapePdfString(pageTexts[index]);
            var commands = string.IsNullOrEmpty(escapedText)
                ? string.Empty
                : $"BT /F1 12 Tf 72 720 Td ({escapedText}) Tj ET";
            objects.Add((contentIds[index],
                $"<< /Length {Encoding.ASCII.GetByteCount(commands)} >>\nstream\n{commands}\nendstream"));
        }

        objects.Add((fontId,
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"));

        using var output = new MemoryStream();
        WriteAscii(output, "%PDF-1.4\n");

        var offsets = new long[fontId + 1];
        foreach (var item in objects.OrderBy(item => item.Id))
        {
            offsets[item.Id] = output.Position;
            WriteAscii(output, $"{item.Id.ToString(CultureInfo.InvariantCulture)} 0 obj\n{item.Body}\nendobj\n");
        }

        var xrefOffset = output.Position;
        WriteAscii(output, $"xref\n0 {fontId + 1}\n");
        WriteAscii(output, "0000000000 65535 f \n");
        for (var id = 1; id <= fontId; id++)
        {
            WriteAscii(output, $"{offsets[id].ToString("D10", CultureInfo.InvariantCulture)} 00000 n \n");
        }

        WriteAscii(output,
            $"trailer\n<< /Size {fontId + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset.ToString(CultureInfo.InvariantCulture)}\n%%EOF");
        return output.ToArray();
    }

    private static string EscapePdfString(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("(", "\\(", StringComparison.Ordinal)
            .Replace(")", "\\)", StringComparison.Ordinal);

    private static void WriteAscii(Stream output, string value)
    {
        var bytes = Encoding.ASCII.GetBytes(value);
        output.Write(bytes, 0, bytes.Length);
    }
}
