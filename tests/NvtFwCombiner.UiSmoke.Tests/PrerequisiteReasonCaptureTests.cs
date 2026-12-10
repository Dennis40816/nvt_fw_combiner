using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Shows on the real Merge page which TP fact an input waits for, in both themes and languages.</summary>
public sealed class PrerequisiteReasonCaptureTests
{
    /// <summary>NT51925 waits for the TP Common FW version and NT51950 DP waits for the TP IC count.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task WaitingInputsNameTheTpFactOnScreen(bool dark, bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("prerequisite-reason-capture");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, 1280, 800, dark, chinese);
        string suffix = $"{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}";

        host.Shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        host.Shell.WorkflowSession.SelectedIc = "NT51925";
        host.Render();
        FirmwareSlotViewModel dp = Dp(host);
        AssertShown(host, dp.SelectionReadinessLabel);
        host.Capture($"wait-reason-nt51925-{suffix}");

        host.Shell.WorkflowSession.SelectedIc = "NT51950";
        using var golden = StandardMergeGoldenManifest.Load();
        JsonElement inputs = golden.CaseByIc("51950", "51950-dp-256k").GetProperty("inputs");
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeDp,
            golden.ManifestPath(inputs.GetProperty("dp-input")), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        FirmwareSlotFactViewModel pending = Assert.Single(Dp(host).FirmwareFacts);
        Assert.True(pending.IsPendingInput);
        AssertShown(host, pending.Value);
        host.Capture($"wait-reason-nt51950-{suffix}");
    }

    private static FirmwareSlotViewModel Dp(MergeOutputLayoutTestHost host)
    {
        return host.Shell.Merge.MergeSlots.Single(static slot => slot.SlotId == CompositionSlotIds.MergeDp);
    }

    private static void AssertShown(MergeOutputLayoutTestHost host, string text)
    {
        Assert.Contains(host.Window.GetVisualDescendants().OfType<TextBlock>(), block =>
            block.IsEffectivelyVisible && block.Text == text);
    }
}
