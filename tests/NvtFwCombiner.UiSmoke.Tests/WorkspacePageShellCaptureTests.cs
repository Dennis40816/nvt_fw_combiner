using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Captures both workspace shells and their inspection disclosure across the existing display variants.</summary>
public sealed class WorkspacePageShellCaptureTests
{
    /// <summary>Page switching preserves the active inspection state at wide and narrow widths in either language and theme.</summary>
    [AvaloniaTheory]
    [InlineData(1280, false, false)]
    [InlineData(1280, false, true)]
    [InlineData(1280, true, false)]
    [InlineData(1280, true, true)]
    [InlineData(980, false, false)]
    [InlineData(980, false, true)]
    [InlineData(980, true, false)]
    [InlineData(980, true, true)]
    public async Task WorkspaceAndInspectionDisclosureRetainTheirFrames(int width, bool dark, bool chinese)
    {
        using var workspace = TempWorkspace.Create("workspace-page-shell-capture");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width, 800, dark, chinese);
        host.Window.WindowState = WindowState.Normal;
        foreach (bool merge in new[] { true, false })
        {
            (merge ? host.Shell.ShowMergeCommand : host.Shell.ShowReplaceCommand).Execute(null);
            host.Render();
            string name = $"page-shell-{(merge ? "merge" : "replace")}-{width}-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}";
            host.Capture(name + "-idle");
            WorkflowInspectionLifecycle inspection = merge ? host.Shell.Merge.Inspection : host.Shell.Replace.Inspection;
            _ = await inspection.StartAsync(host.Shell.Text,
                static (_, _, _) => Task.FromResult(new WorkflowInspectionOperationResult(false, nameof(IOException))),
                TestContext.Current.CancellationToken);
            host.Render();
            ContentControl card = Assert.Single(host.Window.GetVisualDescendants().OfType<ContentControl>(),
                control => ReferenceEquals(control.Content, inspection.Loading));
            Assert.True(card.IsEffectivelyVisible);
            host.Capture(name + "-expanded");
            inspection.Loading.CollapseCommand.Execute(null);
            host.Render();
            Assert.False(card.IsEffectivelyVisible);
            Button reopen = Assert.Single(host.Window.GetVisualDescendants().OfType<Button>(),
                button => ReferenceEquals(button.Command, inspection.Loading.ExpandCommand));
            Assert.True(reopen.IsEffectivelyVisible);
            host.Capture(name + "-collapsed");
        }
    }
}
