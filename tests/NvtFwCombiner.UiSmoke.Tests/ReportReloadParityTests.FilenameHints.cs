// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Compares the actual filename IC hint projection across the two firmware sources.</summary>
public sealed partial class ReportReloadParityTests
{
    /// <summary>Perfect-family suppression and the partial-family control retain identical shown hints and slot state.</summary>
    [AvaloniaTheory]
    [InlineData("NT51917", "NT51927", false, false)]
    [InlineData("NT51917", "NT51927", false, true)]
    [InlineData("NT51927", "NT51917", false, false)]
    [InlineData("NT51927", "NT51917", false, true)]
    [InlineData("NT51919", "NT51932", false, false)]
    [InlineData("NT51919", "NT51932", false, true)]
    [InlineData("NT51932", "NT51919", false, false)]
    [InlineData("NT51932", "NT51919", false, true)]
    [InlineData("NT51929", "NT51932", false, false)]
    [InlineData("NT51929", "NT51932", false, true)]
    [InlineData("NT51932", "NT51929", false, false)]
    [InlineData("NT51932", "NT51929", false, true)]
    [InlineData("NT51917", "NT51917", false, false)]
    [InlineData("NT51917", "NT51917", false, true)]
    [InlineData("NT51928", "NT51927", true, false)]
    [InlineData("NT51928", "NT51927", true, true)]
    public async Task FilenameIcHintScreenMatchesV2Async(string selectedIc, string detectedIc, bool prompts, bool chinese)
    {
        ArgumentNullException.ThrowIfNull(selectedIc);
        ArgumentNullException.ThrowIfNull(detectedIc);
        using TempWorkspace workspace = TempWorkspace.Create("filename-hint-parity");
        string markedPath = workspace.Write($"{detectedIc}TT_payload.bin", [0x00]);
        (MainWindowViewModel v2, MainWindowViewModel current) = await CreateScreenModelsAsync();

        JsonObject expected = await LoadFilenameHintScreenAsync(v2, selectedIc, markedPath, prompts, chinese);
        JsonObject actual = await LoadFilenameHintScreenAsync(current, selectedIc, markedPath, prompts, chinese);

        DeliveredReportComparison.AssertEqual(expected, actual, "FilenameIcHint.Screen");
    }

    private static async Task<JsonObject> LoadFilenameHintScreenAsync(MainWindowViewModel model, string selectedIc,
        string markedPath, bool prompts, bool chinese)
    {
        model.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
        OpenReplace(model, ExperienceIds.CtrlRamReplace);
        model.WorkflowSession.SelectedIc = selectedIc;
        await model.WorkflowSession.SetSlotFileAsync("replace-base", markedPath, TestContext.Current.CancellationToken);
        Assert.Equal(prompts, model.WorkflowSession.IsFirmwareIcMismatchModalOpen);
        Assert.Equal(prompts, model.WorkflowSession.IsFirmwareMismatchNoticeOpen);
        Assert.Equal(selectedIc, model.WorkflowSession.SelectedIc);
        Assert.Equal(markedPath, model.Replace.ReplaceBaseSlot.FilePath);
        return ReplaceScreen(model);
    }
}
