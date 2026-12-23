// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks ordinary invalid inputs on the published AB LDC route.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs comparison cases through the existing shared helper owner.</summary>
    public sealed partial class Group06
    {
        /// <summary>Incomplete LDC backup coverage and unreadable or mismatched TP counts refuse before execution.</summary>
        [Theory]
        [InlineData(0xE0FFF, 1, CompositionIssueCodes.InputSourceViewIncomplete)]
        [InlineData(0x80000, 1, CompositionIssueCodes.InputSourceViewIncomplete)]
        [InlineData(0xE1000, 2, "AB_LDC_TP_IC_COUNT_MISMATCH")]
        [InlineData(0xE1000, 0, "AB_LDC_TP_IC_COUNT_UNREADABLE")]
        [InlineData(0xE1000, 3, "AB_LDC_TP_IC_COUNT_UNREADABLE")]
        public void PublishedAbLdcRejectsInvalidInputs(int length, int countB, string code)
        {
            (IcRuleSelection _, IcRuleCompileRequest request) =
                Comparison.LdcAbCase(1, length);
            Dictionary<string, byte[]> inputs = LdcAbSyntheticInputs(request, 1);
            inputs["tp-b-input"][0x36017] = checked((byte)countB);
            FirmwareArtifactPayload[] captures = [.. inputs.Select(static pair => new FirmwareArtifactPayload(pair.Key, pair.Value))];
            CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.AbMerge, "selector-free", "nt51951-ab-merge-1024k");
            IcBuiltInFirmwareRouteCompilation compiler = new(Comparison.Products.DynamicSource);

            BuiltInFirmwareSourceResult<CanonicalCompiledRoute> result = compiler.CompileMapBoundPublication(
                identity, 0x100000, captures, [.. inputs.Keys], null, null);

            _ = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused>(result);
            Assert.Contains(result.GetIssues(), issue => issue.Code == code);
        }

        /// <summary>A TP-B input that is not selected yet leaves the LDC count undecided instead of unreadable.</summary>
        [Fact]
        public void PublishedAbLdcWithPendingTpBDoesNotReportUnreadableCount()
        {
            (IcRuleSelection _, IcRuleCompileRequest request) = Comparison.LdcAbCase(1, 0xE1000);
            Dictionary<string, byte[]> inputs = LdcAbSyntheticInputs(request, 1);
            _ = inputs.Remove("tp-b-input");
            FirmwareArtifactPayload[] captures = [.. inputs.Select(static pair => new FirmwareArtifactPayload(pair.Key, pair.Value))];
            CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.AbMerge, "selector-free", "nt51951-ab-merge-1024k");
            IcBuiltInFirmwareRouteCompilation compiler = new(Comparison.Products.DynamicSource);

            BuiltInFirmwareSourceResult<CanonicalCompiledRoute> result = compiler.CompileMapBoundPublication(
                identity, 0x100000, captures, [.. inputs.Keys], null, null);

            Assert.DoesNotContain(result.GetIssues(), static issue => issue.Code == "AB_LDC_TP_IC_COUNT_UNREADABLE");
        }
    }
}
