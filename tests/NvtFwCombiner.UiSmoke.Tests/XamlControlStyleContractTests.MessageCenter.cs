using System.Xml.Linq;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>Message Center follows the approved wide activity-history reference and stays accessible.</summary>
    [Fact]
    public void MessageCenterAndBuildBlockerAffordancesAreAccessible()
    {
        string shellText = ReadPresentationFile("MainWindow.axaml");
        string workspace = ReadPresentationFile("Views/MergeWorkspace.axaml");
        string actions = ReadPresentationFile("Views/BuildActions.axaml");
        var shell = XDocument.Parse(shellText);
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";

        _ = Assert.Single(shell.Descendants(), element =>
            element.Attribute(x + "Name")?.Value == "MessageCenterModalHost");
        Assert.Contains("Command=\"{Binding MessageCenter.OpenCommand}\"", shellText, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "Command=\"{Binding MessageCenter.OpenSystemInformationCommand}\"",
            shellText,
            StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(
            shellText + workspace + actions,
            "focus:FocusToolTipBehavior.IsEnabled=\"True\""));
        Assert.Equal(1, CountOccurrences(shellText + workspace + actions, "Classes=\"buildBlockerBadge\""));
        Assert.Contains(
            "AutomationProperties.Name=\"{Binding MessageCenter.MessageCenterAccessibleName}\"",
            shellText,
            StringComparison.Ordinal);
        Assert.Contains("BlockerCard=\"{Binding MergeBuildBlockerCard}\"", shellText, StringComparison.Ordinal);
        Assert.Contains("BlockerCard=\"{Binding ReplaceBuildBlockerCard}\"", shellText, StringComparison.Ordinal);
        Assert.Contains("<views:IssueDetailsCard x:Name=\"BlockerDetails\"", actions, StringComparison.Ordinal);
        Assert.Contains("BlockerText=\"{Binding MergeBuildBlockerText}\"", shellText, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.Name=\"{Binding BlockerText, ElementName=Root}\"", actions, StringComparison.Ordinal);
        Assert.DoesNotContain("IsChecked=\"{Binding MessageCenter", shellText, StringComparison.Ordinal);

        string modal = ReadPresentationFile("Views/MessageCenterModal.axaml");
        Assert.Contains("KeyboardNavigation.TabNavigation=\"Cycle\"", modal, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"MessageCenterSurface\"", modal, StringComparison.Ordinal);
        Assert.Contains("Width=\"1570\"", modal, StringComparison.Ordinal);
        Assert.Contains("Height=\"910\"", modal, StringComparison.Ordinal);
        var modalDocument = XDocument.Parse(modal);
        XElement body = Assert.Single(modalDocument.Descendants(), element =>
            element.Attribute(x + "Name")?.Value == "MessageCenterBody");
        Assert.Equal("296,*", body.Attribute("ColumnDefinitions")?.Value);
        _ = Assert.Single(modalDocument.Descendants(), element =>
            element.Attribute(x + "Name")?.Value == "MessageCenterNavigationRail");
        _ = Assert.Single(modalDocument.Descendants(), element =>
            element.Attribute(x + "Name")?.Value == "SystemActivityRoot");
        _ = Assert.Single(modalDocument.Descendants(), element =>
            element.Attribute(x + "Name")?.Value == "SystemActivityTimelineViewport");

        XElement[] reportCards =
        [
            .. modalDocument.Descendants()
                .Where(element => HasClass(element, "messageCenterReportCard")),
        ];
        Assert.Empty(reportCards);
        _ = Assert.Single(modalDocument.Descendants(), element => element.Name.LocalName == "RunReportsTable");
        Assert.Contains("Click=\"LoadReportButton_OnClick\"", modal, StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"{Binding IsRunReportsSelected}\"", modal, StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"{Binding IsSystemInformationSelected}\"", modal, StringComparison.Ordinal);
        Assert.Contains("Click=\"ExportDiagnosticsButton_OnClick\"", modal, StringComparison.Ordinal);
        Assert.Contains("ItemsSource=\"{Binding ActivityItems}\"", modal, StringComparison.Ordinal);
        Assert.Contains("x:DataType=\"vm:MessageCenterActivityItem\"", modal, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.Name=\"{Binding AccessibleText}\"", modal, StringComparison.Ordinal);
        Assert.Contains("IsChecked=\"{Binding IsDebugActivityExpanded, Mode=TwoWay}\"", modal, StringComparison.Ordinal);
        Assert.Contains("IsChecked=\"{Binding IsImportantActivitySelected, Mode=OneWay}\"", modal,
            StringComparison.Ordinal);
        Assert.DoesNotContain("systemFactCard", modal, StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(modal, "Command=\"{Binding CloseCommand}\""));
        Assert.Contains("AutomationProperties.Name=\"{Binding RefreshActionLabel}\"", modal, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.LiveSetting=\"Polite\"", modal, StringComparison.Ordinal);
        string activityStyles = ReadPresentationFile("Styles/MessageCenterStyles.axaml");
        string controlStyles = ReadPresentationFile("Styles/MainWindowControlStyles.axaml");
        Assert.Contains("Border.activityRow:pointerover", activityStyles, StringComparison.Ordinal);
        Assert.Contains("Border.activityRow:focus-visible", activityStyles, StringComparison.Ordinal);
        Assert.Contains("Border.buildBlockerBadge:focus-visible", controlStyles, StringComparison.Ordinal);
        Assert.Contains("NfcAccentBrush", activityStyles, StringComparison.Ordinal);
    }

    /// <summary>Opening or showing the modal focuses Close, and Escape closes the active window overlay.</summary>
    [AvaloniaFact]
    public void MessageCenterFocusesCloseOnEveryOpeningAndHandlesEscape()
    {
        MessageCenterViewModel center = PresentationTestHost.CreateViewModel().MessageCenter;
        var modal = new MessageCenterModal { DataContext = center };
        var window = new Window { Content = modal, Width = 980, Height = 640 };
        AddMessageCenterStyles(window);
        try
        {
            center.OpenCommand.Execute(null);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Button close = modal.FindControl<Button>("CloseButton")!;
            Assert.True(close.IsFocused);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Assert.False(center.IsOpen);
            modal.IsVisible = false;
            Dispatcher.UIThread.RunJobs();
            Assert.False(close.IsFocused);
            center.OpenCommand.Execute(null);
            modal.IsVisible = true;
            Dispatcher.UIThread.RunJobs();
            Assert.True(close.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Warning marks keep a visible hue in both themes instead of reading as body text.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MessageCenterWarningMarksKeepAVisibleHue(bool dark)
    {
        var status = new TextBlock { Classes = { "activityStatus" } };
        var dot = new Border { Classes = { "activityDot" } };
        var window = new Window
        {
            // The severity class sits on the row's severity column, which holds the dot and the status text.
            Content = new StackPanel { Classes = { "activitySeverity", "warning" }, Children = { status, dot } },
            RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
        };
        Uri styles = new("avares://NvtFwCombiner.Presentation.Avalonia/Styles/MessageCenterStyles.axaml");
        window.Styles.Add(new StyleInclude(styles) { Source = styles });
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Color text = Assert.IsType<ISolidColorBrush>(status.Foreground, exactMatch: false).Color;
            // A near-white tint has almost no channel spread and cannot be told apart from body text.
            int spread = Math.Max(text.R, Math.Max(text.G, text.B)) - Math.Min(text.R, Math.Min(text.G, text.B));
            Assert.True(spread >= 128, $"Warning text {text} has channel spread {spread}.");
            Assert.Equal(text, Assert.IsType<ISolidColorBrush>(dot.Background, exactMatch: false).Color);
        }
        finally
        {
            window.Close();
        }
    }

    private static int CountOccurrences(string source, string value)
    {
        return source.Split(value, StringSplitOptions.None).Length - 1;
    }

    private static bool HasClass(XElement element, string className)
    {
        return element.Attribute("Classes")?.Value
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Contains(className, StringComparer.Ordinal) == true;
    }
}
