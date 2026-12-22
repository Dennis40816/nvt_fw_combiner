using System.Xml.Linq;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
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
