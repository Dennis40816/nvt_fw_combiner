using NvtFwCombiner.Presentation.Avalonia.HexViewport;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Navigation preserves context, scroll bounds, selection and search decorations.</summary>
public sealed class HexEditorNavigationTests
{
    /// <summary>A later match uses the Go To frame and retains its complete search selection.</summary>
    [Theory]
    [InlineData(0x20F, 28)]
    [InlineData(0x4FD, 60)]
    public async Task LaterSearchMatchSharesGoToFrameAndRefreshesAtTheSameStartRow(int matchAddress, int expectedStartRow)
    {
        using TempWorkspace workspace = TempWorkspace.Create("hex-navigation-search");
        byte[] bytes = new byte[16 * 80];
        "NVT"u8.CopyTo(bytes.AsSpan(7));
        "NVT"u8.CopyTo(bytes.AsSpan(matchAddress));
        HexEditorWorkspaceViewModel editor = new(
            ShellTextResources.For(ShellLanguage.English),
            PresentationTestHost.CreateRawBinaryEditorFileSessionFactory());
        await editor.LoadAsync(workspace.Write("source.bin", bytes), TestContext.Current.CancellationToken);
        editor.SetViewportHeight(500);
        editor.AsciiSearchText = "NVT";
        await editor.FindAsciiCommand.ExecuteAsync(null);
        Assert.Equal(7, editor.ViewportSnapshot.SelectedAddress);
        Assert.Equal(0, editor.ViewportStartRow);
        Assert.Equal("1/2", editor.AsciiSearchResultLabel);

        await editor.FindAsciiCommand.ExecuteAsync(null);

        Assert.Equal(expectedStartRow, editor.ViewportStartRow);
        Assert.Equal(expectedStartRow * 16, editor.ViewportSnapshot.StartAddress);
        Assert.Equal(matchAddress, editor.ViewportSnapshot.SelectedAddress);
        Assert.Equal(HexRangeViewModel.FormatAddress(matchAddress), editor.SelectedByteAddress);
        Assert.Equal(editor.SelectedByteAddress, editor.RangeStartAddress);
        Assert.Equal(HexRangeViewModel.FormatAddress(matchAddress + 2), editor.RangeEndAddress);
        Assert.Equal("2/2", editor.AsciiSearchResultLabel);
        Assert.Equal(20, editor.VisibleRowCount);
        Assert.Equal(60, editor.DocumentScrollMaximum);
        Assert.Equal(Enumerable.Range(matchAddress, 3).Select(address => (long)address),
            editor.ViewportSnapshot.Rows.SelectMany(row => row.Cells).Where(cell => cell.IsSearchMatch).Select(cell => cell.Address));

        editor.ViewportAddress = editor.SelectedByteAddress!;
        editor.GoToCommand.Execute(null);
        Assert.Equal(expectedStartRow, editor.ViewportStartRow);
        Assert.Equal(matchAddress, editor.ViewportSnapshot.SelectedAddress);

        editor.SelectByte(matchAddress - 1);
        IReadOnlyList<HexViewportRow> previousRows = editor.ViewportSnapshot.Rows;
        await editor.FindAsciiCommand.ExecuteAsync(null);
        Assert.Equal(expectedStartRow, editor.ViewportStartRow);
        Assert.NotSame(previousRows, editor.ViewportSnapshot.Rows);
        Assert.Equal(matchAddress, editor.ViewportSnapshot.SelectedAddress);
        Assert.Equal(HexRangeViewModel.FormatAddress(matchAddress), editor.RangeStartAddress);
        Assert.Equal(HexRangeViewModel.FormatAddress(matchAddress + 2), editor.RangeEndAddress);
        Assert.Equal(Enumerable.Range(matchAddress, 3).Select(address => (long)address),
            editor.ViewportSnapshot.Rows.SelectMany(row => row.Cells).Where(cell => cell.IsSearchMatch).Select(cell => cell.Address));
    }

    /// <summary>Arrows reframe only on leaving the current window and use the Go To context.</summary>
    [Theory]
    [InlineData(0, 319, 1, 16)]
    [InlineData(20, 320, -1, 15)]
    [InlineData(1, 16, -1, 0)]
    public async Task OffScreenArrowMovementSharesGoToFrameAndVisibleMovementKeepsIt(
        int initialStartRow, long selectedAddress, int delta, int expectedStartRow)
    {
        using TempWorkspace workspace = TempWorkspace.Create("hex-navigation-arrows");
        HexEditorWorkspaceViewModel editor = new(
            ShellTextResources.For(ShellLanguage.English),
            PresentationTestHost.CreateRawBinaryEditorFileSessionFactory());
        await editor.LoadAsync(workspace.Write("source.bin", new byte[16 * 80]), TestContext.Current.CancellationToken);
        editor.SetViewportHeight(500);
        editor.SetViewportStartRowCommand.Execute(initialStartRow);
        editor.SelectByte(selectedAddress);
        editor.MoveSelection(-delta);
        Assert.Equal(initialStartRow, editor.ViewportStartRow);
        editor.MoveSelection(delta);
        Assert.Equal(initialStartRow, editor.ViewportStartRow);
        Assert.Equal(selectedAddress, editor.ViewportSnapshot.SelectedAddress);

        editor.MoveSelection(delta);

        long target = selectedAddress + delta;
        Assert.Equal(expectedStartRow, editor.ViewportStartRow);
        Assert.Equal(expectedStartRow * 16, editor.ViewportSnapshot.StartAddress);
        Assert.Equal(target, editor.ViewportSnapshot.SelectedAddress);
        Assert.Equal(HexRangeViewModel.FormatAddress(target), editor.SelectedByteAddress);
        Assert.Equal(editor.SelectedByteAddress, editor.RangeStartAddress);
        Assert.Equal(editor.SelectedByteAddress, editor.RangeEndAddress);
        Assert.True(editor.TryGetViewportCell(target, out _));
        Assert.Equal(20, editor.VisibleRowCount);
        Assert.Equal(60, editor.DocumentScrollMaximum);

        editor.ViewportAddress = editor.SelectedByteAddress!;
        editor.GoToCommand.Execute(null);
        Assert.Equal(expectedStartRow, editor.ViewportStartRow);
        Assert.Equal(target, editor.ViewportSnapshot.SelectedAddress);
        editor.MoveSelection(-delta);
        Assert.Equal(expectedStartRow, editor.ViewportStartRow);
        Assert.Equal(selectedAddress, editor.ViewportSnapshot.SelectedAddress);
    }
}
