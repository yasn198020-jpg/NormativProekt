namespace NormativProekt.Core.Domain.Documents;

/// <summary>A contiguous changed fragment between two extracted document texts.</summary>
public sealed class DocumentTextDiffSegment
{
    public DocumentTextDiffSegment(
        DocumentTextDiffKind kind,
        int? originalStartLine,
        int? currentStartLine,
        string originalText,
        string currentText)
    {
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (originalStartLine is < 1 || currentStartLine is < 1)
            throw new ArgumentOutOfRangeException(nameof(originalStartLine));
        ArgumentNullException.ThrowIfNull(originalText);
        ArgumentNullException.ThrowIfNull(currentText);

        if (kind == DocumentTextDiffKind.Added &&
            (originalStartLine is not null || originalText.Length != 0 || currentStartLine is null || currentText.Length == 0))
            throw new ArgumentException("An added fragment must contain only current text and its line number.");
        if (kind == DocumentTextDiffKind.Removed &&
            (currentStartLine is not null || currentText.Length != 0 || originalStartLine is null || originalText.Length == 0))
            throw new ArgumentException("A removed fragment must contain only original text and its line number.");
        if (kind == DocumentTextDiffKind.Changed &&
            (originalStartLine is null || currentStartLine is null || originalText.Length == 0 || currentText.Length == 0))
            throw new ArgumentException("A changed fragment must contain both original and current text.");

        Kind = kind;
        OriginalStartLine = originalStartLine;
        CurrentStartLine = currentStartLine;
        OriginalText = originalText;
        CurrentText = currentText;
    }

    public DocumentTextDiffKind Kind { get; }
    public int? OriginalStartLine { get; }
    public int? CurrentStartLine { get; }
    public string OriginalText { get; }
    public string CurrentText { get; }
}

public enum DocumentTextDiffKind
{
    Added = 1,
    Removed = 2,
    Changed = 3
}
