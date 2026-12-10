// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures synthetic FW1 witnesses without promoting them to Golden evidence.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>Two-chip FW1 cascade references retain complete public Preview and Build bytes.</summary>
        [Theory]
        [InlineData("NT51919")]
        [InlineData("NT51929")]
        public async Task MeasurementCtrlRam1TwoChipHostsMatchV2(string ic)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("measure-ctrlram1-two-chip");
            Dictionary<string, byte[]> inputs = Comparison.MeasurementVersionInputs(ic, 1, 0, 0, await Comparison.CtrlRamHostAsync(false), 2);
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(inputs[CompositionSlotIds.ReplaceBase],
                out FirmwareConfigMetadata metadata));
            Assert.StartsWith("1.", metadata.CommonFwVersion, StringComparison.Ordinal);
            Comparison.CapturedOutput.WriteLine("synthetic: existing version/count builder; Common FW 1.0.0; two chips; not Golden");

            await Comparison.AssertCtrlRamHostRunsEqualAsync(ic, IcNumberSelectionTokens.CascadeTwoToEight, inputs, null, workspace);
        }

        /// <summary>The FW1 single-chip fixture retains complete public Preview and Build bytes.</summary>
        [Fact]
        public async Task MeasurementCtrlRam1SingleChipHostsMatchV2()
        {
            using TempWorkspace workspace = TempWorkspace.Create("measure-ctrlram1-single");
            Dictionary<string, byte[]> inputs = Comparison.MeasurementVersionInputs("NT51932", 1, 0, 0, await Comparison.CtrlRamHostAsync(false));
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(inputs[CompositionSlotIds.ReplaceBase],
                out FirmwareConfigMetadata metadata));
            Assert.StartsWith("1.", metadata.CommonFwVersion, StringComparison.Ordinal);
            Comparison.CapturedOutput.WriteLine("synthetic: existing version/count builder; Common FW 1.0.0; single chip; not Golden");

            await Comparison.AssertCtrlRamHostRunsEqualAsync("NT51932", "single", inputs, null, workspace);
        }
    }
}
