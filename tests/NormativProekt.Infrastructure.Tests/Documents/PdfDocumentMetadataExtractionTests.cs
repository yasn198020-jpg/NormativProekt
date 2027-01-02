using System.Globalization;
using System.Text;
using NormativProekt.Infrastructure.Windows.Documents;

namespace NormativProekt.Infrastructure.Tests.Documents;

[TestClass]
public sealed class PdfDocumentMetadataExtractionTests
{
    [TestMethod]
    public async Task ExtractAsync_ExtractsPdfInformationDictionaryMetadata()
    {
        var extractor = new PdfPigTextExtractor();
        await using var input = new MemoryStream(CreatePdfWithMetadata());

        var result = await extractor.ExtractAsync(input);

        Assert.AreEqual(1, (int)result.Status);
        var metadataProperty = result.GetType().GetProperty("Metadata");
        Assert.IsNotNull(metadataProperty, "The extraction result must expose PDF metadata.");
        var metadata = metadataProperty.GetValue(result);
        Assert.IsNotNull(metadata, "The PDF information dictionary must be extracted.");

        AssertMetadata(metadata!, "Title", "Нормативный документ");
        AssertMetadata(metadata!, "Author", "Тестовый автор");
        AssertMetadata(metadata!, "Subject", "Предмет документа");
        AssertMetadata(metadata!, "Keywords", "нормативы; парковки");
        AssertMetadata(metadata!, "Creator", "Тестовый редактор");
        AssertMetadata(metadata!, "Producer", "Тестовый генератор");
        AssertMetadata(metadata!, "CreationDate", "D:20250102030405Z");
        AssertMetadata(metadata!, "ModifiedDate", "D:20250103040506Z");
        AssertMetadata(metadata!, "IsEncrypted", false);
        AssertMetadata(metadata!, "PdfVersion", 1.4d);
    }

    private static void AssertMetadata(object metadata, string propertyName, object expected)
    {
        var property = metadata.GetType().GetProperty(propertyName);
        Assert.IsNotNull(property, $"Metadata property '{propertyName}' is required.");
        Assert.AreEqual(expected, property.GetValue(metadata));
    }

    private static byte[] CreatePdfWithMetadata()
    {
        const string pageText = "Metadata extraction test";
        var commands = $"BT /F1 12 Tf 72 720 Td ({pageText}) Tj ET";
        var objects = new[]
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>",
            $"<< /Length {Encoding.ASCII.GetByteCount(commands)} >>\nstream\n{commands}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            "<< /Title (Нормативный документ) /Author (Тестовый автор) /Subject (Предмет документа) /Keywords (нормативы; парковки) /Creator (Тестовый редактор) /Producer (Тестовый генератор) /CreationDate (D:20250102030405Z) /ModDate (D:20250103040506Z) >>"
        };

        using var output = new MemoryStream();
        WriteAscii(output, "%PDF-1.4\n");
        var offsets = new long[objects.Length + 1];
        for (var index = 0; index < objects.Length; index++)
        {
            var id = index + 1;
            offsets[id] = output.Position;
            WriteAscii(output, $"{id.ToString(CultureInfo.InvariantCulture)} 0 obj\n{objects[index]}\nendobj\n");
        }

        var xrefOffset = output.Position;
        WriteAscii(output, $"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        for (var id = 1; id <= objects.Length; id++)
            WriteAscii(output, $"{offsets[id].ToString("D10", CultureInfo.InvariantCulture)} 00000 n \n");
        WriteAscii(output, $"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R /Info 6 0 R >>\nstartxref\n{xrefOffset.ToString(CultureInfo.InvariantCulture)}\n%%EOF");
        return output.ToArray();
    }

    private static void WriteAscii(Stream output, string value)
    {
        var bytes = Encoding.ASCII.GetBytes(value);
        output.Write(bytes, 0, bytes.Length);
    }
}
