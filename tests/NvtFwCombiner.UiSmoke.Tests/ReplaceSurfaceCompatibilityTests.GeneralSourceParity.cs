// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ReplaceSurfaceCompatibilityTests
{
    /// <summary>Every published General Replace route preserves V2 coverage and Build readiness.</summary>
    [Fact]
    public async Task PublishedGeneralReplaceRoutesPreserveV2DisplayAndReadiness()
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-source-parity");
        using StandardMergeGoldenManifest golden = StandardMergeGoldenManifest.Load();
        CanonicalCapabilityPolicySnapshot policy = BuiltInCanonicalCapabilityPolicy.Load();
        CompositionHostServices v2 = await BuiltInFirmwareComparisonTestSupport.CreateHostAsync(
            false, policy, TestContext.Current.CancellationToken);
        CompositionHostServices ic = await BuiltInFirmwareComparisonTestSupport.CreateHostAsync(
            true, policy, TestContext.Current.CancellationToken);
        ResolvedCapabilityRoute[] routes = [.. ic.Catalog.GetCurrentSnapshot().DynamicRoutes
            .Where(static route => route.Identity.WorkflowId == ExperienceIds.GeneralReplace)];
        Assert.NotEmpty(routes);
        foreach (ResolvedCapabilityRoute route in routes)
        {
            MainWindowViewModel expected = await LoadAsync(v2, route.Identity.IcId);
            MainWindowViewModel actual = await LoadAsync(ic, route.Identity.IcId);
            Assert.True(expected.Replace.CanBuildReplace, expected.Replace.ReplaceReadinessStatus);
            Assert.True(actual.Replace.CanBuildReplace, actual.Replace.ReplaceReadinessStatus);
            Assert.NotEmpty(expected.Replace.ReplaceCoverageSegments);
            Assert.Equal(expected.Replace.ReplaceCoverageSegments.Select(Projection),
                actual.Replace.ReplaceCoverageSegments.Select(Projection));
            Assert.Equal(expected.Replace.ReplaceMemoryRangeLabel, actual.Replace.ReplaceMemoryRangeLabel);
        }

        async Task<MainWindowViewModel> LoadAsync(CompositionHostServices host, string icId)
        {
            MainWindowViewModel shell = await PresentationTestHost.CreateViewModelAsync(
                host, TestContext.Current.CancellationToken);
            shell.ShowReplaceCommand.Execute(null);
            shell.WorkflowSession.SelectedIc = icId;
            shell.Replace.SelectedReplaceMode = ExperienceIds.GeneralReplace;
            await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
                golden.ExpectedOutputPath(golden.CaseByIc(icId[2..])), TestContext.Current.CancellationToken);
            GeneralReplaceMappingViewModel mapping = Assert.Single(shell.Replace.GeneralReplaceMappings);
            mapping.TargetStartAddress = "0x3E020";
            mapping.Length = "0x2";
            await shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
                workspace.Write("replacement.bin", [0xA5, 0x5A]), TestContext.Current.CancellationToken);
            return shell;
        }
    }

    private static (string RangeLabel, string SourceLabel, MemoryCoverageFillRole FillRole, bool IsSelectedForWrite)
        Projection(MemoryCoverageSegmentViewModel segment)
    {
        return (segment.RangeLabel, segment.SourceLabel, segment.FillRole, segment.IsSelectedForWrite);
    }
}
