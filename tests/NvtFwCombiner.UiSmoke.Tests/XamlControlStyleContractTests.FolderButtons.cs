using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>Folder actions share one icon, compact bounds and localized tooltips without losing context.</summary>
    /// <remarks>Measures the production controls in both themes and languages, including inherited disabled colors.</remarks>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task FolderButtonsShareIconSizeAndLocalizedTooltips(bool dark, bool chinese)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        MainWindowViewModel shell = await Task.Run(
            () => PresentationTestHost.CreateViewModel(language), TestContext.Current.CancellationToken);
        ShellTextResources text = shell.Text;
        var slot = new FirmwareSlotViewModel("dp", "DP Code", "Choose an input file.", FirmwareSlotKind.Dp);
        var card = new FirmwareSlotCard { DataContext = slot, BrowseLabel = text.BrowseLabel };
        var row = new GeneralMappingRow
        {
            DataContext = new GeneralMergeMappingViewModel("mapping", 1, text),
            BrowseLabel = text.BrowseLabel,
            SelectBinTooltip = "Select BIN — mapping 1",
        };
        shell.OutputDelivery.SetBundleEnabled(true);
        var modal = new OutputDeliveryConfirmationModal { DataContext = shell.OutputDelivery, IsOpen = true };
        var historyTrash = new Button
        {
            Classes = { "semanticAction", "iconButton", "danger", "slotClearAction" },
            Content = "Delete",
        };
        var panel = new StackPanel { Children = { card, row, historyTrash, modal } };
        var host = new Window
        {
            Content = panel,
            RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
        };
        host.Resources.MergedDictionaries.Add(new ResourceInclude(ProductionSharedTemplatesUri)
        {
            Source = ProductionSharedTemplatesUri,
        });
        host.Styles.Add(new StyleInclude(ProductionButtonStylesUri) { Source = ProductionButtonStylesUri });
        host.Measure(new Size(1100, 1600));
        host.Arrange(new Rect(0, 0, 1100, 1600));

        Button browse = card.FindControl<Button>("BrowseButton")!;
        Button mappingBrowse = Assert.Single(row.GetVisualDescendants().OfType<Button>(),
            button => button.Classes.Contains("browseAction"));
        Button chooseParent = modal.FindControl<Button>("ChooseParentButton")!;
        Assert.Equal(text.BrowseLabel, ToolTip.GetTip(browse));
        Assert.Equal(text.BrowseLabel, ToolTip.GetTip(mappingBrowse));
        Assert.Equal(text.OutputDeliveryChooseParentLabel, ToolTip.GetTip(chooseParent));
        Assert.Equal(FirmwareSlotCard.FormatBrowseActionLabel(text.BrowseLabel, slot.Title),
            AutomationProperties.GetName(browse));
        Assert.Equal(row.SelectBinTooltip, AutomationProperties.GetName(mappingBrowse));
        Assert.Equal(text.OutputDeliveryChooseParentLabel, AutomationProperties.GetName(chooseParent));

        Button[] buttons = [browse, mappingBrowse, chooseParent];
        foreach (Button button in buttons)
        {
            Assert.Equal(new Size(32, 32), button.Bounds.Size);
            Assert.True(button.Focusable);
            FolderIcon icon = Assert.IsType<FolderIcon>(button.Content);
            Assert.Equal(new Size(24, 24), icon.Bounds.Size);
            Avalonia.Controls.Shapes.Path[] flaps = [.. icon.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>()];
            Assert.Equal(2, flaps.Length);
            Assert.Equal(Color.Parse("#F59E0B"), Assert.IsType<ISolidColorBrush>(flaps[0].Fill, exactMatch: false).Color);
            Assert.Equal(Color.Parse("#FCD34D"), Assert.IsType<ISolidColorBrush>(flaps[1].Fill, exactMatch: false).Color);
            Assert.All(flaps, flap =>
            {
                Assert.Equal(Color.Parse("#111827"), Assert.IsType<ISolidColorBrush>(flap.Stroke, exactMatch: false).Color);
                Assert.Equal(1.5, flap.StrokeThickness);
                Assert.Equal(PenLineJoin.Round, flap.StrokeJoin);
            });

            button.IsEnabled = false;
            host.Measure(new Size(1100, 1600));
            host.Arrange(new Rect(0, 0, 1100, 1600));
            Assert.Equal(1, button.Opacity);
            Assert.All(flaps, flap =>
            {
                Assert.True(icon.TryFindResource("NfcTextDisabledBrush", icon.ActualThemeVariant, out object? disabled));
                Assert.Equal(Assert.IsType<ISolidColorBrush>(disabled, exactMatch: false).Color,
                    Assert.IsType<ISolidColorBrush>(flap.Stroke, exactMatch: false).Color);
            });
            Assert.True(icon.TryFindResource("NfcBorderMutedBrush", icon.ActualThemeVariant, out object? back));
            Assert.True(icon.TryFindResource("NfcSurfaceSubtleBrush", icon.ActualThemeVariant, out object? front));
            Assert.Equal(Assert.IsType<ISolidColorBrush>(back, exactMatch: false).Color,
                Assert.IsType<ISolidColorBrush>(flaps[0].Fill, exactMatch: false).Color);
            Assert.Equal(Assert.IsType<ISolidColorBrush>(front, exactMatch: false).Color,
                Assert.IsType<ISolidColorBrush>(flaps[1].Fill, exactMatch: false).Color);
            button.IsEnabled = true;
        }

        host.Width = 1100;
        host.Height = 1600;
        try
        {
            host.Show();
            RenderIconStates(host);
            AssertFramelessInputStates(host, browse, false, dark);
            AssertFramelessInputStates(host, mappingBrowse, false, dark);
            Button remove = Assert.Single(row.GetVisualDescendants().OfType<Button>(),
                button => button.Classes.Contains("slotClearAction"));
            AssertFramelessInputStates(host, remove, true, dark);
            Assert.Equal(new Size(36, 36), historyTrash.Bounds.Size);
            ContentPresenter historyPresenter = Assert.Single(historyTrash.GetVisualDescendants().OfType<ContentPresenter>(),
                item => item.Name == "PART_ContentPresenter");
            AssertInvisibleIconFrame(historyPresenter);
            historyTrash.IsEnabled = false;
            AssertBrushMatchesThemeToken(historyPresenter.Background, "NfcSurfaceSubtleBrush", dark);
            AssertBrushMatchesThemeToken(historyPresenter.BorderBrush, "NfcBorderMutedBrush", dark);
        }
        finally
        {
            host.Close();
        }
    }
}
