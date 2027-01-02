using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using NvtFwCombiner.Presentation.Avalonia;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Serializes process-wide Avalonia application resource initialization.</summary>
[Collection(UiProcessWideObservationCollection.Name)]
public sealed class AvaloniaApplicationResourceTests
{
    /// <summary>Both hosts use Core's palette and scale, with NFC borders and dividers taking precedence.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThemeTokensResolveFromTheApplicationResourceTree(bool launcher)
    {
        Assert.True(global::Avalonia.Threading.Dispatcher.UIThread.CheckAccess());
        Avalonia.Application app = launcher ? new DistributionLauncher.App() : new App();
        app.Initialize();

        IResourceDictionary core = Assert.IsType<IResourceDictionary>(app.Resources.MergedDictionaries[0], exactMatch: false);
        IResourceProvider nfc = app.Resources.MergedDictionaries[1];
        HashSet<string> localBrushes = XamlControlStyleContractTests.ReadThemeTokenDefinitions()
            .Select(static definition => definition.Groups["key"].Value)
            .ToHashSet(StringComparer.Ordinal);
        foreach (ThemeVariant theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            IResourceDictionary palette = Assert.IsType<IResourceDictionary>(core.ThemeDictionaries[theme], exactMatch: false);
            string[] coreBrushes = [.. palette.Keys.OfType<string>()
                .Where(key => key.StartsWith("Nfc", StringComparison.Ordinal))];
            Assert.Equal(
                [
                    "NfcToolAccentBorderBrush", "NfcToolAccentBorderLightBrush", "NfcToolAccentBorderStrongBrush",
                    "NfcToolBorderBrush", "NfcToolBorderMutedBrush", "NfcToolBorderSoftBrush",
                    "NfcToolCautionBorderBrush", "NfcToolCautionBorderSoftBrush", "NfcToolCriticalBorderBrush",
                    "NfcToolDangerBorderBrush", "NfcToolDangerBorderStrongBrush", "NfcToolDividerBrush",
                    "NfcToolSuccessBorderBrush", "NfcToolWarningBorderBrush", "NfcToolWarningBorderStrongBrush",
                ],
                localBrushes.Intersect(coreBrushes, StringComparer.Ordinal).Order(StringComparer.Ordinal));
            foreach (string key in localBrushes.Union(coreBrushes, StringComparer.Ordinal))
            {
                IResourceProvider owner = localBrushes.Contains(key) ? nfc : core;
                Assert.True(owner.TryGetResource(key, theme, out object? expected), key);
                Assert.True(
                    app.TryGetResource(key, theme, out object? resource),
                    $"{theme} theme token '{key}' was not available from Application.Resources.");
                Assert.Same(expected, Assert.IsType<SolidColorBrush>(resource));
            }
        }

        foreach (string key in XamlControlStyleContractTests.ReadThemeShadowTokenDefinitions()
                     .Select(static definition => definition.Groups["key"].Value)
                     .Distinct(StringComparer.Ordinal))
        {
            foreach (ThemeVariant theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                Assert.True(
                    app.TryGetResource(key, theme, out object? resource),
                    $"{theme} theme token '{key}' was not available from Application.Resources.");
                _ = Assert.IsType<BoxShadows>(resource);
            }
        }

        foreach (string key in new[] { "NfcCompactCornerRadius", "NfcSurfaceCornerRadius", "NfcPillCornerRadius" })
        {
            Assert.True(
                app.TryGetResource(key, ThemeVariant.Default, out object? resource),
                $"Theme token '{key}' was not available from Application.Resources.");
            _ = Assert.IsType<CornerRadius>(resource);
        }

        foreach (string key in XamlControlStyleContractTests.ReadThemeSpacingTokenDefinitions()
                     .Select(static definition => definition.Groups["key"].Value))
        {
            Assert.True(
                app.TryGetResource(key, ThemeVariant.Default, out object? resource),
                $"Theme token '{key}' was not available from Application.Resources.");
            _ = Assert.IsType<double>(resource);
        }

        foreach (int spacing in new[] { 2, 4, 8, 12, 16, 24 })
        {
            Assert.Equal(spacing, Assert.IsType<double>(app.FindResource($"NfcSpace{spacing}")));
        }
        Assert.Equal(4d, Assert.IsType<double>(app.FindResource("NfcFieldSpacing")));
        foreach (int size in new[] { 10, 11, 12, 13, 14, 16 })
        {
            Assert.Equal(size, Assert.IsType<double>(app.FindResource($"NfcFontSize{size}")));
        }

        Assert.Equal(
            new FontFamily("fonts:Inter#Inter, Microsoft JhengHei UI, Noto Sans CJK TC, Noto Sans TC, Segoe UI"),
            Assert.IsType<FontFamily>(app.FindResource("NfcUiFontFamily")));
        Assert.Equal(new FontFamily("Cascadia Mono, Consolas"),
            Assert.IsType<FontFamily>(app.FindResource("NfcTechnicalFontFamily")));
        foreach (string key in XamlControlStyleContractTests.ReadThemeFontFamilyTokenDefinitions()
                     .Select(static definition => definition.Groups["key"].Value))
        {
            Assert.True(
                app.TryGetResource(key, ThemeVariant.Default, out object? resource),
                $"Theme token '{key}' was not available from Application.Resources.");
            _ = Assert.IsType<FontFamily>(resource);
        }
    }
}
