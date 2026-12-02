// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Exercises the real General Replace planner's version-refused geometry fallback.</summary>
public sealed class BuiltInGeneralAuthoringPlannerTests
{
    /// <summary>The admitted DP route retains geometry for canonical and normalized IC spellings below the floor.</summary>
    [Theory]
    [InlineData("NT51926")]
    [InlineData("51926")]
    [InlineData("nt51926")]
    public void DpOnlyMappingBelowFloorRetainsNormalizedGeometry(string icId)
    {
        BuiltInGeneralAuthoringPlanner planner = new(BootstrapTestHost.Canonical.Catalog,
            BootstrapTestHost.Canonical.Compiler, BootstrapTestHost.Canonical.Projection);
        byte[] reference = FirmwareInspectionTestSupport.CreateCommonFwReference("NT51926", 0, 9, 9);
        Assert.True(BuiltInFirmwareInspection.TryReadFirmwareConfigBackupMetadata(
            BootstrapTestHost.Canonical.Projection, icId, reference, out FirmwareConfigMetadata backup));
        Assert.Equal("0.9.9", backup.CommonFwVersion);
        GeneralMappingDraftState draft = GeneralTestDraftFactory.CreateReplaceDraft(
            [GeneralTestDraftFactory.ReplaceFile("patch", "dp.bin", "0x3E020", "0x1")]);

        GeneralReplaceAuthoringPlanResult result = planner.PlanGeneralReplace(icId, "single", draft, reference,
            new Dictionary<string, long>(StringComparer.Ordinal) { ["patch"] = 1 }, retainedCapability: null);

        Assert.Empty(result.Issues);
        GeneralReplaceAuthoringPlan plan = Assert.IsType<GeneralReplaceAuthoringPlan>(result.Plan);
        Assert.True(plan.Admission.IsAdmitted);
        Assert.False(plan.RequiresPostbuild);
        Assert.Null(plan.PlanningIssue);
        CompositionOperation operation = Assert.Single(plan.Capability.CompiledComposition.Plan.OrderedOperations);
        Assert.Equal(new ByteRange(0x3E020, 1), operation.TargetRange);
    }

    /// <summary>TP mappings below the floor cannot escape the existing exact-route refusal.</summary>
    [Theory]
    [InlineData("NT51926")]
    [InlineData("51926")]
    [InlineData("nt51926")]
    public void TpTouchingMappingBelowFloorIsRefusedByTheRealPlanner(string icId)
    {
        BuiltInGeneralAuthoringPlanner planner = new(BootstrapTestHost.Canonical.Catalog,
            BootstrapTestHost.Canonical.Compiler, BootstrapTestHost.Canonical.Projection);
        byte[] reference = FirmwareInspectionTestSupport.CreateCommonFwReference("NT51926", 0, 9, 9);
        GeneralMappingDraftState draft = GeneralTestDraftFactory.CreateReplaceDraft(
            [GeneralTestDraftFactory.ReplaceFile("patch", "tp.bin", "0x22800", "0x1")]);

        GeneralReplaceAuthoringPlanResult result = planner.PlanGeneralReplace(icId, "single", draft, reference,
            new Dictionary<string, long>(StringComparer.Ordinal) { ["patch"] = 1 }, retainedCapability: null);

        Assert.True(result.Admission!.IsAdmitted);
        Assert.Null(result.Plan);
        CompositionIssue issue = Assert.Single(result.Issues);
        Assert.Equal(CompositionPlanningIssueCodes.ReplaceWorkflowNotSupported, issue.Code);
    }
}
