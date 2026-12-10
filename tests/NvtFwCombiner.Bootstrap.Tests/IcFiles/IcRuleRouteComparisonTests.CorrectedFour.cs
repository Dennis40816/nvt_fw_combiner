// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Requires equality and typed negative coverage for the four remaining non-finalizer routes.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets the exact four route selections owned by this correction.</summary>
    public static TheoryData<string, string> CorrectedFourCases => new()
    {
        { "NT51919", "nt51919-ab-merge-512k-ab-merge-ic-count1" },
        { "NT51929", "nt51929-ab-merge-512k-ab-merge-ic-count1" },
        { "NT51932", "nt51932-ab-merge-512k-ab-merge-ic-count1" },
        { "NT51926", "nt51926-general-replace-full-flash-256k" },
    };

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>Every corrected route must compare its complete product and IC plan contracts.</summary>
        [Theory]
        [MemberData(nameof(CorrectedFourCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void CorrectedFourRouteMatchesProductPlan(string icId, string layoutId)
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection(icId, layoutId);
            IcRuleCatalog catalog = Comparison.Products.Catalog;

            IcRuleRouteComparisonResult comparison = Comparison.CompareSelection(catalog, Comparison.RouteIdentity(route.RouteId), route, seed);

            Assert.True(comparison.Compared, comparison.Detail);
            Assert.True(comparison.Status == "PASS", comparison.Detail);
        }

        /// <summary>A changed output naming fact produces DIFF on each of the same four compiler paths.</summary>
        [Theory]
        [MemberData(nameof(CorrectedFourCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void CorrectedFourRouteDetectsChangedFact(string icId, string layoutId)
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection(icId, layoutId);
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = SelectInventoryRule(catalog, route, seed);
            rule = rule with { Naming = rule.Naming with { Template = rule.Naming.Template + ".changed" } };

            IcRuleRouteComparisonResult comparison = Comparison.CompareCorrectedRule(catalog, route, rule);

            Assert.True(comparison.Compared, comparison.Detail);
            Assert.Equal("DIFF", comparison.Status);
            Assert.Contains("naming", comparison.Detail, StringComparison.Ordinal);
        }

        /// <summary>Removing a required input fact fails closed with the typed MissingFact result on every route.</summary>
        [Theory]
        [MemberData(nameof(CorrectedFourCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void CorrectedFourRouteRejectsMissingRequiredInput(string icId, string layoutId)
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection(icId, layoutId);
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = SelectInventoryRule(catalog, route, seed);
            IcRuleCompileRequest request = Comparison.CorrectedFourRequest(route, rule);
            string slot = rule.Plan.UsesInputs.First(slot => rule.Layout.Inputs[slot].Required);
            request = request with { Inputs = [.. request.Inputs.Where(input => input.SlotId != slot)] };

            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(catalog, rule, request)).Error;

            Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
            Assert.Equal(slot, error.Subject);
        }

        /// <summary>AB bank transforms retain the declared addend authority rather than matching only its number.</summary>
        [Theory]
        [InlineData("NT51919")]
        [InlineData("NT51929")]
        [InlineData("NT51932")]
        public void AbMergeDetectsChangedAddendAuthority(string icId)
        {
            ArgumentNullException.ThrowIfNull(icId);
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) =
                InventorySelection(icId, icId.ToLowerInvariant() + "-ab-merge-512k-ab-merge-ic-count1");
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = SelectInventoryRule(catalog, route, seed);
            IcStep transform = rule.Plan.Steps.First(static step => step.Kind == IcStepKind.Transform);
            rule = rule with
            {
                Plan = rule.Plan with
                {
                    Steps = rule.Plan.Steps.Replace(transform, transform with { AddendSource = ScalarTransformAddendSource.Fixed }),
                },
            };

            IcRuleRouteComparisonResult comparison = Comparison.CompareCorrectedRule(catalog, route, rule);

            Assert.Equal("DIFF", comparison.Status);
            Assert.Contains("scalarTransform.addendSource.kind", comparison.Detail, StringComparison.Ordinal);
        }

        /// <summary>AB bank transforms cannot lose the source fact and silently become a fixed addend.</summary>
        [Theory]
        [InlineData("NT51919")]
        [InlineData("NT51929")]
        [InlineData("NT51932")]
        public void AbMergeRejectsMissingAddendAuthority(string icId)
        {
            ArgumentNullException.ThrowIfNull(icId);
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) =
                InventorySelection(icId, icId.ToLowerInvariant() + "-ab-merge-512k-ab-merge-ic-count1");
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = SelectInventoryRule(catalog, route, seed);
            IcRuleCompileRequest request = Comparison.CorrectedFourRequest(route, rule);
            IcStep transform = rule.Plan.Steps.First(static step => step.Kind == IcStepKind.Transform);
            rule = rule with { Plan = rule.Plan with { Steps = rule.Plan.Steps.Replace(transform, transform with { AddendSource = null }) } };

            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(catalog, rule, request)).Error;

            Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
            Assert.Equal("transform.addend-source", error.Subject);
        }

        /// <summary>Exact AB DP container acceptance rejects an input one byte beyond the declared size.</summary>
        [Theory]
        [InlineData("NT51919")]
        [InlineData("NT51929")]
        [InlineData("NT51932")]
        public void AbMergeRejectsOversizedDpContainer(string icId)
        {
            ArgumentNullException.ThrowIfNull(icId);
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) =
                InventorySelection(icId, icId.ToLowerInvariant() + "-ab-merge-512k-ab-merge-ic-count1");
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = SelectInventoryRule(catalog, route, seed);
            IcRuleCompileRequest request = Comparison.CorrectedFourRequest(route, rule);
            IcResolvedInput dp = request.Inputs.First(static input => input.SlotId == "dp-ab-input");
            request = request with { Inputs = request.Inputs.Replace(dp, dp with { Length = dp.Length + 1 }) };

            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(catalog, rule, request)).Error;

            Assert.Equal(IcFileErrorCode.InvalidField, error.Code);
            Assert.Equal(dp.BindingId, error.Subject);
        }

        /// <summary>The General DP route reports a missing physical authorization fact explicitly.</summary>
        [Fact]
        public void GeneralReplaceRejectsMissingDpFact()
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) =
                InventorySelection("NT51926", "nt51926-general-replace-full-flash-256k");
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = SelectInventoryRule(catalog, route, seed);
            IcRuleCompileRequest request = Comparison.CorrectedFourRequest(route, rule);
            rule = rule with { Layout = rule.Layout with { Regions = rule.Layout.Regions.Remove("general-replace-full-flash-dp-code") } };

            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(catalog, rule, request)).Error;

            Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
            Assert.Equal("general-replace-full-flash-dp-code", error.Subject);
        }

        /// <summary>Both compilers refuse header, TP and unmapped targets outside the product's legal DP route.</summary>
        [Theory]
        [InlineData(0x18, nameof(IcFileErrorCode.InvalidField))]
        [InlineData(0x22800, nameof(IcFileErrorCode.InvalidField))]
        [InlineData(0x3C000, nameof(IcFileErrorCode.InvalidField))]
        public void GeneralReplaceCompilersRefuseUnauthorizedMapping(long start, string expectedCode)
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) =
                InventorySelection("NT51926", "nt51926-general-replace-full-flash-256k");
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = SelectInventoryRule(catalog, route, seed);
            ExplicitMapping mapping = GeneralMapping(ExplicitMappingOperationKind.ReplaceRange, new ByteRange(start, 2));
            IcRuleCompileRequest request = Comparison.CorrectedFourRequest(route, rule) with { Mappings = [mapping] };

            V2CompositionPlanCompileResult existing = Comparison.CompileGeneralReplaceProduct(route.IcId, rule.Layout.Size.Length!.Value,
                [new AddressSpace("source-1", 2, AddressSpaceMutability.Immutable)], [mapping]);
            IcFileResult<IcCompiledRulePlan> candidate = IcRuleCompiler.Compile(catalog, rule, request);

            Assert.Null(existing.CompiledComposition);
            Assert.NotEmpty(existing.Issues);
            Assert.Equal(Enum.Parse<IcFileErrorCode>(expectedCode),
                Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(candidate).Error.Code);
        }
    }

    private static IcRuleSelection SelectInventoryRule(IcRuleCatalog catalog, IcRuleInventoryRoute route, IcRuleInventorySelection seed)
    {
        return Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, route.IcId, seed.Binding, seed.Facts)).Value;
    }

    private IcRuleRouteComparisonResult CompareCorrectedRule(IcRuleCatalog catalog, IcRuleInventoryRoute route, IcRuleSelection rule)
    {
        CapabilityRouteIdentity identity = RouteIdentity(route.RouteId);
        return rule.Plan.Kind switch
        {
            ExperienceIds.AbMerge => CompareAbMerge(catalog, identity, rule),
            ExperienceIds.GeneralReplace => CompareGeneral(catalog, route, rule),
            _ => throw new InvalidDataException("Selection is outside the four corrected routes."),
        };
    }

    private IcRuleCompileRequest CorrectedFourRequest(IcRuleInventoryRoute route, IcRuleSelection rule)
    {
        if (rule.Plan.Kind == ExperienceIds.GeneralReplace)
        {
            IcRegion dp = rule.Layout.Regions["general-replace-full-flash-dp-code"];
            return new IcRuleCompileRequest(
                [new IcResolvedInput("reference-image", "reference-base", rule.Layout.Size.Length!.Value),
                 new IcResolvedInput("source-1", "source", 2)],
                [GeneralMapping(ExplicitMappingOperationKind.ReplaceRange, new ByteRange(dp.Range.Start, 2))], []);
        }

        CapabilityRouteIdentity identity = RouteIdentity(route.RouteId);
        CompiledComposition existing = CompileSelectedAb(identity, rule);
        return new IcRuleCompileRequest([.. existing.Plan.AddressSpaces
            .Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
            .Select(static space => new IcResolvedInput(space.AddressSpaceId, space.AddressSpaceId, space.Length))], [], []);
    }

}
