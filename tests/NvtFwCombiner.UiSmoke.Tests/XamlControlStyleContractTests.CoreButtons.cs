using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    private static readonly string[] CoreButtonRoles =
        ["actionPrimary", "actionNeutral", "actionDanger", "actionGhost", "actionIconButton", "chipAction"];

    internal static Border CoreButtonFrame(Button button)
    {
        return Assert.Single(button.GetVisualDescendants().OfType<Border>(), item => item.Name == "RoleBorder");
    }

    private static void AssertCoreButtonIncludes()
    {
        foreach (string project in new[] { "NvtFwCombiner.Presentation.Avalonia", "NvtFwCombiner.DistributionLauncher" })
        {
            string app = File.ReadAllText(RepositoryPaths.FromRepositoryRoot("src", project, "App.axaml"));
            Assert.Contains("avares://Nvt.Core.Avalonia/Theme/ThemeTokens.axaml", app, StringComparison.Ordinal);
            Assert.Contains("avares://Nvt.Core.Avalonia/Theme/ButtonStyles.axaml", app, StringComparison.Ordinal);
            Assert.DoesNotContain("ScrollStyles.axaml", app, StringComparison.Ordinal);
            Assert.DoesNotContain("ToggleStyles.axaml", app, StringComparison.Ordinal);
        }
        string local = ReadPresentationFile("Styles/MainWindowButtonStyles.axaml");
        Assert.DoesNotContain("Selector=\"Button\"", local, StringComparison.Ordinal);
        Assert.DoesNotContain("Selector=\"Button.primary", local, StringComparison.Ordinal);
        Assert.DoesNotContain("Selector=\"Button.secondary", local, StringComparison.Ordinal);
        Assert.DoesNotContain("Selector=\"Button.iconButton", local, StringComparison.Ordinal);
    }

    private static void AssertCoreRole(XElement button, string role)
    {
        Assert.Contains(role, ((string?)button.Attribute("Classes") ?? "").Split(' '));
        foreach (string property in new[] { "Background", "BorderBrush", "BorderThickness", "CornerRadius", "FontWeight", "FocusAdorner" })
        {
            Assert.Null(button.Attribute(property));
        }
    }

    private static void AssertLegacyButtonClasses(string expected, string? actual)
    {
        string[] classes = (actual ?? "").Split(' ');
        Assert.All(expected.Split(' '), item => Assert.Contains(item, classes));
        Assert.True(classes.Any(CoreButtonRoles.Contains) || classes.Contains("sourceAddAction") || classes.Contains("reportListRow"));
    }

    /// <summary>A slot status keeps its own text colour on the Core state-toggle role.</summary>
    [AvaloniaTheory]
    [InlineData("checking", "NfcAccentStrongBrush", false)]
    [InlineData("inspected", "NfcAccentStrongBrush", true)]
    [InlineData("pendingInput", "NfcWarningTextBrush", false)]
    [InlineData("warning", "NfcWarningTextBrush", true)]
    [InlineData("verified", "NfcSuccessEmphasisBrush", false)]
    [InlineData("error", "NfcDangerTextBrush", true)]
    [InlineData("notApplicable", "NfcTextSecondaryBrush", false)]
    public void SlotStatusKeepsItsMeaningColourOnTheCoreRole(string state, string brush, bool dark)
    {
        ToggleButton button = new() { Content = "Status", Classes = { "reducedMotion" } };
        foreach (string item in new[] { "slotStateAction", "actionGhost", "flat", state })
        {
            button.Classes.Add(item);
        }

        Window window = new()
        {
            Content = button,
            Width = 220,
            Height = 100,
            RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
        };
        try
        {
            window.Show();
            RenderIconStates(window);
            AssertOutputLayoutBrush(button.Foreground, brush, dark);
            button.IsChecked = true;
            RenderIconStates(window);
            AssertOutputLayoutBrush(button.Foreground, brush, dark);
            button.IsEnabled = false;
            RenderIconStates(window);
            AssertOutputLayoutBrush(button.Foreground, "NfcTextDisabledBrush", dark);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Checks public roles in the real Core template without invoking a production action.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CoreTextAndIconRolesOwnAllInteractionStatesAndDefaultWeight(bool dark)
    {
        foreach (string role in new[] { "actionPrimary", "actionNeutral", "actionDanger", "actionIconButton", "actionDanger actionIconButton", "actionIconButton neutral" })
        {
            Button button = new() { Content = "Action", Classes = { "reducedMotion" } };
            foreach (string item in role.Split(' '))
            {
                if (item == "neutral")
                {
                    Nvt.Core.Avalonia.Theme.ButtonTone.SetTone(button, Nvt.Core.Avalonia.Theme.ButtonToneKind.Neutral);
                }
                else
                {
                    button.Classes.Add(item);
                }
            }
            Window window = new()
            {
                Content = button,
                Width = 220,
                Height = 100,
                RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
            };
            try
            {
                window.Show();
                RenderIconStates(window);
                Border frame = CoreButtonFrame(button);
                string tone = role.Contains("Danger", StringComparison.Ordinal) ? "Danger" :
                    role == "actionNeutral" || role.Contains("neutral", StringComparison.Ordinal) ? "Neutral" : "Accent";
                Assert.Equal(32, button.Bounds.Height);
                Assert.Equal(new Thickness(1), frame.BorderThickness);
                Assert.Equal(new CornerRadius(role.Contains("IconButton", StringComparison.Ordinal) ? 6 : 999), button.CornerRadius);
                Assert.Equal(0, Assert.IsType<ISolidColorBrush>(frame.Background, exactMatch: false).Color.A);
                Assert.Equal(0, Assert.IsType<ISolidColorBrush>(frame.BorderBrush, exactMatch: false).Color.A);
                Assert.True((int)button.FontWeight < (int)FontWeight.SemiBold);
                IPseudoClasses states = button.Classes;
                foreach (string state in new[] { "Hover", "Pressed" })
                {
                    states.Set(":pointerover", true);
                    states.Set(":pressed", state == "Pressed");
                    RenderIconStates(window);
                    AssertOutputLayoutBrush(frame.Background, $"Nvt.Button.{tone}.{state}FillBrush", dark);
                    AssertOutputLayoutBrush(frame.BorderBrush, $"Nvt.Button.{tone}.{state}BorderBrush", dark);
                    Assert.Equal(new Thickness(1), frame.BorderThickness);
                }
                states.Set(":pointerover", false);
                states.Set(":pressed", false);
                _ = window.FocusManager?.Focus(null);
                Assert.True(button.Focus(NavigationMethod.Tab));
                RenderIconStates(window);
                Assert.Contains(":focus-visible", button.Classes);
                Assert.NotNull(button.FocusAdorner);
                button.IsEnabled = false;
                RenderIconStates(window);
                Assert.Equal(1, button.Opacity);
                Assert.Equal(0, Assert.IsType<ISolidColorBrush>(frame.Background, exactMatch: false).Color.A);
                Assert.Equal(0, Assert.IsType<ISolidColorBrush>(frame.BorderBrush, exactMatch: false).Color.A);
                AssertOutputLayoutBrush(button.Foreground, "NfcTextDisabledBrush", dark);
                if (!role.Contains("IconButton", StringComparison.Ordinal))
                {
                    button.IsEnabled = true;
                    button.IsDefault = true;
                    RenderIconStates(window);
                    Assert.Equal(FontWeight.SemiBold, button.FontWeight);
                }
            }
            finally
            {
                window.Close();
            }
        }
    }
}
