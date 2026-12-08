// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains the legacy V2 refusal while the approved IC-owned AB route admits LDC.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private void AssertPublicAbLdcAdmission(bool includeDp = true)
    {
        CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.AbMerge, "selector-free", "nt51951-ab-merge-1024k");
        string[] slots = includeDp ? ["dp-ab-input", "tp-a-input", "tp-b-input", "ldc-input"]
            : ["tp-a-input", "tp-b-input", "ldc-input"];
        BuiltInV2DynamicCompilationAdapter v2 = new();
        v2.Compile(identity, 0x100000, [], slots,
            out CompiledComposition? expected, out _, out IReadOnlyList<CompositionIssue> expectedIssues);

        Assert.Null(expected);
        CompositionIssue issue = Assert.Single(expectedIssues);
        Assert.Equal("profile.v2.plan.input-selection-invalid", issue.Code);
        Assert.Equal("Input selection names unknown slot 'ldc-input'.", issue.Message);
        Assert.Equal("ldc-input", issue.OperationId);

        IcBuiltInFirmwareRouteCompilation compiler = new(products.DynamicSource);
        CanonicalCompiledRoute published = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Available>(
            compiler.CompileMapBoundPublication(identity, 0x100000, [], slots, null, null)).Value;

        CompositionOperation overlay = Assert.Single(published.Composition.Plan.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.ExclusiveMerge);
        _ = Assert.Single(overlay.ExclusiveMergeSlots, static slot => slot.SlotId == "ldc-input");
        AssertLdcAbWriteAudit(published.Composition.Plan, includeDp, 0x5D000);
    }
}
