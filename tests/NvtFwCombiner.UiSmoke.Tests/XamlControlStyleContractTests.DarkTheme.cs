using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>Keeps the dark shell palette distinct and readable instead of reusing light surfaces.</summary>
    [AvaloniaFact]
    public void DarkThemeUsesDistinctReadableSemanticPalette()
    {
        Assert.True(global::Avalonia.Threading.Dispatcher.UIThread.CheckAccess());
        var app = new App();
        app.Initialize();

        SolidColorBrush lightBackground = ResolveBrush(app, "NfcAppBackgroundBrush", ThemeVariant.Light);
        SolidColorBrush darkBackground = ResolveBrush(app, "NfcAppBackgroundBrush", ThemeVariant.Dark);

        Assert.NotEqual(lightBackground.Color, darkBackground.Color);
        Assert.True(RelativeLuminance(lightBackground.Color) > RelativeLuminance(darkBackground.Color));

        foreach (ThemeVariant theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            AssertContrast(app, theme, "NfcTextStrongBrush", "NfcAppBackgroundBrush", 7.0);
            AssertContrast(app, theme, "NfcTextBrush", "NfcSurfaceBrush", 4.5);
            AssertContrast(app, theme, "NfcTextMutedBrush", "NfcSurfaceBrush", 4.5);
            // Placeholder text on the tinted input fill.
            AssertContrast(app, theme, "NfcTextMutedBrush", "NfcSurfaceSubtleBrush", 4.5);
            AssertContrast(app, theme, "NfcAccentStrongBrush", "NfcAccentSurfaceBrush", 4.5);
            AssertContrast(app, theme, "NfcSuccessTextBrush", "NfcSuccessSurfaceBrush", 4.5);
            AssertContrast(app, theme, "NfcWarningTextBrush", "NfcWarningSurfaceBrush", 4.5);
            AssertContrast(app, theme, "NfcDangerTextBrush", "NfcDangerSurfaceBrush", 4.5);
            AssertContrast(app, theme, "NfcTextBrush", "NfcSurfaceSubtleBrush", 4.5);
            AssertContrast(app, theme, "NfcTextSecondaryBrush", "NfcSurfaceSubtleBrush", 4.5);
            AssertContrast(app, theme, "NfcAccentStrongBrush", "NfcAccentSurfaceSubtleBrush", 4.5);
            AssertContrast(app, theme, "NfcAccentStrongBrush", "NfcInfoSurfaceStrongBrush", 4.5);
            AssertContrast(app, theme, "NfcCautionTextBrush", "NfcCautionSurfaceBrush", 4.5);
            AssertContrast(app, theme, "NfcReferenceInputTextBrush", "NfcReferenceInputSurfaceBrush", 4.5);
            AssertContrast(app, theme, "NfcControllerInputTextBrush", "NfcControllerInputSurfaceBrush", 4.5);
            AssertContrast(app, theme, "NfcControllerInputTextBrush", "NfcReferenceInputSurfaceBrush", 4.5);
            AssertContrast(app, theme, "NfcSurfaceBrush", "NfcAccentBrush", 4.5);
            AssertContrast(app, theme, "NfcSurfaceBrush", "NfcAccentStrongBrush", 4.5);
            // The address and size text of a conflict row in Output layout.
            AssertContrast(app, theme, "NfcTextMutedBrush", "NfcCriticalSurfaceBrush", 4.5);
        }
    }

    /// <summary>Setup keeps its primary action and source status readable in both themes.</summary>
    [AvaloniaFact]
    public void LauncherPrimaryActionKeepsReadableCoreLabel()
    {
        string style = ExtractStyle(File.ReadAllText(RepositoryPaths.FromRepositoryRoot(
            "src", "NvtFwCombiner.DistributionLauncher", "App.axaml")), "Button.launcher-primary");
        Assert.Contains("Background\" Value=\"{DynamicResource NfcAccentBrush}", style, StringComparison.Ordinal);
        Assert.Contains("Foreground\" Value=\"{DynamicResource Nvt.Button.PrimaryLabelBrush}", style, StringComparison.Ordinal);

        var launcher = new DistributionLauncher.App();
        launcher.Initialize();
        foreach (ThemeVariant theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            AssertContrast(launcher, theme, "Nvt.Button.PrimaryLabelBrush", "NfcAccentBrush", 4.5);
            AssertContrast(launcher, theme, "NfcWarningTextBrush", "NfcSurfaceBrush", 4.5);
            AssertContrast(launcher, theme, "NfcSuccessTextBrush", "NfcSurfaceBrush", 4.5);
        }
    }

    private static SolidColorBrush ResolveBrush(Avalonia.Application app, string key, ThemeVariant theme)
    {
        Assert.True(app.TryGetResource(key, theme, out object? resource), $"Missing {theme} resource '{key}'.");
        return Assert.IsType<SolidColorBrush>(resource);
    }

    private static void AssertContrast(
        Avalonia.Application app, ThemeVariant theme,
        string foregroundKey, string backgroundKey, double minimum)
    {
        Color foreground = ResolveBrush(app, foregroundKey, theme).Color;
        Color background = ResolveBrush(app, backgroundKey, theme).Color;
        double lighter = Math.Max(RelativeLuminance(foreground), RelativeLuminance(background));
        double darker = Math.Min(RelativeLuminance(foreground), RelativeLuminance(background));
        double ratio = (lighter + 0.05) / (darker + 0.05);

        Assert.True(
            ratio >= minimum,
            $"{theme} {foregroundKey} on {backgroundKey} contrast was {ratio:F2}:1; expected at least {minimum:F1}:1.");
    }

    private static double RelativeLuminance(Color color)
    {
        static double Linearize(byte component)
        {
            double value = component / 255.0;
            return value <= 0.04045
                ? value / 12.92
                : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Linearize(color.R)) +
            (0.7152 * Linearize(color.G)) +
            (0.0722 * Linearize(color.B));
    }
}
