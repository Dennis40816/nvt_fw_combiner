// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks native AB's declared extent, access and public compilation.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private static CompiledRegionAccessContract NativeAbAccess(CompiledRegionAccessContract baseline)
    {
        return new CompiledRegionAccessContract(baseline.Requirements,
            baseline.ResolvedViews.Where(static view => view.GoverningRegionChain[^1].RegionId != "ab-image")
                .Select(static view => new CompiledResolvedPhysicalView(view.ViewId,
                    view.ViewId is "a-bank-output" or "b-bank-output" ? "ab-combiner-transport" : view.AddressSpaceId,
                    view.Range, view.GoverningRegionChain)));
    }

    private static void AssertNativeAbBytes(ReadOnlyMemory<byte> baseline, ReadOnlyMemory<byte> candidate)
    {
        // Only native output extent changes. Every retained byte is compared;
        // a discarded V2 tail must be entirely empty, and growth must be FF.
        int common = Math.Min(baseline.Length, candidate.Length);
        Assert.Equal(baseline[..common].ToArray(), candidate[..common].ToArray());
        Assert.True(baseline.Span[common..].IndexOfAnyExcept((byte)0xFF) < 0);
        Assert.True(candidate.Span[common..].IndexOfAnyExcept((byte)0xFF) < 0);
    }

    private void AssertCapturedNativeAbPlan(CompiledComposition baseline, CompiledComposition actual)
    {
        IcCompilationIdentity identity = Assert.IsType<IcCompilationIdentity>(actual.V2Details.Provenance.IcIdentity);
        string[] slots = [.. actual.V2Details.InputContract.Slots.Select(static slot => slot.SlotId)];
        IcCatalogSelectionDeclaration declaration = Assert.Single(products.Catalog.PublishedRoutes.SelectMany(static route =>
            route.Publication.Selections), declaration => declaration.BindingId == identity.BindingId &&
            declaration.LayoutId == identity.LayoutId && declaration.PlanId == identity.PlanId &&
            slots.Contains("dp-ab-input", StringComparer.Ordinal) == declaration.Facts.ContainsKey("dp-ab-input") &&
            slots.Contains("ldc-input", StringComparer.Ordinal) == declaration.Facts.ContainsKey("ldc-input"));
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(products.Catalog,
            identity.MemberId, declaration.BindingId, declaration.Facts)).Value;
        Assert.True(selection.Plan.Initial.Length is { FurthestPlacementEnd: true });
        IcRuleCompileRequest request = new([.. actual.Plan.AddressSpaces.Where(static space =>
                space.Mutability == AddressSpaceMutability.Immutable).Select(static space =>
                new IcResolvedInput(space.AddressSpaceId, space.AddressSpaceId, space.Length))], [],
            IcBuiltInFirmwareRouteCompilation.ResolveMapBoundProcessors(products.Catalog, selection));
        IcCompiledRulePlan declared = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(products.Catalog, selection, request)).Value;
        Assert.Empty(NeutralPlanComparison.Compare(declared.Plan, actual.Plan));
        Assert.Empty(CompareSyntheticNativeAbPlan(baseline.Plan, declared.Plan));
        AssertDeclaredNativeAbContracts(selection, declared, request, actual);
    }

    private static void AssertDeclaredNativeAbContracts(IcRuleSelection selection, IcCompiledRulePlan declared,
        IcRuleCompileRequest request, CompiledComposition actual)
    {
        IcContractProjection projection = IcContractProjector.Project(selection, declared, request.Inputs);
        CompiledInputContract inputs = Assert.IsType<IcFileResult<CompiledInputContract>.Success>(projection.InputContract).Value;
        CompiledRegionAccessContract access = Assert.IsType<IcFileResult<CompiledRegionAccessContract>.Success>(projection.RegionAccessContract).Value;
        CompiledOutputNamingRequirement naming = Assert.IsType<IcFileResult<CompiledOutputNamingRequirement>.Success>(projection.OutputNamingRequirement).Value;
        Assert.Null(IcContractStructuralComparer.FirstDifference(inputs, actual.V2Details.InputContract, "InputContract"));
        Assert.Null(IcContractStructuralComparer.FirstDifference(access, actual.V2Details.RegionAccessContract, "RegionAccessContract"));
        Assert.Null(IcContractStructuralComparer.FirstDifference(naming, actual.V2Details.OutputNamingRequirement, "OutputNamingRequirement"));
    }

    /// <summary>Runs counterexamples for the native AB byte contract.</summary>
    public sealed partial class Group05
    {
        /// <summary>A changed retained byte or nonempty removed/added tail cannot pass the native proof.</summary>
        [Theory]
        [Trait("Evidence", "SyntheticOracle")]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public void SyntheticNativeAbContractRejectsByteOrTailChanges(int scenario)
        {
            byte[] baseline = scenario == 1 ? [0x11, 0x22] : [0x11, 0xFF];
            byte[] candidate = scenario == 0 ? [0x12] : scenario == 1 ? [0x11] : [0x11, 0xFF, 0x22];

            _ = Assert.ThrowsAny<XunitException>(() => AssertNativeAbBytes(baseline, candidate));
        }
    }
}
