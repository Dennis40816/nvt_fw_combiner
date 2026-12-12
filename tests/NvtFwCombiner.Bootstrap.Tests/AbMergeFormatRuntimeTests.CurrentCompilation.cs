// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class AbMergeFormatRuntimeTests
{
    /// <summary>Reload after the two route lookups prevents adoption of an otherwise complete inspection.</summary>
    [Fact]
    public async Task BatchAdoptionRejectsCompilationReloadedAfterRouteLookup()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-adoption-reload");
        (CompositionHostServices host, AuthoringSessionState session) = await PrepareRetainedAbSessionAsync(workspace);
        ActiveSessionSnapshot accepted = session.CurrentSnapshot!;
        var paths = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["tp-a-input"] = "a.bin",
            ["tp-b-input"] = "b.bin",
        };
        AuthoringSlotInspectionBatchStartResult started = session.BeginSlotFileInspections(paths);
        Assert.True(started.Succeeded);
        AbMergeInspectionBatch inspected = await ((AbMergeAuthoringExperience)host.AbMergeAuthoring).InspectInputSlotsAsync(
            "NT51950", [.. paths.Select(pair => new FirmwareInspectionSnapshotInput(pair.Key, pair.Value,
                AbMergeAddressSpaceId: pair.Key, AbMergeTopologyToken: "single",
                AuthoringRevision: started.Snapshot!.AuthoringRevision.Value, ExactCapability: accepted.ExactCapability,
                AbMergeDpMode: AbMergeDpMode.Dummy))],
            static _ => CreateTp(0x97, 1), TestContext.Current.CancellationToken);
        Assert.Empty(inspected.Issues);
        Assert.NotNull(Assert.Single(inspected.Catalog!.Routes).ExactCapability);

        AuthoringSessionTransitionResult result = ReloadAtCompilationCheck(host).AdoptInspectedBatch(
            session, inspected.Catalog, started.Leases, inspected.Statuses);

        Assert.NotEqual(accepted.ResolutionToken, host.Catalog.GetCurrentSnapshot().ResolutionToken);
        Assert.False(result.Succeeded);
        Assert.Equal("authoring.session.inspection-stale", result.Issue!.Code);
        Assert.Equal("The inspected AB format no longer matches the current IC, topology or publication.",
            result.Issue.Message);
        Assert.Same(started.Snapshot, session.CurrentSnapshot);
    }

    /// <summary>Reapplying accepted bytes checks the compilation even when the retained route matched.</summary>
    [Fact]
    public async Task ReapplicationRejectsCompilationReloadedAfterRouteLookup()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-reapply-reload");
        (CompositionHostServices host, AuthoringSessionState session) = await PrepareRetainedAbSessionAsync(workspace);
        ActiveSessionSnapshot before = session.CurrentSnapshot!;
        AbMergeAuthoringExperience authoring = ReloadAtCompilationCheck(host);

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            authoring.ReapplyAcceptedInputsAsync(session, TestContext.Current.CancellationToken).AsTask());

        Assert.NotEqual(before.ResolutionToken, host.Catalog.GetCurrentSnapshot().ResolutionToken);
        Assert.Equal("AB_FORMAT_SESSION_STALE: The retained AB inputs no longer have current profile authority.",
            error.Message);
        Assert.Same(before, session.CurrentSnapshot);
    }

    /// <summary>Reinspection with a retained exact route must fail before reading files after a reload.</summary>
    [Fact]
    public async Task InputInspectionRejectsRetainedCompilationAfterReload()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-inspection-reload");
        (CompositionHostServices host, AuthoringSessionState session) = await PrepareRetainedAbSessionAsync(workspace);
        ActiveSessionSnapshot accepted = session.CurrentSnapshot!;
        var authoring = (AbMergeAuthoringExperience)host.AbMergeAuthoring;
        Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            authoring.InspectInputSlotsAsync("NT51950",
                [new("tp-a-input", "a.bin", AbMergeAddressSpaceId: "tp-a-input", AbMergeTopologyToken: "single",
                    AuthoringRevision: accepted.AuthoringRevision.Value, ExactCapability: accepted.ExactCapability,
                    AbMergeDpMode: AbMergeDpMode.Dummy)],
                static _ => throw new InvalidOperationException("Unexpected file read."),
                TestContext.Current.CancellationToken).AsTask());

        Assert.Equal("AB inspection requires coherent current leases for the selected IC and topology.", error.Message);
    }

    /// <summary>Reload invalidates both operator actions even when the selected inputs are unchanged.</summary>
    [Fact]
    public async Task ReadinessBlocksPreviewAndBuildForReloadedCompilation()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-readiness-reload");
        (CompositionHostServices host, AuthoringSessionState session) = await PrepareRetainedAbSessionAsync(workspace);
        Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);

        CapabilityActionReadinessSnapshot readiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
            await host.AbMergeAuthoring.GetActionReadinessAsync(session.CurrentSnapshot!, TestContext.Current.CancellationToken));

        CapabilityActionBlocker blocker = Assert.Single(readiness.Preview.Blockers);
        Assert.Equal("AB_FORMAT_SESSION_STALE", blocker.Code);
        Assert.Equal("Inspect the current AB inputs before continuing.", blocker.Message);
        Assert.Equal(blocker, Assert.Single(readiness.Build.Blockers));
    }

    private static async Task<(CompositionHostServices Host, AuthoringSessionState Session)> PrepareRetainedAbSessionAsync(
        TempWorkspace workspace)
    {
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(),
            configurationPath: workspace.PathFor("format.json"));
        var session = new AuthoringSessionState(ExperienceIds.AbMerge);
        CompiledAuthoringSessionPreparation prepared = await host.AbMergeAuthoring.PrepareSessionAsync(
            session, "NT51950", "single",
            [new("tp-a-input", "a.bin", CreateTp(0x97, 1)), new("tp-b-input", "b.bin", CreateTp(0x97, 1))],
            AbMergeDpMode.Dummy, TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        Assert.NotNull(session.CurrentSnapshot!.ExactCapability);
        return (host, session);
    }

    private static AbMergeAuthoringExperience ReloadAtCompilationCheck(CompositionHostServices host)
    {
        var catalog = new AbMergeGoldenRegressionTests.ReloadOnFirstCurrencyCheck(host.Catalog,
            () => Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded));
        return new(host.Compiler, catalog, host.ExternalEnvironment, host.GetEventBufferFormatConfigurationAsync);
    }
}
