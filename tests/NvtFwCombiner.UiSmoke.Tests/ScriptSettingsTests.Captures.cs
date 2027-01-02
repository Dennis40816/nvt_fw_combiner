using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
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
    /// <summary>Captures before layout assertions so the same capture path can produce base comparison pictures.</summary>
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
        RecordingCatalog catalog = new();
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, catalog, width, height, dark, chinese);
        ScriptSettingsViewModel vm = await SelectScriptsAsync(host);
        CaptureSettings(host, $"settings-scripts-{width}x{height}-{(chinese ? "zh-TW" : "en")}-{(dark ? "dark" : "light")}", dark);

        ScriptSettingsPage page = Page(host);
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync(catalog);
        RadioButton selected = Assert.Single(host.Window.GetVisualDescendants().OfType<RadioButton>(),
            button => button.IsEffectivelyVisible && button.Classes.Contains("selected"));
        Assert.Equal(SettingsSection.Scripts, selected.CommandParameter);
        Assert.Equal(chinese ? "指令碼" : "Scripts", AutomationProperties.GetName(selected));
        Assert.Equal(snapshot.Globals, vm.Rows.Select(row => row.Entry));
        Assert.Equal([1, 2], vm.Rows.Select(row => row.Order));
        Assert.Equal([vm.Text.Asks, vm.Text.Asks], vm.Rows.Select(row => row.Badge));

        // The base combines interpreters, disabled actions and notices on the global page.
        Assert.Null(page.FindControl<Button>("ScriptContractAction"));
        Assert.Null(page.FindControl<TextBox>("PythonInterpreter"));
        Assert.Null(page.FindControl<Button>("PythonBrowseAction"));
        Assert.Empty(page.GetVisualDescendants().OfType<ComboBox>());
        // No plain information banner: the information icon carries that line as its tooltip.
        Assert.DoesNotContain(page.GetVisualDescendants().OfType<Border>(),
            control => control.IsEffectivelyVisible && control.Classes.Contains("statusNotice"));
        Assert.False(vm.HasNotice);
        Avalonia.Controls.Shapes.Path hint = page.FindControl<Avalonia.Controls.Shapes.Path>("ScriptExplanationHint")!;
        Assert.Equal(chinese ? "在 Customized Merge 映射完成後依此順序執行，每次建置都須同意。" : "Run in this order after Customized Merge mappings. Each Build requires consent.", ToolTip.GetTip(hint));
        Assert.Empty(catalog.Saves);

        Assert.Equal(32, page.FindControl<Grid>("ScriptTableHeader")!.Bounds.Height);
        Button add = page.FindControl<Button>("AddScriptAction")!;
        Assert.Contains("primary", add.Classes);
        Assert.Equal(vm.CanAdd, add.IsEffectivelyEnabled);
        Assert.Equal(vm.Text.Add, AutomationProperties.GetName(add));
        Assert.All(vm.Rows, row =>
        {
            Button handle = Handle(host, row);
            Assert.Equal(6, handle.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Ellipse>().Count());
            Assert.Equal(row.DragName, AutomationProperties.GetName(handle));
            Assert.Equal(32, handle.Bounds.Height);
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
        AssertScriptColumnsAligned(host, page, vm);
        AssertSettingsGroups(host, chinese);

        foreach (Control control in page.GetVisualDescendants().OfType<Control>()
            .Where(control => control.IsEffectivelyVisible && control is TextBox or Button))
        {
            Point origin = Assert.IsType<Point>(control.TranslatePoint(default, page));
            Assert.True(origin.X >= -0.5);
            Assert.True(origin.X + control.Bounds.Width <= page.Bounds.Width + 0.5);
            Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(control)));
        }
        ScrollViewer viewport = page.GetVisualAncestors().OfType<ScrollViewer>().First();
        Assert.Equal("SettingsContentViewport", viewport.Name);
        Point pageOrigin = Assert.IsType<Point>(page.TranslatePoint(default, viewport));
        Assert.InRange(pageOrigin.X, -0.5, 0.5);
        Assert.InRange(page.Bounds.Width, viewport.Viewport.Width - 0.5, viewport.Viewport.Width + 0.5);
        // The base page has no maximum content width, so this fails at the widest capture.
        StackPanel root = Assert.IsType<StackPanel>(page.Content);
        Assert.Equal(880, root.MaxWidth);
        Assert.InRange(root.Bounds.Width, 1, 880);
        Assert.InRange(Assert.IsType<Point>(root.TranslatePoint(default, page)).X, -0.5, 0.5);
        using Avalonia.Media.Imaging.Bitmap? frame = host.Window.GetLastRenderedFrame();
        Assert.NotNull(frame);
        Assert.Equal(new PixelSize(width, height), frame.PixelSize);
    }

    /// <summary>Interpreters retain catalog metadata beside the independent path settings.</summary>
    [AvaloniaTheory]
    [InlineData(1440, 900)]
    [InlineData(980, 640)]
    public async Task SettingsInterpretersCaptureUsesOnlyCatalogMetadata(int width, int height)
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-interpreters-capture");
        RecordingCatalog catalog = new();
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, catalog, width, height,
            interpreterSettings: new RecordingInterpreterSettings());
        ScriptSettingsViewModel vm = await SelectScriptsAsync(host);
        // The base has no child destination; capture its combined page for the before picture.
        bool hasInterpreters = Enum.TryParse("Interpreters", out SettingsSection destination);
        if (hasInterpreters)
        {
            host.Shell.Settings.SelectSectionCommand.Execute(destination);
            await vm.LoadCommand.ExecutionTask!;
            await vm.InterpreterEditor.LoadCommand.ExecutionTask!;
        }
        CaptureSettings(host, $"settings-interpreters-{width}x{height}-en-light", false);

        // Metadata still comes from the catalog; the editor uses its own settings receipt.
        Assert.True(hasInterpreters);
        ScriptInterpretersPage page = Assert.Single(host.Window.GetVisualDescendants().OfType<ScriptInterpretersPage>(),
            control => control.IsEffectivelyVisible);
        Button emptyClear = page.FindControl<Button>("PowerShellClearAction")!;
        Assert.True(string.IsNullOrEmpty(page.FindControl<TextBox>("PowerShellInterpreter")!.Text));
        Assert.False(emptyClear.IsEffectivelyEnabled);
        Assert.All(page.GetVisualDescendants().OfType<Control>(), control =>
            Assert.Equal(!ReferenceEquals(control, emptyClear) && !control.GetVisualAncestors().Contains(emptyClear),
                control.IsEffectivelyEnabled));
        Assert.Equal(2, page.GetVisualDescendants().OfType<TextBox>().Count());
        Assert.Equal(6, page.GetVisualDescendants().OfType<Button>().Count());
        Assert.Empty(page.GetVisualDescendants().OfType<ComboBox>());
        Assert.Equal("Interpreter settings are not enabled yet.", vm.Text.InterpreterSettingsUnavailable);
        _ = Assert.Single(page.GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains("statusNotice"));
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync(catalog);
        Assert.Equal(snapshot.Interpreters.Select(item => (item.Name, Version: item.Version!)),
            vm.Interpreters.Select(row => (row.Name, row.Version)));
        Assert.Equal(vm.Interpreters.Select(row => row.Name),
            page.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Classes.Contains("strongText")).Select(text => text.Text));
        Assert.Equal(880, Assert.IsType<StackPanel>(page.Content).MaxWidth);
        Assert.Equal(vm.Interpreters.Select(row => row.Version),
            page.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Classes.Contains("monoText")).Select(text => text.Text));
        AssertSettingsGroups(host, false);
        Assert.Empty(catalog.Saves);
    }

    /// <summary>Group labels ship today even when the optional catalog is not wired.</summary>
    [AvaloniaTheory]
    [InlineData(1440, 900, false)]
    [InlineData(1440, 900, true)]
    [InlineData(980, 640, false)]
    [InlineData(980, 640, true)]
    public async Task SettingsGeneralWithoutCatalogCaptureShowsGroupedRail(int width, int height, bool darkChinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("settings-groups-capture");
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, width: width, height: height,
            dark: darkChinese, chinese: darkChinese);
        host.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.Overview);
        CaptureSettings(host, $"settings-general-no-catalog-{width}x{height}-{(darkChinese ? "zh-TW-dark" : "en-light")}", darkChinese);

        // The base rail has no group labels and still constructs an invisible optional destination.
        AssertSettingsGroups(host, darkChinese);
        Assert.Null(host.Shell.Settings.Scripts);
        Assert.DoesNotContain(host.Window.GetVisualDescendants().OfType<RadioButton>(),
            item => item.IsEffectivelyVisible && Equals(item.CommandParameter, SettingsSection.Scripts));
        Assert.DoesNotContain(host.Window.GetVisualDescendants().OfType<Button>(),
            item => item.IsEffectivelyVisible && item.Classes.Contains("settingsChildItem"));
        Assert.True(host.Shell.Settings.IsOverviewSelected);
    }

    /// <summary>The shared Config entry ships today, so its open state is captured without a catalog.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SettingsConfigWithoutCatalogCaptureShowsFlatSelectedChild(bool darkChinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("settings-config-capture");
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, dark: darkChinese, chinese: darkChinese);
        host.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await host.Shell.Settings.EventBufferFormatLoadTask;
        CaptureSettings(host, $"settings-config-no-catalog-1440x900-{(darkChinese ? "zh-TW-dark" : "en-light")}", darkChinese);

        // Core flat ghosts show the selected child with their active fill.
        Button selected = Assert.Single(host.Window.GetVisualDescendants().OfType<Button>(), item =>
            item.IsEffectivelyVisible && item.Classes.Contains("settingsChildItem") && item.Classes.Contains("selected"));
        // The active fill arrives through the role's transition; read the settled value.
        selected.Classes.Add("reducedMotion");
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Assert.True(selected.TryFindResource("NfcAccentSurfaceBrush", selected.ActualThemeVariant, out object? fill));
        Assert.Equal(Assert.IsType<SolidColorBrush>(fill).Color,
            Assert.IsType<ISolidColorBrush>(XamlControlStyleContractTests.CoreButtonFrame(selected).Background, exactMatch: false).Color);
    }

    private static void CaptureSettings(MergeOutputLayoutTestHost host, string name, bool dark)
    {
        host.Shell.SelectedTheme = dark ? "Dark" : "Light";
        host.Window.RequestedThemeVariant = dark ? Avalonia.Styling.ThemeVariant.Dark : Avalonia.Styling.ThemeVariant.Light;
        host.Render();
        host.Capture(name);
        Assert.Equal(dark ? Avalonia.Styling.ThemeVariant.Dark : Avalonia.Styling.ThemeVariant.Light, host.Window.ActualThemeVariant);
    }
}
