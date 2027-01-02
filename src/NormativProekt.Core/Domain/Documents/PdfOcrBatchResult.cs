namespace NormativProekt.Core.Domain.Documents;

/// <summary>Recognized text for one PDF page, with confidence reported by the OCR engine.</summary>
public sealed record PdfOcrPageResult(int PageIndex, string Text, float MeanConfidence);

/// <summary>One batch of OCR work performed with a single engine configuration.</summary>
public sealed record PdfOcrBatchResult(
    string Engine,
    string EngineVersion,
    string Languages,
    int Dpi,
    IReadOnlyList<PdfOcrPageResult> Pages);
