using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Core.Services.Documents;

/// <summary>
/// Produces a deterministic line-level diff. Common prefixes/suffixes are removed before
/// the LCS matrix is allocated. A hard cell limit prevents pathological documents from
/// exhausting memory; in that case no partial diff is returned.
/// </summary>
public static class DocumentTextDiffEngine
{
    public const int DefaultMaximumMatrixCells = 4_000_000;

    public static DocumentTextDiffResult Compare(
        string originalText,
        string currentText,
        int maximumMatrixCells = DefaultMaximumMatrixCells)
    {
        ArgumentNullException.ThrowIfNull(originalText);
        ArgumentNullException.ThrowIfNull(currentText);
        if (maximumMatrixCells < 1)
            throw new ArgumentOutOfRangeException(nameof(maximumMatrixCells));

        var original = SplitLines(originalText);
        var current = SplitLines(currentText);
        var prefix = 0;
        while (prefix < original.Length && prefix < current.Length &&
               string.Equals(original[prefix], current[prefix], StringComparison.Ordinal))
            prefix++;

        var suffix = 0;
        while (suffix < original.Length - prefix && suffix < current.Length - prefix &&
               string.Equals(original[original.Length - suffix - 1], current[current.Length - suffix - 1], StringComparison.Ordinal))
            suffix++;

        var originalLength = original.Length - prefix - suffix;
        var currentLength = current.Length - prefix - suffix;
        if (((long)originalLength + 1) * ((long)currentLength + 1) > maximumMatrixCells)
            return new DocumentTextDiffResult(false, []);

        var lcs = new int[originalLength + 1, currentLength + 1];
        for (var i = originalLength - 1; i >= 0; i--)
        for (var j = currentLength - 1; j >= 0; j--)
            lcs[i, j] = string.Equals(original[prefix + i], current[prefix + j], StringComparison.Ordinal)
                ? lcs[i + 1, j + 1] + 1
                : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);

        var segments = new List<DocumentTextDiffSegment>();
        var removed = new List<string>();
        var added = new List<string>();
        var originalLine = prefix + 1;
        var currentLine = prefix + 1;
        int? removedStart = null;
        int? addedStart = null;
        var oldIndex = 0;
        var newIndex = 0;

        void Flush()
        {
            if (removed.Count == 0 && added.Count == 0)
                return;
            var oldText = string.Join("\n", removed);
            var newText = string.Join("\n", added);
            var kind = removed.Count == 0
                ? DocumentTextDiffKind.Added
                : added.Count == 0
                    ? DocumentTextDiffKind.Removed
                    : DocumentTextDiffKind.Changed;
            segments.Add(new DocumentTextDiffSegment(kind,
                removed.Count == 0 ? null : removedStart,
                added.Count == 0 ? null : addedStart,
                oldText, newText));
            removed.Clear();
            added.Clear();
            removedStart = null;
            addedStart = null;
        }

        while (oldIndex < originalLength || newIndex < currentLength)
        {
            if (oldIndex < originalLength && newIndex < currentLength &&
                string.Equals(original[prefix + oldIndex], current[prefix + newIndex], StringComparison.Ordinal))
            {
                Flush();
                oldIndex++;
                newIndex++;
                originalLine++;
                currentLine++;
                continue;
            }

            if (oldIndex < originalLength &&
                (newIndex >= currentLength || lcs[oldIndex + 1, newIndex] >= lcs[oldIndex, newIndex + 1]))
            {
                removedStart ??= originalLine;
                removed.Add(original[prefix + oldIndex]);
                oldIndex++;
                originalLine++;
            }
            else
            {
                addedStart ??= currentLine;
                added.Add(current[prefix + newIndex]);
                newIndex++;
                currentLine++;
            }
        }

        Flush();
        return new DocumentTextDiffResult(true, segments.AsReadOnly());
    }

    private static string[] SplitLines(string text)
    {
        if (text.Length == 0)
            return [];
        return text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');
    }
}

public sealed record DocumentTextDiffResult(bool Completed, IReadOnlyList<DocumentTextDiffSegment> Segments);
