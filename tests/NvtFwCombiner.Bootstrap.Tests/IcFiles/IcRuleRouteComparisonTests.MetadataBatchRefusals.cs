// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves the missing and malformed AB metadata rows as complete typed refusals.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Missing Primary, corrupted Backup and invalid Primary retain V2 refusals without compilation or output.</summary>
        [Theory]
        [InlineData("missing")]
        [InlineData("malformed")]
        [InlineData("invalid-primary")]
        public async Task MetadataBatchAbPrimaryInvalidRefusalsMatchV2Async(string state)
        {
            ArgumentNullException.ThrowIfNull(state);
            using TempWorkspace workspace = TempWorkspace.Create("metadata-batch-ab-refusal");
            (FirmwareInspectionBatchResult expected, FirmwareInspectionBatchResult actual) =
                await Comparison.InspectMetadataStateAsync(ExperienceIds.AbMerge, state, workspace);

            AssertAbMetadataRefusalsMatchV2(expected, actual, state);
            Assert.Equal(3, Directory.EnumerateFiles(workspace.Root, "*", SearchOption.AllDirectories).Count());
            Assert.Equal(workspace.PathFor("inputs"), Assert.Single(Directory.EnumerateDirectories(workspace.Root)));
            Assert.Empty(Directory.EnumerateDirectories(workspace.PathFor("inputs")));
        }
    }

    private static void AssertAbMetadataRefusalsMatchV2(FirmwareInspectionBatchResult expected,
        FirmwareInspectionBatchResult actual, string state)
    {
        if (state != "malformed")
        {
            Assert.All(expected.InspectionsById.Values, static snapshot => Assert.Contains(snapshot.AuthoringCompilationIssues,
                static issue => issue.Code == "AB_FORMAT_PRIMARY_INVALID"));
            Assert.All(actual.InspectionsById.Values, static snapshot => Assert.Contains(snapshot.AuthoringCompilationIssues,
                static issue => issue.Code == "AB_FORMAT_PRIMARY_INVALID"));
        }
        // The corrupted Backup's refusal is owned by V2 at runtime; it is not an invalid Primary.
        Assert.All(expected.InspectionsById, pair =>
        {
            Assert.NotEmpty(pair.Value.AuthoringCompilationIssues);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(pair.Value.AuthoringCompilationIssues,
                actual.InspectionsById[pair.Key].AuthoringCompilationIssues, "Inspection.AuthoringCompilationIssues"));
        });
        Assert.All(expected.InspectionsById.Values, AssertAbPreCompilationRefusal);
        Assert.All(actual.InspectionsById.Values, AssertAbPreCompilationRefusal);
    }

    private static void AssertAbPreCompilationRefusal(FirmwareInspectionSnapshot snapshot)
    {
        Assert.NotNull(snapshot.InputSlotCatalog);
        Assert.All(snapshot.InputSlotCatalog.Routes, static route =>
        {
            Assert.Null(route.ExactCapability);
            Assert.Null(route.CompilationFingerprint);
            Assert.False(route.ExecutionAdmitted);
        });
        Assert.NotNull(snapshot.InputSlotStatus);
        Assert.Equal(ResolvedChildReadiness.Blocked, snapshot.InputSlotStatus.Readiness);
        Assert.False(snapshot.InputSlotStatus.CanSelect);
        Assert.Null(snapshot.InputSlotStatus.CompilationFingerprint);
        Assert.Null(snapshot.InputSlotStatus.AcceptedBytes);
    }
}
