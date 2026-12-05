// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Guards source-aware inspection parity against lost values and mixed publications.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Inspection parity rejects changed display facts, health, and a foreign source catalog.</summary>
        [Theory]
        [InlineData("firmware-config")]
        [InlineData("ab-facts")]
        [InlineData("slot-health")]
        [InlineData("catalog-source")]
        public async Task DeliveredTpInspectionComparisonRejectsChangedValuesAsync(string change)
        {
            ArgumentNullException.ThrowIfNull(change);
            using TempWorkspace workspace = TempWorkspace.Create("inspection-comparison-regression");
            string tp = workspace.Write("tp.bin", DeliveryTp("NT51929", 1));
            FirmwareInspectionSnapshotInput[] inputs =
            [
                new("tp-a", tp, AbMergeAddressSpaceId: CompositionAddressSpaceIds.TpAInput, AbMergeDpMode: AbMergeDpMode.Dummy),
                new("tp-b", tp, AbMergeAddressSpaceId: CompositionAddressSpaceIds.TpBInput, AbMergeDpMode: AbMergeDpMode.Dummy),
            ];
            (CompositionHostServices v2, CompositionHostServices current) = await Comparison.MetadataBatchHostsAsync();
            FirmwareInspectionBatchResult expected = await v2.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
                "NT51929", inputs, TestContext.Current.CancellationToken);
            FirmwareInspectionBatchResult actual = await current.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
                "NT51929", inputs, TestContext.Current.CancellationToken);
            FirmwareInspectionSnapshot left = expected.InspectionsById["tp-a"];
            FirmwareInspectionSnapshot right = actual.InspectionsById["tp-a"];
            Assert.NotNull(right.FirmwareConfig);
            Assert.NotNull(right.AbMergeFacts);
            Assert.NotNull(right.InputSlotStatus);
            Assert.NotNull(right.InputSlotCatalog);
            Comparison.AssertDeliveredInspectionEqual(left, right, v2, current);
            FirmwareInspectionSnapshot changed = change switch
            {
                "firmware-config" => right with { FirmwareConfig = null },
                "ab-facts" => right with { AbMergeFacts = null },
                "slot-health" => right with { InputSlotStatus = null },
                "catalog-source" => right with { InputSlotCatalog = left.InputSlotCatalog },
                _ => throw new ArgumentOutOfRangeException(nameof(change)),
            };

            _ = Assert.ThrowsAny<XunitException>(() => Comparison.AssertDeliveredInspectionEqual(left, changed, v2, current));
        }
    }
}
