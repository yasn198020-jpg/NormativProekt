namespace NormativProekt.Core.Domain.Documents;

/// <summary>
/// Describes the OCR engine and the per-page results used to build extracted text.
/// OCR output is machine-generated and must not be treated as verified legal content.
/// </summary>
public sealed record PdfOcrMetadata(
    string Engine,
    string EngineVersion,
    string Languages,
    int Dpi,
    IReadOnlyList<PdfOcrPageMetadata> Pages,
    string? Diagnostic = null);

/// <summary>OCR confidence and diagnostic for one zero-based PDF page index.</summary>
public sealed record PdfOcrPageMetadata(
    int PageIndex,
    float? MeanConfidence,
    string? Diagnostic);
