using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Hand-calculated widths preserve the shared bar's current allocation.</summary>
public sealed class OutputLayoutBarWidthTests
{
    /// <summary>Proportions, top-level weight and selected-label floors retain their current widths.</summary>
    [Theory]
    // Nested: bases [1, 0], remaining 101 - 1 = 100; [1 + 100 * 1/4, 100 * 3/4].
    [InlineData(new long[] { 1, 3 }, 101, -1, 0, false, new double[] { 26, 75 })]
    // Top level: weights [0.17, 0.9], sum 1.07; [1 + 107 * 0.17/1.07, 107 * 0.9/1.07].
    [InlineData(new long[] { 1, 9 }, 108, -1, 0, true, new double[] { 18, 90 })]
    // Selected: natural 18 + 82 * 0.1 = 26.2 < 32 + 18 = 50; the other segment gets 100 - 50.
    [InlineData(new long[] { 1, 9 }, 100, 0, 32, false, new double[] { 50, 50 })]
    // Long label: min(500 + 18, 100 - 2) = 98; the other segment keeps its 2-pixel floor.
    [InlineData(new long[] { 1, 9 }, 100, 0, 500, false, new double[] { 98, 2 })]
    public void WidthsPreserveProportionsAndSelectedLabelSpace(long[] lengths, double width, int selectedIndex,
        double selectedLabelWidth, bool isTopLevel, double[] expected)
    {
        ArgumentNullException.ThrowIfNull(expected);

        double[] actual = OutputLayoutBar.AllocateWidths(lengths, width, selectedIndex, selectedLabelWidth, isTopLevel);

        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++) { Assert.Equal(expected[i], actual[i], precision: 10); }
    }
}
