// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises shell navigation and accepted workflow ownership.</summary>
public sealed partial class ShellNavigationSystemTests
{
    /// <summary>Confirmed same-page context changes revoke output prepared for the previous accepted session.</summary>
    [Theory]
    [InlineData(false, "ic")]
    [InlineData(false, "number")]
    [InlineData(false, "mode")]
    [InlineData(true, "ic")]
    [InlineData(true, "number")]
    [InlineData(true, "mode")]
    public async Task CtrlRamSamePageTakeoverRejectsHeldOutput(bool startup, string change)
    {
        ArgumentNullException.ThrowIfNull(change);
        CompositionHostServices host = await BuiltInFirmwareComparisonTestSupport.CreateHostAsync(
            true, BuiltInCanonicalCapabilityPolicy.Load(), TestContext.Current.CancellationToken);
        HeldOutputPreparation naming = new(host.CompositionOutputNaming);
        PresentationHostServices services = PresentationTestHost.CreateServices(
            "test", host, static authoring => authoring, outputNaming: naming);
        (_, MainWindowViewModel shell, BlockingInspectionReader reader) =
            CreateCatalogInspectionViewModel("ctrlram-same-page", services);
        string originalIc = change == "mode" ? "NT51926" : "NT51950";
        await LoadTakeoverCtrlRamInputsAsync(shell, startup, originalIc);
        Assert.True(shell.Replace.CanBuildReplace, shell.Replace.ReplaceReadinessStatus);
        CompositionRunContext captured = shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(captured.AcceptedSession);
        string mode = change == "mode" ? ExperienceIds.GeneralReplace : ExperienceIds.CtrlRamReplace;
        string ic = change == "ic" ? "NT51926" : originalIc;
        string number = change == "number" ? "cascade" : "single";
        Task<bool> preparing = shell.Replace.RequestBuildOutputDeliveryAsync(exactSession: accepted);
        try
        {
            Assert.Same(accepted, await naming.Entered.Task.WaitAsync(TestContext.Current.CancellationToken));
            reader.BlockNextBatch();
            ConfirmReplaceTakeover(shell, mode, ic, number);
            Assert.False(preparing.IsCompleted);
            naming.Release.SetResult();
            Assert.False(await preparing.WaitAsync(TestContext.Current.CancellationToken));
            Assert.False(shell.OutputDelivery.IsOpen);
            Assert.False(captured.IsPublicationCurrent);
            Assert.Null(shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
            Assert.Equal(ShellPage.Replace, shell.SelectedPage);
            Assert.Equal(ic, shell.WorkflowSession.SelectedIc);
            Assert.Equal(number, shell.WorkflowSession.SelectedNumber);
            Assert.Equal(mode, shell.Replace.SelectedReplaceMode);
        }
        finally
        {
            _ = naming.Release.TrySetResult();
            _ = reader.ReleaseInspection.TrySetResult();
            _ = await preparing;
            await AwaitStableInspectionAsync(shell.Replace.Inspection);
        }
    }

    /// <summary>Confirming the shown context retains files and accepted output, then reinspection builds identical bytes.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CtrlRamSamePageUnchangedTakeoverRetainsBuildAndCompleteBytes(bool ab)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ctrlram-unchanged-takeover");
        CompositionHostServices host = await BuiltInFirmwareComparisonTestSupport.CreateHostAsync(
            true, BuiltInCanonicalCapabilityPolicy.Load(), TestContext.Current.CancellationToken);
        R12H2CtrlRamCancelTests.R12H2NamingGate naming = new(host.CompositionOutputNaming);
        PresentationHostServices services = PresentationTestHost.CreateServices(
            "test", host, static authoring => authoring, outputNaming: naming);
        (_, MainWindowViewModel shell, _) = CreateCatalogInspectionViewModel("ctrlram-unchanged", services);
        OpenReplace(shell, ExperienceIds.CtrlRamReplace);
        await (ab
            ? ReplaceOutputLayoutScenarios.LoadAbAsync(shell, AbCtrlRamBankSelection.Both)
            : XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(shell, TestContext.Current.CancellationToken));
        Assert.True(shell.Replace.CanBuildReplace, shell.Replace.ReplaceReadinessStatus);
        string baseline = workspace.PathFor("without-takeover.bin");
        Assert.True(await shell.Replace.RequestCtrlRamBuildSettingsAsync());
        await shell.ConfirmLooseBuildAsync(baseline);
        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        Dictionary<string, string?> paths = shell.Replace.ReplaceSlots.Append(shell.Replace.ReplaceBaseSlot)
            .Distinct().ToDictionary(static slot => slot.SlotId, static slot => slot.FilePath);
        CompositionRunContext captured = shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(captured.AcceptedSession);
        Task<ActiveSessionSnapshot> entered = naming.Arm();
        Task<bool> preparing = shell.Replace.RequestBuildOutputDeliveryAsync(exactSession: accepted);
        try
        {
            Assert.Same(accepted, await entered.WaitAsync(TestContext.Current.CancellationToken));
            ConfirmReplaceTakeover(shell, ExperienceIds.CtrlRamReplace,
                shell.WorkflowSession.SelectedIc, shell.WorkflowSession.SelectedNumber);
            Assert.All(paths, input => Assert.Equal(input.Value,
                shell.Replace.ReplaceSlots.Append(shell.Replace.ReplaceBaseSlot)
                    .First(slot => slot.SlotId == input.Key).FilePath));
            Assert.True(captured.IsPublicationCurrent);
            Assert.True(shell.Replace.CanBuildReplace, shell.Replace.ReplaceReadinessStatus);
            naming.Release();
            Assert.True(await preparing.WaitAsync(TestContext.Current.CancellationToken));
            Assert.True(shell.OutputDelivery.IsOpen);
        }
        finally
        {
            naming.Release();
            _ = await preparing;
            shell.OutputDelivery.CancelCommand.Execute(null);
        }

        await shell.WorkflowSession.RefreshSelectedReplaceFirmwareInspectionsAsync();
        Assert.True(shell.Replace.CanBuildReplace, shell.Replace.ReplaceReadinessStatus);
        string after = workspace.PathFor("after-takeover.bin");
        Assert.True(await shell.Replace.RequestCtrlRamBuildSettingsAsync());
        await shell.ConfirmLooseBuildAsync(after);
        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        Assert.Equal(File.ReadAllBytes(baseline), File.ReadAllBytes(after));
    }

    /// <summary>Startup refuses an occupied Replace session without revoking its accepted publication.</summary>
    [Fact]
    public async Task CtrlRamStartupCannotTakeOverAcceptedReplaceContext()
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        await LoadTakeoverCtrlRamInputsAsync(shell, startup: true, "NT51950");
        CompositionRunContext captured = shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(captured.AcceptedSession);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => MainWindow.ApplyCtrlRamLaunchAsync(
            shell, CreateTakeoverCtrlRamLaunch("NT51926"), TestContext.Current.CancellationToken));

        Assert.True(captured.IsPublicationCurrent);
        Assert.Same(accepted, shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
        Assert.True(shell.Replace.CanBuildReplace, shell.Replace.ReplaceReadinessStatus);
        Assert.Equal("NT51950", shell.WorkflowSession.SelectedIc);
        Assert.False(shell.WorkflowSession.IsWorkflowContextModalOpen);
    }

    private static void ConfirmReplaceTakeover(MainWindowViewModel shell, string mode, string ic, string number)
    {
        (mode == ExperienceIds.GeneralReplace
            ? shell.BeginGeneralReplaceFromHomeCommand
            : shell.BeginCtrlRamReplaceFromHomeCommand).Execute(null);
        Assert.True(shell.WorkflowSession.IsWorkflowContextModalOpen);
        shell.WorkflowSession.WorkflowContextSetup.SelectedIc = ic;
        shell.WorkflowSession.WorkflowContextSetup.SelectedNumber = number;
        Assert.True(shell.WorkflowSession.ConfirmWorkflowContextCommand.CanExecute(null));
        shell.WorkflowSession.ConfirmWorkflowContextCommand.Execute(null);
        Assert.False(shell.WorkflowSession.IsWorkflowContextModalOpen);
    }

    private static async Task LoadTakeoverCtrlRamInputsAsync(MainWindowViewModel shell, bool startup, string ic)
    {
        if (startup)
        {
            await MainWindow.ApplyCtrlRamLaunchAsync(shell, CreateTakeoverCtrlRamLaunch(ic), TestContext.Current.CancellationToken);
            return;
        }
        if (ic == "NT51950")
        {
            await XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(shell, TestContext.Current.CancellationToken);
            return;
        }
        CtrlRamLaunchRequest request = CreateTakeoverCtrlRamLaunch(ic);
        OpenReplace(shell, ExperienceIds.CtrlRamReplace);
        shell.WorkflowSession.SelectedIc = request.IcId;
        await shell.WorkflowSession.SetSlotFileAsync(
            CompositionSlotIds.ReplaceBase, request.BasePath, TestContext.Current.CancellationToken);
        foreach (CtrlRamLaunchInput input in request.Inputs)
        {
            await shell.WorkflowSession.SetSlotFileAsync(input.SlotId, input.Path, TestContext.Current.CancellationToken);
        }
    }

    private static CtrlRamLaunchRequest CreateTakeoverCtrlRamLaunch(string ic)
    {
        if (ic == "NT51926")
        {
            JsonElement single = CanonicalGoldenTestData.LoadDirectCase(
                "ctrlram-replace", "nt51926-fw200-single-auto-prj-597-20260718");
            return new CtrlRamLaunchRequest(ic, "single",
                CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(single, "tp-input")),
                [new CtrlRamLaunchInput("replace-ctrlram-normal",
                    CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(single, "normal-ctrlram-input")))]);
        }
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace", "nt51950-fw200-single-auto-prj-676-20260717");
        return new CtrlRamLaunchRequest("NT51950", "single",
            CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "expected-output")),
            [new CtrlRamLaunchInput("replace-ctrlram-nf",
                CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "postbuild-nf-ctrlram"))),
             new CtrlRamLaunchInput("replace-ctrlram-normal",
                CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "postbuild-normal-ctrlram"))),
             new CtrlRamLaunchInput("replace-ctrlram-vn",
                CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "postbuild-vn-ctrlram")))]);
    }
}
