// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains IC source admission when comparing edited firmware with V2.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>A valid bank edit with a V2 layout reaches the exact IC layout refusal.</summary>
        [Fact]
        public void BankFirmwareVersionRejectsV2LayoutAtIcAdmission()
        {
            (CapabilityRouteIdentity identity, IcRuleSelection _) = Comparison.BankProofSelection("NT51929", "1-ic");
            (V2RuntimeReferenceBankReplacePlan expected, IcBankReplaceCompileRequest request, IcRuleSelection _) =
                Comparison.PrepareBankFirmwareVersionComparison(identity.RouteId, 1, "a", "a-bank");
            IcBuiltInFirmwareSource source = Comparison.RuntimePinnedSource(identity,
                Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
            IcPublishedRoute row = Assert.Single(source.Catalog.Require().PublishedRoutes, row => row.RouteId == identity.RouteId);

            BuiltInFirmwareSourceResult<CompiledComposition> result = new IcBuiltInFirmwareRouteCompilation(source)
                .CompileCtrlRamBanks(identity, row, request.Reference, request.Topology.ChipCount,
                    BankSelectionSourceRequests(expected, request), expected.AbLayout);

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(result).Refusal;
            Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.MissingFact,
                "Dynamic.ReferenceBanks.ExactIcLayout"), refusal);
        }
    }
}
