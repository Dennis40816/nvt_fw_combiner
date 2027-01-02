using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    private const string LongButtonTip = "The whole explanation stays readable, even when it is much longer than the button that shows it.";

    private static Window ShowWithButtonStyles(Control content, double width = 240)
    {
        var source = new Uri("avares://NvtFwCombiner.Presentation.Avalonia/Styles/MainWindowButtonStyles.axaml");
        Window window = new() { Width = width, Height = 400 };
        window.Styles.Add(new StyleInclude(source) { Source = source });
        window.Content = content;
        window.Show();
        RenderIconStates(window);
        return window;
    }

    /// <summary>Core keeps a button label on one line; a tooltip or flyout opened from that button is not a label.</summary>
    [AvaloniaTheory]
    [InlineData("actionPrimary")]
    [InlineData("actionNeutral")]
    [InlineData("actionDanger")]
    [InlineData("actionIconButton")]
    public void TooltipAndFlyoutTextUnderARoleButtonStaysWhole(string role)
    {
        TextBlock label = new() { Text = "Open" };
        TextBlock tip = new() { Text = LongButtonTip, TextWrapping = TextWrapping.Wrap };
        TextBlock prompt = new() { Text = LongButtonTip, TextWrapping = TextWrapping.Wrap };
        Button button = new() { Content = label, Classes = { "reducedMotion", role } };
        ToolTip.SetTip(button, new StackPanel { Width = 180, Children = { tip } });
        Flyout flyout = new() { Content = new StackPanel { Width = 180, Children = { prompt } } };
        Window window = ShowWithButtonStyles(button);
        try
        {
            ToolTip.SetIsOpen(button, true);
            Dispatcher.UIThread.RunJobs();
            RenderIconStates(window);
            Assert.Equal(0, tip.MaxLines);
            Assert.True(tip.TextLayout.TextLines.Count > 1, "The tooltip text was cut to one line.");
            ToolTip.SetIsOpen(button, false);

            button.Flyout = flyout;
            flyout.ShowAt(button);
            Dispatcher.UIThread.RunJobs();
            RenderIconStates(window);
            Assert.Equal(0, prompt.MaxLines);
            Assert.True(prompt.TextLayout.TextLines.Count > 1, "The flyout text was cut to one line.");
            flyout.Hide();

            Assert.Equal(1, label.MaxLines);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>A plain string tooltip under a role button also shows all of its text.</summary>
    [AvaloniaFact]
    public void StringTooltipUnderARoleButtonStaysWhole()
    {
        Button button = new() { Content = "Open", Classes = { "reducedMotion", "actionPrimary" } };
        // A string tip is wrapped in a ToolTip like this one when it opens.
        ToolTip hint = new() { Content = LongButtonTip };
        ToolTip.SetTip(button, hint);
        Window window = ShowWithButtonStyles(button);
        try
        {
            ToolTip.SetIsOpen(button, true);
            Dispatcher.UIThread.RunJobs();
            RenderIconStates(window);
            TextBlock text = Assert.Single(hint.GetVisualDescendants().OfType<TextBlock>());
            Assert.Equal(0, text.MaxLines);
            Assert.Equal(TextWrapping.Wrap, text.TextWrapping);
            ToolTip.SetIsOpen(button, false);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>A button with no role and its own template keeps its own fill when disabled, not the framework grey.</summary>
    [AvaloniaTheory]
    [InlineData("layoutNodeRow")]
    [InlineData("layoutNodeSegment")]
    public void DisabledButtonWithoutACoreRoleKeepsItsOwnFill(string kind)
    {
        var source = new Uri("avares://NvtFwCombiner.Presentation.Avalonia/Styles/OutputLayoutNodeStyles.axaml");
        Button button = new() { Content = "Row", Classes = { kind }, IsEnabled = false };
        Window window = new() { Width = 240, Height = 200 };
        window.Styles.Add(new StyleInclude(source) { Source = source });
        var buttons = new Uri("avares://NvtFwCombiner.Presentation.Avalonia/Styles/MainWindowButtonStyles.axaml");
        window.Styles.Add(new StyleInclude(buttons) { Source = buttons });
        window.Content = button;
        window.Show();
        try
        {
            RenderIconStates(window);
            ContentPresenter presenter = Assert.Single(button.GetVisualDescendants().OfType<ContentPresenter>(),
                item => item.Name == "PART_ContentPresenter");
            Assert.Null(presenter.Background);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>The reduced motion setting turns off the colour fade of the role buttons in the main window.</summary>
    [AvaloniaFact]
    public void ReducedMotionSettingStopsRoleButtonFades()
    {
        PresentationHostServices services = PresentationTestHost.CreateServices("0.10.5");
        using var window = new MainWindow(
            UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, ShellPreferenceSnapshot.Default);
        window.Show();
        try
        {
            MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
            Button settings = Assert.IsType<Button>(window.FindControl<Button>("SettingsUtilityButton"));
            shell.IsReducedMotionEnabled = false;
            RenderIconStates(window);
            Assert.NotEmpty(settings.Transitions!);
            shell.IsReducedMotionEnabled = true;
            RenderIconStates(window);
            Assert.Null(settings.Transitions);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>The base style names our own classes only, so a button inside a framework template keeps its theme.</summary>
    [AvaloniaFact]
    public void ButtonWithoutOurClassesKeepsTheFrameworkTheme()
    {
        Button button = new() { Content = "Framework" };
        Window window = ShowWithButtonStyles(button);
        try
        {
            Assert.False(button.IsSet(StyledElement.ThemeProperty));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>The diagnostic count keeps a label colour on its red badge: a local value beats Core's button text rule.</summary>
    [Fact]
    public void DiagnosticBadgeCountKeepsItsOwnColour()
    {
        XElement count = Assert.Single(XDocument.Parse(ReadPresentationFile("MainWindow.axaml")).Descendants(), element =>
            element.Name.LocalName == "TextBlock" && (string?)element.Attribute("Text") == "{Binding MessageCenter.ActiveBadgeCount}");
        Assert.Equal("{DynamicResource Nvt.Button.PrimaryLabelBrush}", (string?)count.Attribute("Foreground"));
    }

    /// <summary>A toolchain candidate grows with its full path and version instead of the fixed role height.</summary>
    [AvaloniaFact]
    public void ToolchainCandidateShowsItsWholePathAndVersion()
    {
        string template = ReadPresentationFile("Resources/SettingsToolchainPageTemplate.axaml");
        Assert.Contains("Classes=\"semanticAction secondary actionPrimary toolchainCandidate\"", template, StringComparison.Ordinal);
        TextBlock path = new()
        {
            Text = @"C:\toolchains\a-rather-long-vendor-folder\another-folder\and-one-more\bin\arm-none-eabi-objcopy.exe",
            TextWrapping = TextWrapping.Wrap,
        };
        TextBlock version = new() { Text = "13.3.1" };
        Button button = new()
        {
            Classes = { "reducedMotion", "actionPrimary", "toolchainCandidate" },
            HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Stretch,
            Content = new StackPanel { Children = { path, version } },
        };
        Window window = ShowWithButtonStyles(new StackPanel { Children = { button } });
        try
        {
            Assert.Equal(0, path.MaxLines);
            Assert.True(path.TextLayout.TextLines.Count > 1, "The candidate path was cut to one line.");
            Assert.True(button.Bounds.Height >= path.Bounds.Height + version.Bounds.Height,
                $"Button {button.Bounds.Height} is shorter than its text {path.Bounds.Height} + {version.Bounds.Height}.");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Buttons with no Core role keep the 1.3.x focus look: one border from the project styles, no second ring.</summary>
    [AvaloniaTheory]
    [InlineData("workflowEntry")]
    [InlineData("reportListRow")]
    [InlineData("sourceAddAction")]
    [InlineData("outputLayoutProblem")]
    [InlineData("hexChangedBlockNavigator")]
    [InlineData("issueListRow")]
    [InlineData("layoutNodeRow")]
    [InlineData("layoutNodeSegment")]
    public void ButtonsWithoutACoreRoleShowOneFocusIndicator(string retained)
    {
        Button button = new() { Content = "Row", Classes = { retained } };
        Window window = ShowWithButtonStyles(button);
        try
        {
            _ = window.FocusManager?.Focus(null);
            Assert.True(button.Focus(NavigationMethod.Tab));
            RenderIconStates(window);
            Assert.Contains(":focus-visible", button.Classes);
            Assert.Empty(Assert.IsType<AdornerLayer>(AdornerLayer.GetAdornerLayer(button)).Children);
            Assert.True(button.IsSet(StyledElement.ThemeProperty), "The button lost the project template.");
            if (retained != "issueListRow")
            {
                ContentPresenter presenter = Assert.Single(button.GetVisualDescendants().OfType<ContentPresenter>(),
                    item => item.Name == "PART_ContentPresenter");
                Assert.Equal(2, presenter.BorderThickness.Left);
            }
        }
        finally
        {
            window.Close();
        }
    }
}
