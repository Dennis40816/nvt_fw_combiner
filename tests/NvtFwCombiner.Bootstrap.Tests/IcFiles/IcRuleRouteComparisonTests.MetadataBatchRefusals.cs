// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;
using Xunit.Sdk;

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

        /// <summary>Exact AB refusal deltas reject changed reasons, finding contents, unrelated values and other states.</summary>
        [Theory]
        [InlineData("reason")]
        [InlineData("finding")]
        [InlineData("metadata")]
        [InlineData("unscoped")]
        [InlineData("wrong-state")]
        public async Task MetadataBatchAbRefusalComparisonRejectsUnexpectedDifferencesAsync(string change)
        {
            ArgumentNullException.ThrowIfNull(change);
            using TempWorkspace workspace = TempWorkspace.Create("metadata-batch-ab-refusal-deltas");
            (FirmwareInspectionBatchResult expected, FirmwareInspectionBatchResult actual) =
                await Comparison.InspectMetadataStateAsync(ExperienceIds.AbMerge, "malformed", workspace);
            (CompositionHostServices v2, CompositionHostServices current) = await Comparison.MetadataBatchHostsAsync();
            FirmwareInspectionSnapshot left = expected.InspectionsById[CompositionAddressSpaceIds.TpBInput];
            FirmwareInspectionSnapshot right = actual.InspectionsById[CompositionAddressSpaceIds.TpBInput];
            AuthoringInputSlotStatus status = Assert.IsType<AuthoringInputSlotStatus>(right.InputSlotStatus);
            AuthoringCapabilityCatalogSnapshot catalog = Assert.IsType<AuthoringCapabilityCatalogSnapshot>(right.InputSlotCatalog);
            ResolvedCapabilityRoute declaration = AssertInspectionDeclarationSource(catalog, Assert.Single(catalog.Routes), current);
            CompositionIssue issue = Assert.Single(right.AuthoringCompilationIssues,
                candidate => candidate.OperationId == status.AddressSpaceId);
            AuthoringInputSlotStatus changedStatus = AuthoringInputSlotInspectionService.BlockBeforeCompilation(
                declaration, status.AuthoringRevision, status.SlotId, status.AddressSpaceId, issue.Code,
                change == "reason" ? expected.InspectionsById[CompositionAddressSpaceIds.TpAInput].AuthoringCompilationIssues[0].Message : issue.Message,
                status.FileStamp, Assert.IsType<string>(status.SelectedPathHint), status.CapturedSource, status.ConfigurationBlocker,
                change == "finding" ? [Assert.Single(status.InspectionFindings) with { Severity = CompositionIssueSeverity.Warning }] : status.InspectionFindings);
            FirmwareInspectionSnapshot changed = right with
            {
                InputSlotStatus = changedStatus,
                FirmwareConfig = change == "metadata" ? null : right.FirmwareConfig,
            };
            string? state = change switch
            {
                "unscoped" => null,
                "wrong-state" => "missing",
                _ => "malformed",
            };

            _ = Assert.ThrowsAny<XunitException>(() => Comparison.AssertDeliveredInspectionEqual(left, changed, v2, current, state));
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
