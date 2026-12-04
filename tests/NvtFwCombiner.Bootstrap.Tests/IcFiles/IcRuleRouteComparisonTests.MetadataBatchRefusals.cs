// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves the missing and malformed AB metadata rows as complete typed refusals.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Invalid primary metadata refuses both sources without an exact compilation or output.</summary>
    [Theory]
    [InlineData("missing")]
    [InlineData("malformed")]
    public async Task MetadataBatchAbPrimaryInvalidRefusalsMatchV2Async(string state)
    {
        ArgumentNullException.ThrowIfNull(state);
        using TempWorkspace workspace = TempWorkspace.Create("metadata-batch-ab-refusal");
        (FirmwareInspectionBatchResult expected, FirmwareInspectionBatchResult actual) =
            await InspectMetadataStateAsync(ExperienceIds.AbMerge, state, workspace);

        Assert.All(expected.InspectionsById.Values, AssertAbPrimaryInvalidRefusal);
        Assert.All(actual.InspectionsById.Values, AssertAbPrimaryInvalidRefusal);
        Assert.Equal(3, Directory.EnumerateFiles(workspace.Root, "*", SearchOption.AllDirectories).Count());
        Assert.Empty(Directory.EnumerateDirectories(workspace.Root));
    }

    private static void AssertAbPrimaryInvalidRefusal(FirmwareInspectionSnapshot snapshot)
    {
        Assert.Contains(snapshot.AuthoringCompilationIssues, static issue => issue.Code == "AB_FORMAT_PRIMARY_INVALID");
        Assert.NotNull(snapshot.InputSlotCatalog);
        Assert.All(snapshot.InputSlotCatalog.Routes, static route =>
        {
            Assert.Null(route.ExactCapability);
            Assert.Null(route.CompilationFingerprint);
            Assert.False(route.ExecutionAdmitted);
        });
        Assert.NotNull(snapshot.InputSlotStatus);
        Assert.True(snapshot.InputSlotStatus.BlocksBuild);
        Assert.Null(snapshot.InputSlotStatus.CompilationFingerprint);
        Assert.Null(snapshot.InputSlotStatus.AcceptedBytes);
    }
}
