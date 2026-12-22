using Avalonia.Media;
using Avalonia.Styling;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Regression coverage for shared Avalonia visual-control contracts.</summary>
public sealed partial class XamlControlStyleContractTests
{









    private static void AssertOutputLayoutBrush(IBrush? actual, string key, bool useDarkTheme)
    {
        ThemeVariant theme = useDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light;
        Assert.True(Avalonia.Application.Current!.TryGetResource(key, theme, out object? expected));
        Assert.Equal(
            Assert.IsType<ISolidColorBrush>(expected, exactMatch: false).Color,
            Assert.IsType<ISolidColorBrush>(actual, exactMatch: false).Color);
    }
}
