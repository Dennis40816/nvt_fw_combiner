using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Opt-in card captures from the real workflow pages for design comparison.</summary>
public sealed class OutputLayoutVisualScreenshots
{
    /// <summary>Captures the closed, first-level and leaf states in both supported themes.</summary>
    [AvaloniaTheory]
    [InlineData("std951", false)]
    [InlineData("std951", true)]
    [InlineData("std928", false)]
    [InlineData("std928", true)]
    [InlineData("ab", false)]
    [InlineData("ab", true)]
    [InlineData("ab951", false)]
    [InlineData("ab951", true)]
    [InlineData("replace", false)]
    [InlineData("replace", true)]
    [InlineData("conflict", false)]
    [InlineData("conflict", true)]
    public async Task CaptureThreeDisclosureStates(string scene, bool dark)
    {
        string? directory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
        if (string.IsNullOrWhiteSpace(directory)) { return; }
        using var workspace = TempWorkspace.Create("output-layout-visual");
        if (scene == "replace")
        {
            await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(
                workspace, height: 2400, dark: dark, chinese: true);
            await host.LoadCtrlRamAsync();
            Assert.Equal(2, host.Shell.Replace.ReplaceSlots.Count(static slot => slot.HasFile));
            await CaptureStatesAsync(host.Window, host.Panel, directory, scene, dark);
        }
        else
        {
            await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
                workspace, height: 2400, dark: dark, chinese: scene != "ab951");
            switch (scene)
            {
                case "ab951":
                    UiLaunchOptions options = UiLaunchOptions.Parse(Ab951VisualInputs.Arguments(workspace));
                    Assert.Empty(options.Issues);
                    host.Shell.ShowHomeCommand.Execute(null);
                    await MainWindow.ApplyAbMergeLaunchAsync(host.Shell, options.AbMerge!, TestContext.Current.CancellationToken);
                    await host.Shell.WorkflowSession.SetSlotFileAsync("ldc-input", Ab951VisualInputs.Ldc(workspace), TestContext.Current.CancellationToken);
                    await host.SettleAsync();
                    Assert.Equal(4, host.Shell.Merge.AbMergeSlots.Count(static slot => slot.HasFile));
                    Assert.Equal("0x100000 · 1024 KiB", host.Model.HeaderCapacity);
                    host.Panel.Width = 430;
                    host.Render();
                    break;
                case "std951":
                    // This canonical case supplies DP and TP; no NT51951 LDC fixture is declared.
                    await host.LoadStandardAsync("NT51951", "51951-dp-512k");
                    Assert.Equal(2, host.Shell.Merge.MergeSlots.Count(static slot => slot.HasFile));
                    break;
                case "std928":
                    await host.LoadStandardAsync("NT51928", "nt51928-gen-flash");
                    Assert.Equal(3, host.Shell.Merge.MergeSlots.Count(static slot => slot.HasFile));
                    break;
                case "ab":
                    await host.LoadAbAsync();
                    Assert.Equal(3, host.Shell.Merge.AbMergeSlots.Count(static slot => slot.HasFile));
                    break;
                case "conflict":
                    await LoadOverlapAsync(host);
                    Assert.Contains(host.Model.Segments,
                        static segment => segment.DiagnosticSeverity == MemoryDiagnosticSeverity.Error);
                    Assert.False(host.Shell.Merge.PreviewMergeCommand.CanExecute(null));
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(scene));
            }
            await CaptureStatesAsync(host.Window, host.Panel, directory, scene, dark);
        }
    }

    internal static async Task LoadOverlapAsync(MergeOutputLayoutTestHost host)
    {
        using var golden = StandardMergeGoldenManifest.Load();
        JsonElement inputs = golden.CaseByIc("51951", "51951-dp-512k").GetProperty("inputs");
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        host.Shell.Merge.GeneralMergeOutputLength = "0x80000";
        GeneralMergeMappingViewModel first = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        first.TargetStartAddress = "0x0";
        first.Length = "0x10000";
        await host.Shell.WorkflowSession.SetSlotFileAsync(first.MappingId,
            golden.ManifestPath(inputs.GetProperty("dp-input")), TestContext.Current.CancellationToken);
        host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        GeneralMergeMappingViewModel second = host.Shell.Merge.GeneralMergeMappings[1];
        second.TargetStartAddress = "0x8000";
        second.Length = "0x10000";
        await host.Shell.WorkflowSession.SetSlotFileAsync(second.MappingId,
            golden.ManifestPath(inputs.GetProperty("tp-input")), TestContext.Current.CancellationToken);
        await host.SettleAsync();
    }

    private static async Task CaptureStatesAsync(MainWindow window, OutputLayoutPanel panel,
        string directory, string scene, bool dark)
    {
        string theme = dark ? "dark" : "light";
        await CaptureCardAsync(window, panel, directory, $"{scene}-collapsed-{theme}");
        if (scene == "ab951") { OutputLayoutVisualMetrics.CaptureStates(window, panel, directory, theme); }
        OutputLayoutRowList tree = panel.FindControl<OutputLayoutRowList>("LayoutTree")!;
        int root = tree.Nodes.ToList().FindIndex(node => scene == "conflict" ? node.HasProblem :
            node.Node.Kind == MemoryLayoutNodeKind.Input);
        if (root < 0) { root = tree.Nodes.ToList().FindIndex(node => !node.IsHatched); }
        Assert.True(root >= 0);
        OpenRow(window, panel, root);
        await CaptureCardAsync(window, panel, directory, $"{scene}-expanded-{theme}");
        if (scene == "ab951") { OutputLayoutVisualMetrics.CaptureStates(window, panel, directory, theme, dimmed: true); }
        OpenRow(window, panel, root, leaf: true);
        await CaptureCardAsync(window, panel, directory, $"{scene}-leaf-{theme}");
    }

    /// <summary>Opens the real display-tree rows through their disclosure automation.</summary>
    private static void OpenRow(MainWindow window, OutputLayoutPanel panel, int row, bool leaf = false)
    {
        if (leaf)
        {
            OutputLayoutRowList tree = panel.FindControl<OutputLayoutRowList>("LayoutTree")!;
            string[]? customer = CustomerPath(tree.Nodes[row], []);
            if (customer is not null) { tree.OpenPath = customer; window.UpdateLayout(); return; }
        }
        Button[] buttons = [.. panel.GetVisualDescendants().OfType<Button>().Where(static button => button.IsEffectivelyVisible)];
        string id = $"OutputLayout.Row.{row}";
        Button? target = leaf
            ? buttons.Where(button => AutomationProperties.GetAutomationId(button)?.StartsWith(id + ".", StringComparison.Ordinal) == true && IsLeaf(button))
                .OrderByDescending(button => ((OutputLayoutNodeViewModel)button.DataContext!).HasProblem)
                .ThenByDescending(button => ((OutputLayoutNodeViewModel)button.DataContext!).Node.Declaration?.Kind == NvtFwCombiner.Domain.Firmware.FirmwareRegionKind.CustomerInformation)
                .ThenByDescending(button => ((OutputLayoutNodeViewModel)button.DataContext!).Node.Declaration is not null)
                .ThenBy(button => ((OutputLayoutNodeViewModel)button.DataContext!).IsHatched).FirstOrDefault()
            : buttons.FirstOrDefault(button => AutomationProperties.GetAutomationId(button) == id);

        // A General mapping can itself be a leaf, with no child level to open.
        if (leaf && target is null)
        {
            Assert.Contains(buttons, button => AutomationProperties.GetAutomationId(button) == id);
            return;
        }
        Assert.NotNull(target);
        ControlAutomationPeer.CreatePeerForElement(target).GetProvider<IExpandCollapseProvider>()!.Expand();
        window.UpdateLayout();

        static string[]? CustomerPath(OutputLayoutNodeViewModel node, string[] ancestors)
        {
            string[] path = [.. ancestors, node.Id];
            if (node.Node.Declaration?.Kind == NvtFwCombiner.Domain.Firmware.FirmwareRegionKind.CustomerInformation) { return path; }
            foreach (OutputLayoutNodeViewModel child in node.Children)
            {
                if (CustomerPath(child, path) is { } found) { return found; }
            }
            return null;
        }

        static bool IsLeaf(Button button)
        {
            return button.DataContext switch
            {
                MemoryCoverageSegmentViewModel segment => segment.DisplayParts.Count == 0,
                OutputLayoutNodeViewModel node => node.Children.Count == 0,
                _ => false,
            };
        }
    }

    private static async Task CaptureCardAsync(MainWindow window, OutputLayoutPanel panel,
        string directory, string name)
    {
        // Keep the real page and scroll owner; only the saved frame is cropped.
        panel.BringIntoView();
        using Bitmap frame = await window.CaptureSettledFrameAsync(name);
        Rect bounds = new Rect(panel.Bounds.Size).TransformToAABB(panel.TransformToVisual(window)!.Value).Inflate(6);
        double scale = window.RenderScaling;
        var crop = new PixelRect((int)Math.Floor(bounds.X * scale), (int)Math.Floor(bounds.Y * scale),
            (int)Math.Ceiling(bounds.Width * scale), (int)Math.Ceiling(bounds.Height * scale));
        Assert.True(new PixelRect(frame.PixelSize).Contains(crop), $"Card is clipped in {name}: {crop}");
        using var image = new WriteableBitmap(crop.Size, frame.Dpi, frame.Format, frame.AlphaFormat);
        using (Avalonia.Platform.ILockedFramebuffer pixels = image.Lock())
        {
            frame.CopyPixels(crop, pixels.Address, pixels.RowBytes * pixels.Size.Height, pixels.RowBytes);
        }
        _ = Directory.CreateDirectory(directory);
        image.SavePng(Path.Combine(directory, name + ".png"));
        if (name.StartsWith("ab951-", StringComparison.Ordinal))
        {
            OutputLayoutVisualMetrics.Write(panel, directory, name);
        }
    }
}
