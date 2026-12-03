// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Reuses formal runtime witnesses for public metadata and naming comparisons.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets retained physical routes from the existing witness owner, without another route inventory.</summary>
    public static TheoryData<string> MetadataNamingFormalRoutes =>
        [.. CanonicalFormalRouteRuntimeFixtureCatalog.Create().Select(static fixture => fixture.RouteId)];

    private static string? MetadataNamingSelection(CompositionHostServices host, CanonicalFormalRouteRuntimeCase witness)
    {
        return witness.Fixture.Policy.Identity.WorkflowId == ExperienceIds.AbMerge
            ? Assert.IsType<ResolvedCapabilityRoute>(host.Catalog.ResolveDynamicRoute(witness.Fixture.RouteId).Route).AbMergeTopologyChoice?.Token
            : witness.SelectionToken;
    }

    private static async Task<ActiveSessionSnapshot> PrepareMetadataNamingSessionAsync(CompositionHostServices host,
        string workflow, string ic, string? selection, Dictionary<string, string> paths)
    {
        if (workflow == ExperienceIds.CtrlRamReplace)
        {
            Dictionary<string, byte[]> bytes = paths.ToDictionary(static pair => pair.Key,
                static pair => IcRuleGoldenExecutionTests.ReadPath(pair.Value), StringComparer.Ordinal);
            return PrepareCtrlRamHost(host, ic, Assert.IsType<string>(selection), paths, bytes, null);
        }
        CompiledAuthoringSelectedInput[] inputs = [.. paths.Select(static pair => new CompiledAuthoringSelectedInput(
            pair.Key, pair.Value, IcRuleGoldenExecutionTests.ReadPath(pair.Value)))];
        CompiledAuthoringSessionPreparation prepared = workflow == ExperienceIds.AbMerge
            ? await host.AbMergeAuthoring.PrepareSessionAsync(new AuthoringSessionState(workflow), ic,
                selection, inputs, AbMergeDpMode.Normal, TestContext.Current.CancellationToken)
            : host.StandardMergeAuthoring.PrepareSession(new AuthoringSessionState(workflow), ic, inputs);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        return Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
    }

    private static async Task<CapabilityActionReadinessSnapshot?> MetadataNamingReadinessAsync(CompositionHostServices host,
        ActiveSessionSnapshot session, string? selection, Dictionary<string, string> paths)
    {
        CapabilityActionReadinessSnapshot? readiness = session.WorkflowId switch
        {
            ExperienceIds.CtrlRamReplace => await host.CtrlRamAuthoring.GetActionReadinessAsync(session.SelectedIc,
                Assert.IsType<string>(selection), paths, session, TestContext.Current.CancellationToken),
            ExperienceIds.AbMerge => await host.AbMergeAuthoring.GetActionReadinessAsync(session, TestContext.Current.CancellationToken),
            ExperienceIds.StandardMerge => null,
            _ => throw new ArgumentOutOfRangeException(nameof(session)),
        };
        if (session.WorkflowId != ExperienceIds.StandardMerge)
        {
            Assert.Empty(Assert.IsType<CapabilityActionReadinessSnapshot>(readiness).Build.Blockers);
        }
        return readiness;
    }

    private static Dictionary<string, string> MetadataNamingPaths(CanonicalFormalRouteRuntimeCase witness)
    {
        return witness.SlotPaths.ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
    }
}
