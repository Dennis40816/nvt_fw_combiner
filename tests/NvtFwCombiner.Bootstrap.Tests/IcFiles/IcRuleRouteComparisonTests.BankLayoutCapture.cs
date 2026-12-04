// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks the comparison fixture against the V2 public reference-layout owner.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>An exact-length reference retains the same complete capture and input contract as the V2 host.</summary>
        [Theory]
        [InlineData("NT51950", "1-ic")]
        [InlineData("NT51950", "2-ic")]
        [InlineData("NT51951", "1-ic")]
        public void BankComparisonLayoutRetainsTheV2PublicCapture(string ic, string variant)
        {
            (CapabilityRouteIdentity identity, IcRuleSelection rule) = Comparison.BankProofSelection(ic, variant);
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request,
                ImmutableArray<PlanDifference> _) = Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, rule, 0, false,
                    out string blocker) ?? throw new InvalidDataException(blocker);
            CompiledComposition expected = new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, request.Reference).Require().Layout;
            Assert.NotEmpty(expected.V2Details.Provenance.ResolvedMap.ArtifactIdentities);

            Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, prepared.AbLayout.Plan));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.V2Details.InputContract,
                prepared.AbLayout.V2Details.InputContract, "Layout.InputContract"));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.V2Details.Provenance.ResolvedMap.ArtifactIdentities,
                prepared.AbLayout.V2Details.Provenance.ResolvedMap.ArtifactIdentities, "Layout.CapturedArtifacts"));
        }
    }
}
