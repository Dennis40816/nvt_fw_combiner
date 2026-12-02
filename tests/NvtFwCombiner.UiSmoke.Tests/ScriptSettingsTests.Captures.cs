using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ScriptSettingsTests
{
    /// <summary>Captures the approved width plus both existing Settings widths, in both themes and languages.</summary>
    [AvaloniaTheory]
    [InlineData(980, 640, false, false)]
    [InlineData(980, 640, false, true)]
    [InlineData(980, 640, true, false)]
    [InlineData(980, 640, true, true)]
    [InlineData(1440, 900, false, false)]
    [InlineData(1440, 900, false, true)]
    [InlineData(1440, 900, true, false)]
    [InlineData(1440, 900, true, true)]
    [InlineData(1584, 997, false, false)]
    [InlineData(1584, 997, false, true)]
    [InlineData(1584, 997, true, false)]
    [InlineData(1584, 997, true, true)]
    public async Task SettingsScriptsCaptureUsesCatalogDataAndApprovedRoles(int width, int height, bool dark, bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-settings-capture");
        System.Collections.Immutable.ImmutableArray<UserScriptInterpreter> interpreters =
        [
            new(new UserScriptInterpreterId("python-main"), UserScriptLanguage.Python, "Python", "3.14"),
            new(new UserScriptInterpreterId("powershell-main"), UserScriptLanguage.PowerShell, "pwsh", "7.6"),
        ];
        RecordingCatalog catalog = new() { Interpreters = interpreters };
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, catalog, width, height, dark, chinese);
        ScriptSettingsViewModel vm = await SelectScriptsAsync(host);
        ScriptSettingsPage page = Page(host);
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync(catalog);

        // Without optional navigation, the Script page cannot be selected or localized.
        RadioButton selected = Assert.Single(host.Window.GetVisualDescendants().OfType<RadioButton>(),
            button => button.IsEffectivelyVisible && button.Classes.Contains("selected"));
        Assert.Equal(SettingsSection.Scripts, selected.CommandParameter);
        Assert.Equal(chinese ? "指令碼" : "Scripts", AutomationProperties.GetName(selected));
        Assert.Equal(snapshot.Globals, vm.Rows.Select(row => row.Entry));
        Assert.Equal([1, 2], vm.Rows.Select(row => row.Order));
        Assert.Equal([vm.Text.Asks, vm.Text.Allowed], vm.Rows.Select(row => row.Badge));
        Assert.Contains(page.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == vm.Text.ExecutionDisabled);

        // The WIP's two combo boxes and fixed/detected version claims cannot pass these actual-port checks.
        TextBox python = page.FindControl<TextBox>("PythonInterpreter")!;
        TextBlock powershell = page.FindControl<TextBlock>("PowerShellInterpreter")!;
        Button browse = page.FindControl<Button>("PythonBrowseAction")!;
        Button contract = page.FindControl<Button>("ScriptContractAction")!;
        Assert.Equal("Python 3.14", python.Text);
        Assert.Equal("pwsh 7.6", powershell.Text);
        Assert.True(python.IsReadOnly);
        Assert.False(python.IsEffectivelyEnabled);
        Assert.False(browse.IsEffectivelyEnabled);
        Assert.False(contract.IsEffectivelyEnabled);
        Assert.Equal(vm.CommonText.BrowseLabel, browse.Content);
        Assert.Equal(vm.Text.ContractUnavailable, AutomationProperties.GetHelpText(contract));
        Assert.Empty(page.GetVisualDescendants().OfType<ComboBox>());
        Assert.Empty(catalog.Saves);

        // The prior 40px text action and character drag glyph violate the approved 34px/six-dot geometry.
        Assert.Equal(dark ? Avalonia.Styling.ThemeVariant.Dark : Avalonia.Styling.ThemeVariant.Light, host.Window.ActualThemeVariant);
        Assert.Equal(32, page.FindControl<Grid>("ScriptTableHeader")!.Bounds.Height);
        Assert.Equal(34, contract.Bounds.Height);
        Assert.Contains("textAction", contract.Classes);
        // A style that sets the link colour must not repaint the disabled link as clickable.
        Assert.True(contract.TryFindResource("NfcTextDisabledBrush", contract.ActualThemeVariant, out object? disabledText));
        Assert.Equal(disabledText, Assert.Single(contract.GetVisualDescendants().OfType<ContentPresenter>(),
            presenter => presenter.Name == "PART_ContentPresenter").Foreground);
        Button add = page.FindControl<Button>("AddScriptAction")!;
        Assert.Contains("primary", add.Classes);
        Assert.Equal(vm.CanAdd, add.IsEffectivelyEnabled);
        Assert.Equal(vm.Text.Add, AutomationProperties.GetName(add));
        Assert.All(vm.Rows, row =>
        {
            Button handle = Handle(host, row);
            Assert.Equal(6, handle.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Ellipse>().Count());
            Assert.Equal(row.DragName, AutomationProperties.GetName(handle));
            Assert.Equal(34, handle.Bounds.Height);
            // A geometry without a stroke leaves the remove button blank.
            Button remove = Assert.Single(page.GetVisualDescendants().OfType<Button>(),
                button => AutomationProperties.GetName(button) == row.RemoveName);
            Assert.NotNull(Assert.IsType<Avalonia.Controls.Shapes.Path>(remove.Content).Stroke);
        });
        Label[] badges = [.. page.GetVisualDescendants().OfType<Label>().Where(label => label.Classes.Contains("reportBadge"))];
        Assert.Equal(2, badges.Length);
        Assert.All(badges, badge => Assert.Equal(FontWeight.SemiBold, badge.FontWeight));
        Assert.StartsWith("⚠", vm.Rows[0].Badge, StringComparison.Ordinal);
        Assert.All(page.FindControl<ListBox>("ScriptRows")!.GetVisualDescendants().OfType<ListBoxItem>(),
            item => Assert.InRange(item.Bounds.Height, 57.5, 58.5));

        // Fixed-width interpreter selectors or overflowing columns fail at the existing compact Settings width.
        foreach (Control control in page.GetVisualDescendants().OfType<Control>()
            .Where(control => control.IsEffectivelyVisible && control is TextBox or Button))
        {
            Point origin = Assert.IsType<Point>(control.TranslatePoint(default, page));
            Assert.True(origin.X >= -0.5);
            Assert.True(origin.X + control.Bounds.Width <= page.Bounds.Width + 0.5);
            Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(control)));
        }
        // Outer modal geometry is covered by SettingsModal tests; this page must fill its actual viewport.
        ScrollViewer viewport = page.GetVisualAncestors().OfType<ScrollViewer>().First();
        Assert.Equal("SettingsContentViewport", viewport.Name);
        Point pageOrigin = Assert.IsType<Point>(page.TranslatePoint(default, viewport));
        Assert.InRange(pageOrigin.X, -0.5, 0.5);
        Assert.InRange(page.Bounds.Width, viewport.Viewport.Width - 0.5, viewport.Viewport.Width + 0.5);

        // A rendered frame is required even when the optional output directory is unset.
        using Avalonia.Media.Imaging.Bitmap? frame = host.Window.GetLastRenderedFrame();
        Assert.NotNull(frame);
        Assert.Equal(new PixelSize(width, height), frame.PixelSize);
        host.Capture($"settings-scripts-{width}x{height}-{(chinese ? "zh-TW" : "en")}-{(dark ? "dark" : "light")}");
    }
}
