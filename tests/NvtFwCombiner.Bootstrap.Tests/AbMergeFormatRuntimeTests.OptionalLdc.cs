// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Optional AB declarations remain visible without changing Normal or Dummy DP selection.</summary>
public sealed partial class AbMergeFormatRuntimeTests
{
    /// <summary>Both modes expose optional LDC while only Normal exposes DP; publication counts stay intact.</summary>
    [Theory]
    [InlineData(AbMergeDpMode.Normal, 4)]
    [InlineData(AbMergeDpMode.Dummy, 3)]
    public void AbDeclarationKeepsLdcVisibleAndOptional(AbMergeDpMode mode, int count)
    {
        CompiledAuthoringSelectionSnapshot selection = BootstrapTestHost.ProductServices.AbMergeAuthoring.GetAuthoringSnapshot(
            "NT51951", null, [], new Dictionary<string, FileStamp>(StringComparer.Ordinal), new AuthoringRevision(1), dpMode: mode);

        Assert.Equal(count, selection.InputBindings.Count);
        Assert.False(Assert.Single(selection.Slots, static slot => slot.SlotId == "ldc-input").IsRequired);
        Assert.Equal(["dp-ab-input", "ldc-input"], Assert.Single(BootstrapTestHost.ProductServices.Catalog.GetCurrentSnapshot().DynamicRoutes,
            static route => route.Identity.IcId == "NT51951" && route.Identity.WorkflowId == ExperienceIds.AbMerge)
            .CompilationContract.SemanticBindingIds);
    }

    /// <summary>Normal resolves exact common format without LDC; supplied LDC still reaches selection refusal.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NormalAbAuthoringSelectsLdcOnlyWhenSuppliedAsync(bool supplyLdc)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-optional-ldc");
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        CompiledAuthoringSelectedInput[] optional = supplyLdc ? [new("ldc-input", "ldc.bin", new byte[0x5D000])] : [];
        CompiledAuthoringSelectedInput[] inputs =
        [
            new("dp-ab-input", "dp.bin", new byte[0x100000]),
            new("tp-a-input", "a.bin", CreateTp(0x84, 2)), new("tp-b-input", "b.bin", CreateTp(0x84, 2)),
            .. optional,
        ];

        CompiledAuthoringSessionPreparation prepared = await host.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), "NT51951", null, inputs, AbMergeDpMode.Normal,
            TestContext.Current.CancellationToken);

        Assert.Equal(!supplyLdc, prepared.Succeeded);
        string[] expectedIssues = supplyLdc ? ["profile.v2.plan.input-selection-invalid"] : [];
        Assert.Equal(expectedIssues, prepared.Issues.Select(static issue => issue.Code));
        Assert.Equal(supplyLdc ? null : "nt51951-ab-merge-1024k", prepared.Snapshot?.ExactCapability?.Identity.MapVariant);
    }
}
