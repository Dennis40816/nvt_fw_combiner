// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Distinguishes canonical layout provenance from public number-selector provenance.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Canonical bank compilation retains the complete independently selected layout topology.</summary>
        [Theory]
        [MemberData(nameof(PartialAbReplaceRows), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void PartialCanonicalLayoutTopologyMatchesV2WithoutChangingThePublicRequest(
            string routeId, string binding, string banks)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            ArgumentNullException.ThrowIfNull(binding);
            ArgumentNullException.ThrowIfNull(banks);
            (IcRuleInventoryRoute route, IcRuleInventorySelection inventory) = ManifestRow(routeId, binding);
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                Comparison.Products.Catalog, route.IcId, binding, inventory.Facts.SetItem("setting.banks", IcFactValue.String(banks)))).Value;
            CapabilityRouteIdentity identity = Comparison.RouteIdentity(routeId);
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request,
                ImmutableArray<PlanDifference> commands) = Comparison.PrepareCanonicalBankComparison(
                    Comparison.Products.Catalog, identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            CompiledComposition actual = Comparison.Products.DynamicSource.Compilation.CompileBankReplace(identity,
                Comparison.DynamicDeclaration(identity, selection), request).Require();
            CompiledComposition expected = Comparison.Products.AssembleBankProduct(prepared);
            BuiltInAbCtrlRamRoute expectedPublic = new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, request.Reference).Require();
            BuiltInAbCtrlRamRoute actualPublic = Comparison.Products.DynamicSource.ReadAbCtrlRamRoute(identity, request.Reference).Require();

            Assert.Empty(commands);
            Assert.Equal(expected.V2Details.Provenance.PhysicalContext.TopologySelection,
                actual.V2Details.Provenance.PhysicalContext.TopologySelection);
            Assert.Equal(expected.V2Details.Provenance.ResolvedMap.TopologySelection,
                actual.V2Details.Provenance.ResolvedMap.TopologySelection);
            Assert.Equal(expectedPublic.Layout.V2Details.Provenance.PhysicalContext.TopologySelection,
                actualPublic.Layout.V2Details.Provenance.PhysicalContext.TopologySelection);
            Assert.True(MatchesExpectedDifferences(routeId, [.. CompositionDifferences(expected, actual)]));
        }
    }
}
