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
        /// <summary>Two-chip references refuse FW1 and retain complete public Preview and Build bytes at FW2.</summary>
        [Theory]
        [InlineData("NT51919", 1)]
        [InlineData("NT51929", 1)]
        [InlineData("NT51919", 2)]
        [InlineData("NT51929", 2)]
        public async Task MeasurementCtrlRamTwoChipHostsEnforceFloorOrMatchOutputs(string ic, byte major)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("measure-ctrlram1-two-chip");
            Dictionary<string, byte[]> inputs = Comparison.MeasurementVersionInputs(ic, major, 0, 0, await Comparison.CtrlRamHostAsync(false), 2);
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(inputs[CompositionSlotIds.ReplaceBase],
                out FirmwareConfigMetadata metadata));
            Assert.Equal($"{major}.0.0", metadata.CommonFwVersion);
            Comparison.CapturedOutput.WriteLine($"synthetic: existing version/count builder; Common FW {major}.0.0; two chips; not Golden");

            CtrlRamAuthoringSessionPreparation result = await Comparison.AssertMeasuredCtrlRamOutcomeAsync(
                ic, IcNumberSelectionTokens.CascadeTwoToEight, inputs, workspace);
            Assert.Equal(major >= 2, result.Succeeded);
            Assert.Equal(major >= 2 ? null : CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported,
                result.Issues.Count == 0 ? null : result.Issues[0].Code);
        }

        /// <summary>The single-chip fixture refuses FW1 and retains complete public Preview and Build bytes at FW2.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        public async Task MeasurementCtrlRamSingleChipHostsEnforceFloorOrMatchOutputs(byte major)
        {
            using TempWorkspace workspace = TempWorkspace.Create("measure-ctrlram1-single");
            Dictionary<string, byte[]> inputs = Comparison.MeasurementVersionInputs("NT51932", major, 0, 0, await Comparison.CtrlRamHostAsync(false));
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(inputs[CompositionSlotIds.ReplaceBase],
                out FirmwareConfigMetadata metadata));
            Assert.Equal($"{major}.0.0", metadata.CommonFwVersion);
            Comparison.CapturedOutput.WriteLine($"synthetic: existing version/count builder; Common FW {major}.0.0; single chip; not Golden");

            CtrlRamAuthoringSessionPreparation result = await Comparison.AssertMeasuredCtrlRamOutcomeAsync(
                "NT51932", "single", inputs, workspace);
            Assert.Equal(major >= 2, result.Succeeded);
            Assert.Equal(major >= 2 ? null : CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported,
                result.Issues.Count == 0 ? null : result.Issues[0].Code);
        }
    }
}
