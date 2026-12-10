// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Compares AB and Event Buffer screen flows across the two firmware sources.</summary>
public sealed partial class ReportReloadParityTests
{
    /// <summary>Both sources publish the same AB slots, readiness and layout after loading and reinspection.</summary>
    [AvaloniaTheory]
    [InlineData("NT51929", "nt51929-ab-t05-d06", "dp-ab-input,tp-a-input,tp-b-input", false)]
    [InlineData("NT51929", "nt51929-ab-t05-d06", "dp-ab-input,tp-b-input,tp-a-input", true)]
    [InlineData("NT51929", "nt51929-ab-t05-d06", "tp-a-input,dp-ab-input,tp-b-input", false)]
    [InlineData("NT51929", "nt51929-ab-t05-d06", "tp-a-input,tp-b-input,dp-ab-input", true)]
    [InlineData("NT51929", "nt51929-ab-t05-d06", "tp-b-input,dp-ab-input,tp-a-input", false)]
    [InlineData("NT51929", "nt51929-ab-t05-d06", "tp-b-input,tp-a-input,dp-ab-input", true)]
    [InlineData("NT51950", "nt51950-ab-osd-d03t02-20260924", "dp-ab-input,tp-a-input,tp-b-input", false)]
    [InlineData("NT51950", "nt51950-ab-osd-d03t02-20260924", "tp-b-input,tp-a-input,dp-ab-input", true)]
    public async Task AbLoadedAndRefreshedScreenMatchesV2Async(string ic, string caseId, string order, bool chinese)
    {
        ArgumentNullException.ThrowIfNull(ic);
        ArgumentNullException.ThrowIfNull(caseId);
        ArgumentNullException.ThrowIfNull(order);
        using TempWorkspace workspace = TempWorkspace.Create("ab-screen-parity");
        Dictionary<string, string> paths = WriteInputs(workspace, ExperienceIds.AbMerge, caseId, null, null);
        (MainWindowViewModel v2, MainWindowViewModel current) = await CreateScreenModelsAsync();

        JsonObject expected = await LoadAndRefreshAbScreenAsync(v2, ic, order, paths, chinese);
        JsonObject actual = await LoadAndRefreshAbScreenAsync(current, ic, order, paths, chinese);

        DeliveredReportComparison.AssertEqual(expected, actual, "AB.Screen");
    }

    /// <summary>A topology change shows the same rejected input state and recovers the same single-chip screen.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AbTopologyScreenMatchesV2Async(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-topology-screen-parity");
        byte[] dp = new byte[0x80000];
        WriteUiAbCmi(dp, 0, 0x06, 0x05, 0x123);
        WriteUiAbCmi(dp, 0x40000, 0x07, 0x08, 0x456);
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            ["dp-ab-input"] = workspace.Write("dp.bin", dp),
            ["tp-a-input"] = workspace.Write("a.bin", CreateUiAbFormatTpImage(0x84, 1)),
            ["tp-b-input"] = workspace.Write("b.bin", CreateUiAbFormatTpImage(0x84, 1)),
        };
        (MainWindowViewModel v2, MainWindowViewModel current) = await CreateScreenModelsAsync();

        JsonObject expected = await ChangeAbTopologyScreenAsync(v2, paths, chinese);
        JsonObject actual = await ChangeAbTopologyScreenAsync(current, paths, chinese);

        DeliveredReportComparison.AssertEqual(expected, actual, "AB.Topology.Screen");
    }

    /// <summary>The desktop Preview command ends with the same successful screen, report actions and readiness.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AbDesktopPreviewScreenMatchesV2Async(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-preview-screen-parity");
        Dictionary<string, string> paths = WriteInputs(workspace, ExperienceIds.AbMerge,
            "nt51950-ab-osd-d03t02-20260924", null, null);
        (MainWindowViewModel v2, MainWindowViewModel current) = await CreateScreenModelsAsync();

        JsonObject expected = await PreviewAbScreenAsync(v2, paths, chinese);
        JsonObject actual = await PreviewAbScreenAsync(current, paths, chinese);

        DeliveredReportComparison.AssertEqual(expected, actual, "AB.DesktopPreview.Screen");
    }

    /// <summary>The accepted raw Event Buffer names and their expanded slot facts match on both sources.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EventBufferShownNamesScreenMatchesV2Async(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("event-buffer-names-parity");
        string a = workspace.Write("TPA_STLA.bin", CreateUiAbFormatTpImage(0xA3, 1));
        string b = workspace.Write("TPB_INX.bin", CreateUiAbFormatTpImage(0xA4, 1));
        (MainWindowViewModel v2, MainWindowViewModel current) = await CreateScreenModelsAsync();

        JsonObject expected = await LoadFormatAbScreenAsync(v2, a, b, chinese);
        JsonObject actual = await LoadFormatAbScreenAsync(current, a, b, chinese);

        Assert.Contains(v2.Merge.AbMergeSlots.SelectMany(static slot => slot.FirmwareFacts),
            static fact => fact.Value == "Auto STLA v1 (0xA3)");
        Assert.Contains(v2.Merge.AbMergeSlots.SelectMany(static slot => slot.FirmwareFacts),
            static fact => fact.Value == "Auto INX v7 (0xA4)");
        DeliveredReportComparison.AssertEqual(expected, actual, "EventBuffer.Names.Screen");
    }

    /// <summary>Saving or reloading recognition rules preserves the same shown facts, errors and recovery state.</summary>
    [AvaloniaTheory]
    [InlineData("active", false)]
    [InlineData("active", true)]
    [InlineData("standard", false)]
    [InlineData("standard", true)]
    [InlineData("replace", false)]
    [InlineData("replace", true)]
    [InlineData("failure", false)]
    [InlineData("failure", true)]
    [InlineData("reload", false)]
    [InlineData("reload", true)]
    [InlineData("alias", false)]
    [InlineData("alias", true)]
    public async Task EventBufferReapplyScreenMatchesV2Async(string context, bool chinese)
    {
        ArgumentNullException.ThrowIfNull(context);
        using TempWorkspace workspace = TempWorkspace.Create("event-buffer-reapply-parity");
        string a = workspace.Write("a.bin", CreateUiAbFormatTpImage(SyntheticAbFormatFamily.PrimaryRaw, 1));
        byte secondFormat = context == "failure" ? SyntheticAbFormatFamily.SecondaryRaw : SyntheticAbFormatFamily.PrimaryRaw;
        string b = workspace.Write("b.bin", CreateUiAbFormatTpImage(secondFormat, 1));
        // Dedicated hosts: the shared fixture hosts keep the built-in catalog for the other report cases.
        (CompositionHostServices v2Host, CompositionHostServices icHost) = await CreateSyntheticFormatHostsAsync(workspace);
        MainWindowViewModel v2 = await PresentationTestHost.CreateViewModelAsync(v2Host, TestContext.Current.CancellationToken);
        MainWindowViewModel current = await PresentationTestHost.CreateViewModelAsync(icHost, TestContext.Current.CancellationToken);
        JsonObject v2Loaded = await LoadFormatAbScreenAsync(v2, a, b, chinese);
        JsonObject icLoaded = await LoadFormatAbScreenAsync(current, a, b, chinese);
        File.Delete(a);
        File.Delete(b);
        JsonObject expected = await ReapplyFormatScreenAsync(v2, v2Host, v2Loaded, context);
        JsonObject actual = await ReapplyFormatScreenAsync(current, icHost, icLoaded, context);

        DeliveredReportComparison.AssertEqual(expected, actual, "EventBuffer.Reapply.Screen");
    }

    private static async Task<(CompositionHostServices V2, CompositionHostServices Ic)> CreateSyntheticFormatHostsAsync(
        TempWorkspace workspace)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        CanonicalCapabilityPolicySnapshot policy = BuiltInCanonicalCapabilityPolicy.Load();
        CompositionHostServices v2 = await BuiltInFirmwareComparisonTestSupport.CreateHostAsync(false, policy, cancellationToken,
            syntheticAbFormat: true, configurationPath: workspace.PathFor("v2-format.json"));
        CompositionHostServices ic = await BuiltInFirmwareComparisonTestSupport.CreateHostAsync(true, policy, cancellationToken,
            syntheticAbFormat: true, configurationPath: workspace.PathFor("ic-format.json"));
        foreach (CompositionHostServices host in new[] { v2, ic })
        {
            await SaveScreenFormatDefaultsAsync(host);
        }
        return (v2, ic);
    }

    private static async Task<JsonObject> LoadAndRefreshAbScreenAsync(MainWindowViewModel model, string ic,
        string order, Dictionary<string, string> paths, bool chinese)
    {
        model.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
        model.ShowMergeCommand.Execute(null);
        model.WorkflowSession.SelectedIc = ic;
        model.WorkflowSession.SelectedNumber = "single";
        model.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        JsonObject stages = new() { ["Empty"] = MergeScreen(model) };
        string[] slots = order.Split(',');
        for (int index = 0; index < slots.Length; index++)
        {
            await model.WorkflowSession.SetSlotFileAsync(slots[index], paths[slots[index]], TestContext.Current.CancellationToken);
            Assert.Equal(index == slots.Length - 1, model.Merge.CanBuildMerge);
            stages.Add(slots[index], MergeScreen(model));
        }
        Assert.All(model.Merge.MergeSlots, static slot => Assert.True(slot.HasFile));
        await model.WorkflowSession.RefreshSelectedMergeFirmwareInspectionsAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(model.Merge.CanBuildMerge, model.Merge.MergeReadinessStatus);
        stages.Add("Refreshed", MergeScreen(model));
        return stages;
    }

    private static async Task<JsonObject> ChangeAbTopologyScreenAsync(MainWindowViewModel model,
        Dictionary<string, string> paths, bool chinese)
    {
        JsonObject stages = await LoadAndRefreshAbScreenAsync(model, "NT51950", "tp-a-input,tp-b-input,dp-ab-input", paths, chinese);
        model.WorkflowSession.SelectedNumber = "cascade";
        await model.Merge.Inspection.ActiveTask;
        FirmwareSlotViewModel dp = Assert.Single(model.Merge.MergeSlots, static slot => slot.SlotId == "dp-ab-input");
        Assert.Equal(paths["dp-ab-input"], dp.FilePath);
        Assert.True(dp.BlocksBuild);
        Assert.False(model.Merge.CanBuildMerge);
        stages.Add("Cascade", MergeScreen(model));
        model.WorkflowSession.SelectedNumber = "single";
        await model.Merge.Inspection.ActiveTask;
        Assert.True(model.Merge.CanBuildMerge, model.Merge.MergeReadinessStatus);
        stages.Add("RecoveredSingle", MergeScreen(model));
        return stages;
    }

    private static async Task<JsonObject> PreviewAbScreenAsync(MainWindowViewModel model,
        Dictionary<string, string> paths, bool chinese)
    {
        JsonObject stages = await LoadAndRefreshAbScreenAsync(model, "NT51950", "dp-ab-input,tp-a-input,tp-b-input", paths, chinese);
        Assert.True(model.Merge.PreviewMergeCommand.CanExecute(null));
        await model.Merge.PreviewMergeCommand.ExecuteAsync(null);
        Assert.True(model.RunSession.LastRunResult.Succeeded, model.RunSession.LastRunResult.Detail);
        Assert.True(model.Merge.CanBuildMerge);
        Assert.True(model.Reports.HasLoadedReport);
        Assert.True(model.Reports.CanOpenReport);
        stages.Add("Previewed", MergeScreen(model));
        return stages;
    }

    private static async Task<JsonObject> LoadFormatAbScreenAsync(MainWindowViewModel model, string a, string b, bool chinese)
    {
        model.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
        model.ShowMergeCommand.Execute(null);
        model.WorkflowSession.SelectedIc = "NT51950";
        model.WorkflowSession.SelectedNumber = "single";
        model.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        await model.WorkflowSession.SetAbDummyDpModeAsync(true, TestContext.Current.CancellationToken);
        Assert.True(model.Merge.UseDummyDpForAbMerge);
        await model.WorkflowSession.SetSlotFileAsync("tp-a-input", a, TestContext.Current.CancellationToken);
        await model.WorkflowSession.SetSlotFileAsync("tp-b-input", b, TestContext.Current.CancellationToken);
        foreach (FirmwareSlotViewModel slot in model.Merge.AbMergeSlots)
        {
            slot.IsAdditionalFirmwareFactsExpanded = true;
        }
        return MergeScreen(model);
    }

    private static async Task<JsonObject> ReapplyFormatScreenAsync(MainWindowViewModel model, CompositionHostServices host,
        JsonObject loaded, string context)
    {
        JsonObject stages = new() { ["Loaded"] = loaded };
        if (context == "standard")
        {
            model.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        }
        if (context == "replace")
        {
            model.ShowReplaceCommand.Execute(null);
            Assert.True(model.Navigation.IsNavigationClearConfirmationOpen);
            model.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
            model.WorkflowSession.SelectedIc = "NT51928";
            Assert.True(model.IsReplaceVisible);
        }
        model.OpenSettingsCommand.Execute(null);
        model.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await model.Settings.EventBufferFormatLoadTask;
        stages.Add("Editor", FormatScreen(model));
        EventBufferFormatDraftRowViewModel row = Assert.Single(model.Settings.EventBufferFormatRows);
        if (context == "reload")
        {
            IEventBufferFormatConfigurationSession configuration = await host.GetEventBufferFormatConfigurationAsync(
                TestContext.Current.CancellationToken);
            Assert.True((await configuration.SaveAsync([new(SyntheticAbFormatFamily.FormatId, null, [])], TestContext.Current.CancellationToken)).Succeeded);
            await model.Settings.ReloadEventBufferFormatCommand.ExecuteAsync(null);
        }
        else
        {
            if (context == "alias") { row.AliasName = "My vendor"; }
            else { row.RecognitionValues.Clear(); }
            if (context == "failure") { row.RecognitionValues.Add(SyntheticAbFormatFamily.SecondaryRaw); }
            stages.Add("Draft", FormatScreen(model));
            await model.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);
        }
        Assert.False(model.Settings.HasEventBufferFormatUnsavedChanges);
        stages.Add("Applied", FormatScreen(model));
        if (context == "failure")
        {
            FirmwareSlotViewModel aSlot = Assert.Single(model.Merge.AbMergeSlots, static slot => slot.SlotId == "tp-a-input");
            Assert.True(aSlot.BlocksBuild);
            Assert.DoesNotContain(aSlot.FirmwareFacts, fact => fact.Label == model.Text.EventBufferVersionLabel);
            Assert.Equal(model.Text.EventBufferFormatReapplyFailedLabel, model.Settings.EventBufferFormatStatus);
            Assert.Single(model.Settings.EventBufferFormatRows).RecognitionValues.Clear();
            await model.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);
            Assert.False(aSlot.BlocksBuild);
            stages.Add("Recovered", FormatScreen(model));
        }
        Assert.Equal(model.Text.EventBufferFormatSavedLabel, model.Settings.EventBufferFormatStatus);
        if (context == "standard")
        {
            model.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
            await model.Merge.Inspection.ActiveTask;
            stages.Add("Reactivated", FormatScreen(model));
        }
        if (context == "replace")
        {
            Assert.All(model.Merge.AbMergeSlots, static slot => Assert.False(slot.HasFile));
            stages.Add("Replace", ReplaceScreen(model));
        }
        return stages;
    }
}
