using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>The staged IC state port changes current screens without changing canonical support or run data.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed partial class IcFileModifiedMarksTests
{
    /// <summary>Omitting the optional port preserves the picker width, plain support cells and confirmation.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NoPortKeepsExistingScreens(bool darkChinese)
    {
        using var workspace = TempWorkspace.Create("ic-marks-absent");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            dark: darkChinese, chinese: darkChinese);
        host.Shell.SelectedTheme = darkChinese ? "Dark" : "Light";
        host.Render();
        ComboBox picker = Picker(host);
        Assert.Equal(154, picker.Width);
        Assert.True(picker.Focus(NavigationMethod.Tab));
        host.Window.KeyTextInput("NT51932");
        host.Render();
        Assert.Equal("NT51932", host.Shell.WorkflowSession.SelectedIc);
        Assert.Same(host.Shell.IcFiles.SelectedChoice, picker.SelectedItem);
        host.Shell.WorkflowSession.SelectedIc = "NT51929";
        host.Render();
        AssertNoVisibleBadge(host.Window);
        Assert.All(host.Shell.IcFiles.Choices, static choice => Assert.False(choice.IsUserModified));
        host.Capture($"ic-marks-absent-{Theme(darkChinese)}-picker");

        ShowMatrix(host);
        SupportMatrixIcRowViewModel row = MatrixRow(host, "NT51929");
        Assert.False(row.FileMark!.IsUserModified);
        PresentationHostServices reference = await ReportControlTestHost.CreateServicesAsync(workspace);
        await foreach (CanonicalCapabilityCatalogLoadUpdate update in reference.CanonicalCatalogLoader.LoadAsync(
            TestContext.Current.CancellationToken))
        {
            _ = update;
        }

        var baseline = new SupportMatrixPresentationViewModel(reference.SupportMatrix);
        baseline.Refresh(host.Shell.Text);
        Assert.NotEmpty(baseline.IcRows);
        Assert.Equal(baseline.IcRows.SelectMany(static item => item.Cells)
                .Select(static cell => (cell.IcId, cell.WorkflowLabel, cell.StatusLabel, cell.AccessibleLabel)),
            host.Shell.Settings.SupportMatrix.IcRows.SelectMany(static item => item.Cells)
                .Select(static cell => (cell.IcId, cell.WorkflowLabel, cell.StatusLabel, cell.AccessibleLabel)));
        Assert.Equal(darkChinese ? "可用" : "Available", row.Cells[0].StatusLabel);
        Assert.All(host.Shell.Settings.SupportMatrix.IcRows.SelectMany(static item => item.Cells),
            cell => Assert.DoesNotContain(host.Shell.Text.SupportMatrixContractOnlyLabel, cell.StatusLabel, StringComparison.Ordinal));
        AssertNoVisibleBadge(host.Window);
        host.Capture($"ic-marks-absent-{Theme(darkChinese)}-matrix");
        host.Shell.CloseSettingsCommand.Execute(null);

        await OpenConfirmationAsync(host, workspace);
        OutputDeliveryConfirmationModal modal = Confirmation(host);
        Assert.False(host.Shell.OutputDelivery.IsIcFileModified);
        Assert.False(modal.FindControl<Border>("IcFileWarning")!.IsEffectivelyVisible);
        AssertNoVisibleBadge(modal);
        Assert.Empty(host.Shell.OutputDelivery.IcFileChanges);
        host.Capture($"ic-marks-absent-{Theme(darkChinese)}-confirmation");
        host.Shell.OutputDelivery.CancelCommand.Execute(null);
    }

    /// <summary>Selected/drop-down marks, supported cells and confirmation share the same localized badge.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ModifiedIcAppearsInAllScreensWithKeyboardChanges(bool darkChinese)
    {
        using var workspace = TempWorkspace.Create("ic-marks-visible");
        var session = new FakeIcFileStateSession();
        IcFileStateSnapshot snapshot = ModifiedSnapshot(session);
        session.QueueReload(snapshot);
        _ = await session.ReloadAsync(TestContext.Current.CancellationToken);
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            dark: darkChinese, chinese: darkChinese, icFileStateSession: session);
        // The window applies its stored theme preference while it opens, so choose the theme as a user does.
        host.Shell.SelectedTheme = darkChinese ? "Dark" : "Light";
        host.Shell.WorkflowSession.SelectedIc = "NT51932";
        host.Render();
        ComboBox picker = Picker(host);
        string badge = darkChinese ? "已修改" : "Modified";
        Assert.Equal($"NT51932, {badge}", AutomationProperties.GetName(picker));
        Assert.False(host.Shell.IcFiles.For("NT51929").IsUserModified);
        Assert.True(picker.Focus(NavigationMethod.Tab));
        AssertVisibleBadge(Assert.IsType<Grid>(picker.Parent), badge);
        Assert.Equal(154, picker.Width);
        picker.IsDropDownOpen = true;
        host.Render();
        IcFileChoiceViewModel choice = Assert.Single(host.Shell.IcFiles.Choices, static item => item.IcId == "NT51932");
        ComboBoxItem item = Assert.IsType<ComboBoxItem>(picker.ContainerFromItem(choice));
        Assert.Equal(choice.AccessibleName, AutomationProperties.GetName(item));
        AssertVisibleBadge(item, badge);
        host.Capture($"ic-marks-modified-{Theme(darkChinese)}-picker");
        picker.IsDropDownOpen = false;

        ShowMatrix(host);
        SupportMatrixIcRowViewModel row = MatrixRow(host, "NT51932");
        Assert.True(row.FileMark!.IsUserModified);
        Assert.All(row.Cells.Where(static cell => cell.Routes.Any(static route => route.IsAuthoringAvailable)),
            cell => Assert.Equal(host.Shell.Text.SupportMatrixContractOnlyLabel, cell.StatusLabel));
        Assert.All(row.Cells.Where(static cell => !cell.Routes.Any(static route => route.IsAuthoringAvailable)),
            static cell => Assert.Equal("—", cell.StatusLabel));
        Border header = Assert.Single(host.Window.GetVisualDescendants().OfType<Border>(),
            control => control.Classes.Contains("supportMatrixIcHeader") && ReferenceEquals(control.DataContext, row));
        AssertVisibleBadge(header, badge);
        AssertBadgeLeavesNamesAligned(host, header);
        Assert.True(header.Focus(NavigationMethod.Tab));
        Assert.Equal($"NT51932, {badge}", AutomationProperties.GetName(header));
        // The default adorner would cover the badge, so the header draws its own ring.
        Assert.Null(header.FocusAdorner);
        Assert.Equal(new Thickness(2), header.BorderThickness);
        Assert.Equal(darkChinese ? ThemeVariant.Dark : ThemeVariant.Light, host.Window.ActualThemeVariant);
        host.Capture($"ic-marks-modified-{Theme(darkChinese)}-matrix");
        host.Shell.CloseSettingsCommand.Execute(null);

        await OpenConfirmationAsync(host, workspace);
        OutputDeliveryConfirmationModal modal = Confirmation(host);
        AssertVisibleBadge(modal, badge);
        Assert.True(modal.FindControl<Border>("IcFileWarning")!.IsEffectivelyVisible);
        string warning = darkChinese ? "此 IC 檔案已標記為使用者修改。" : "This IC file is marked as user-modified.";
        _ = Assert.Single(modal.GetVisualDescendants().OfType<TextBlock>(),
            control => control.IsEffectivelyVisible && control.Text == warning);
        Assert.True(host.Shell.OutputDelivery.CanConfirm);
        host.Capture($"ic-marks-modified-{Theme(darkChinese)}-confirmation");
        ToggleButton link = modal.FindControl<ToggleButton>("SeeIcFileChanges")!;
        Assert.Equal(darkChinese ? "查看變更" : "See changes", AutomationProperties.GetName(link));
        Assert.True(link.Focus(NavigationMethod.Tab));
        host.Window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        host.Window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        host.Render();
        Assert.True(host.Shell.OutputDelivery.ShowsIcFileChanges);
        // The expanded link keeps its link color; the default checked color is invisible on the warning surface.
        ContentPresenter linkText = Assert.Single(link.GetVisualDescendants().OfType<ContentPresenter>(),
            static presenter => presenter.Name == "PART_ContentPresenter");
        Assert.Equal(Assert.IsType<ISolidColorBrush>(link.Foreground, exactMatch: false).Color,
            Assert.IsType<ISolidColorBrush>(linkText.Foreground, exactMatch: false).Color);
        // Expanding keeps keyboard focus on the link, so its focus ring must stay.
        Assert.True(link.IsFocused);
        Assert.True(host.Window.TryFindResource("NfcAccentStrongBrush", host.Window.ActualThemeVariant, out object? ring));
        Assert.Equal(Assert.IsType<ISolidColorBrush>(ring, exactMatch: false).Color,
            Assert.IsType<ISolidColorBrush>(linkText.BorderBrush, exactMatch: false).Color);
        Assert.Equal(new Thickness(2), linkText.BorderThickness);
        Assert.Equal(
            [new IcFileChangeRow("size", "4096", "8192", "overrides/demo.yaml", "7"),
             new IcFileChangeRow("added", "—", "custom", "user/ic.yaml", "—"),
             new IcFileChangeRow("removed", "false", "—", "user/ic.yaml", "9")],
            host.Shell.OutputDelivery.IcFileChanges);
        ItemsControl changes = modal.FindControl<ItemsControl>("IcFileChangesList")!;
        string[] values = [.. changes.GetVisualDescendants().OfType<SelectableTextBlock>().Select(static text => text.Text ?? string.Empty)];
        Assert.Equal(["size", "4096", "8192", "overrides/demo.yaml:7", "added", "—", "custom", "user/ic.yaml:—",
            "removed", "false", "—", "user/ic.yaml:9"], values);
        host.Capture($"ic-marks-modified-{Theme(darkChinese)}-changes");
        host.Shell.OutputDelivery.CancelCommand.Execute(null);
    }
}
