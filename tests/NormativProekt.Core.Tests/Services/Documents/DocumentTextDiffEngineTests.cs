using NormativProekt.Core.Domain.Documents;
using NormativProekt.Core.Services.Documents;

namespace NormativProekt.Core.Tests.Services.Documents;

[TestClass]
public sealed class DocumentTextDiffEngineTests
{
    [TestMethod]
    public void Compare_IdenticalTextReturnsNoFragments()
    {
        var result = DocumentTextDiffEngine.Compare("one\ntwo\nthree", "one\ntwo\nthree");
        Assert.IsTrue(result.Completed);
        Assert.AreEqual(0, result.Segments.Count);
    }

    [TestMethod]
    public void Compare_ReplacedParagraphReturnsChangedFragmentWithLineNumbers()
    {
        var result = DocumentTextDiffEngine.Compare(
            "Header\nOld paragraph\nTail",
            "Header\nNew paragraph\nTail");

        Assert.IsTrue(result.Completed);
        Assert.AreEqual(1, result.Segments.Count);
        var segment = result.Segments[0];
        Assert.AreEqual(DocumentTextDiffKind.Changed, segment.Kind);
        Assert.AreEqual(2, segment.OriginalStartLine);
        Assert.AreEqual(2, segment.CurrentStartLine);
        Assert.AreEqual("Old paragraph", segment.OriginalText);
        Assert.AreEqual("New paragraph", segment.CurrentText);
    }

    [TestMethod]
    public void Compare_AddedAndRemovedFragmentsHaveIndependentLineNumbers()
    {
        var added = DocumentTextDiffEngine.Compare("A\nB", "A\nB\nC").Segments.Single();
        Assert.AreEqual(DocumentTextDiffKind.Added, added.Kind);
        Assert.IsNull(added.OriginalStartLine);
        Assert.AreEqual(3, added.CurrentStartLine);

        var removed = DocumentTextDiffEngine.Compare("A\nB\nC", "A\nC").Segments.Single();
        Assert.AreEqual(DocumentTextDiffKind.Removed, removed.Kind);
        Assert.AreEqual(2, removed.OriginalStartLine);
        Assert.IsNull(removed.CurrentStartLine);
    }

    [TestMethod]
    public void Compare_NormalizesLineEndingsWithoutReportingFalseChanges()
    {
        var result = DocumentTextDiffEngine.Compare("A\r\nB\r\n", "A\nB\n");
        Assert.IsTrue(result.Completed);
        Assert.AreEqual(0, result.Segments.Count);
    }

    [TestMethod]
    public void Compare_PreservesChangesToBlankLines()
    {
        var result = DocumentTextDiffEngine.Compare("A\n\nB", "A\nC\nB");
        Assert.IsTrue(result.Completed);
        Assert.AreEqual(1, result.Segments.Count);
        Assert.AreEqual(DocumentTextDiffKind.Changed, result.Segments[0].Kind);
        Assert.AreEqual(string.Empty, result.Segments[0].OriginalText);
        Assert.AreEqual("C", result.Segments[0].CurrentText);
    }

    [TestMethod]
    public void Compare_StopsBeforeAllocatingOversizedMatrix()
    {
        var result = DocumentTextDiffEngine.Compare("a\nb\nc\nd", "x\ny\nz\nw", maximumMatrixCells: 4);
        Assert.IsFalse(result.Completed);
        Assert.AreEqual(0, result.Segments.Count);
    }
}
