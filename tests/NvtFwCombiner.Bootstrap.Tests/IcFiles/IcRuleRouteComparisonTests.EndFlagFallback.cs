// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Native partial-bank processing keeps declared write authority after a successful fallback read.</summary>
    public sealed partial class Group05
    {
        /// <summary>A declared bank A cannot suppress bank B's fallback-specific write refusal.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(0x40000)]
        public void PartialNativeBankFallbackRefusesWritesWithTheExactTypedReason(int bankStart)
        {
            IcRuleInventoryRoute route = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(), static row =>
                row.RouteId == "route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k");
            IcRuleInventorySelection seed = route.Selections[0];
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                catalog, "NT51950", seed.Binding, seed.Facts.SetItem("setting.banks", IcFactValue.String("both")))).Value;
            CapabilityRouteIdentity identity = Comparison.RouteIdentity(route.RouteId);
            (V2RuntimeReferenceBankReplacePlan _, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
                Comparison.PrepareCanonicalBankComparison(catalog, identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            _ = Assert.IsType<IcFileResult<int>.Success>(
                IcRuleCompiler.InspectBankReplaceReference(catalog, selection, request.Reference, out _));
            byte[] moved = request.Reference.Bytes.ToArray();
            moved.AsSpan(bankStart + 0x36000, 0x1000).CopyTo(moved.AsSpan(bankStart + 0x34000));
            moved.AsSpan(bankStart + 0x36FFC, 4).Clear();
            moved[bankStart + 0x34000] = 0x27;
            moved[bankStart + 0x34001] = 0xD8;
            moved[bankStart + 0x34017] = 1;
            FirmwareNvtEndFlagResolution resolution = Comparison.Products.DynamicSource.ReadCtrlRamBaseNvtEndFlag("NT51950").Require();
            Assert.Equal(0x34FFC, FirmwareNvtEndFlag.Locate(moved.AsSpan(bankStart, 0x40000), resolution,
                out int count, out bool fallback));
            Assert.True(fallback);
            Assert.Equal(1, count);

            IcFileError error = Assert.IsType<IcFileResult<int>.Failure>(IcRuleCompiler.InspectBankReplaceReference(
                catalog, selection, new FirmwareArtifactPayload("reference-base", moved), out _)).Error;

            Assert.Equal(IcFileErrorCode.UnsupportedPlan, error.Code);
            Assert.Equal(FirmwareNvtEndFlag.FallbackWriteRefusalCode, error.Subject);
        }
    }
}
