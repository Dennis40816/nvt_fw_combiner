using System.Collections.ObjectModel;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Diagnostic viewport geometry, immutable capture, and bounded navigation.</summary>
public sealed partial class IssueHexRangeTests
{
    /// <summary>Real bytes precede EOF and absent rows, with no fabricated byte cells.</summary>
    [Theory]
    [InlineData(0, 64, 0)]
    [InlineData(19, 64, 0)]
    [InlineData(64, 64, 0)]
    [InlineData(100, 80, 17)]
    public void RangeProjectionKeepsRealAndMissingBytesDistinct(int length, int end, int start)
    {
        byte[] bytes = CreateHexPattern(length);
        IssueHexRangeViewModel model = Range(bytes, new ByteRange(start, end - start));
        Assert.Equal(Math.Max(0, Math.Min(end, length) - start), model.PresentBytes);
        HexViewportSnapshot snapshot = model.ViewportSnapshot;
        Assert.Same(HexViewportCapabilityProfile.BinInspector, snapshot.Profile);
        Assert.Equal("source", snapshot.AddressSpaceId);
        Assert.False(snapshot.ShowComparisonRows);
        ReadOnlyCollection<HexViewportRow> rows = snapshot.Rows;
        Assert.Equal(
            bytes.Skip(start).Take(end - start).Select((value, index) =>
                new HexViewportCell(start + index, value, null, HexViewportCellDecoration.None)),
            rows.SelectMany(row => row.Cells));
        Assert.All(rows, row => Assert.InRange(row.Length, row.IsEndOfFile ? 0 : 1, 16));
        if (length < end)
        {
            int eof = rows.ToList().FindIndex(row => row.IsEndOfFile);
            Assert.True(eof >= 0);
            Assert.All(rows.Take(eof), row => Assert.NotEmpty(row.Cells));
            Assert.All(rows.Skip(eof + 1), row =>
            {
                Assert.Empty(row.Cells);
                Assert.True(row.MissingByteCount > 0);
            });
            Assert.Equal(end - Math.Max(start, length), rows.Sum(row => row.MissingByteCount));
        }
        else { Assert.DoesNotContain(rows, row => row.IsEndOfFile || row.MissingByteCount > 0); }
    }

    /// <summary>Short input opens near EOF and every scroll remains in the requested range.</summary>
    [Fact]
    public void ShortRangeStartsAtEofAndScrollsOnlyWithinRange()
    {
        IssueHexRangeViewModel model = Range(CreateHexPattern(4099), new ByteRange(17, 8192));
        Assert.True(model.RangeScrollRow > 0);
        Assert.Equal(4098, model.ViewportSnapshot.SelectedAddress);
        Assert.Equal(12, model.ViewportSnapshot.Rows.Count);
        Assert.Equal(4098, model.ViewportSnapshot.Rows.SelectMany(row => row.Cells).Last().Address);
        Assert.Contains(model.ViewportSnapshot.Rows, row => row.IsEndOfFile);
        model.RangeScrollRow = int.MaxValue;
        Assert.Equal(model.RangeScrollMaximum, model.RangeScrollRow);
        Assert.Equal(model.Range.EndExclusive, model.ViewportSnapshot.Rows[^1].Address + model.ViewportSnapshot.Rows[^1].Length);
        model.RangeScrollRow = -100;
        Assert.Equal(0, model.RangeScrollRow);
        Assert.Equal(17, model.ViewportSnapshot.StartAddress);
        Assert.All(model.ViewportSnapshot.Rows.SelectMany(row => row.Cells), cell =>
            Assert.Equal(HexViewportCellDecoration.None, cell.Decorations));
    }

    /// <summary>Marked bytes are labelled with the short read-only word, not the vendor setting sentence.</summary>
    [Theory]
    [InlineData(false, "Read only")]
    [InlineData(true, "唯讀")]
    public void MarkedRangeUsesShortReadOnlyLabel(bool chinese, string label)
    {
        byte[] bytes = CreateHexPattern(64);
        var model = new IssueHexRangeViewModel("synthetic.bin", "source", new ByteRange(0, 64),
            new(FileStamp.FromBytes(bytes), bytes),
            ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English), () => { },
            [new IssueHexMark(0x10, false, "first"), new IssueHexMark(0x2F, false, "last")]);

        Assert.Equal(label + " · 0x10–0x2F", model.SourceRangeLabel);
    }

    private static IssueHexRangeViewModel Range(byte[] bytes, ByteRange range, Action? close = null,
        ShellLanguage language = ShellLanguage.English)
    {
        return new("synthetic.bin", "source", range, new(FileStamp.FromBytes(bytes), bytes),
            ShellTextResources.For(language), close ?? (() => { }));
    }
}
