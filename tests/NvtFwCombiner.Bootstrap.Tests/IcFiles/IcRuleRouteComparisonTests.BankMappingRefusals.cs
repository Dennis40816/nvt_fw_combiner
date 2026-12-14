// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Routes bank source refusals through the same V2 local admission.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>Duplicate and oversized bank sources preserve the complete V2 local issues through the outer IC source.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BankSourceRefusalMatchesCompleteV2LocalIssues(bool oversized)
        {
            (CapabilityRouteIdentity identity, IcRuleSelection selection) = Comparison.BankProofSelection("NT51919", "2-8-ic");
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest seed, ImmutableArray<PlanDifference> _) =
                Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            IcResolvedInput original = seed.Banks[0].TpSources[0];
            ImmutableArray<IcResolvedInput> sources = oversized
                ? [.. seed.Banks[0].TpSources.Select(source => source == original ? source with { Length = 2147483648L } : source)]
                : [.. seed.Banks[0].TpSources, original];
            IcBankReplaceCompileRequest request = seed with
            {
                BaseRequest = seed.BaseRequest with { Inputs = [seed.ReferenceBinding, .. sources] },
                Banks = [.. seed.Banks.Select(bank => bank with { TpSources = sources })],
            };
            BankReplaceRouteBinding route = Comparison.Products.FindBankDefinition(identity.RouteId)
                ?? throw new InvalidDataException("No bank route.");
            V2RuntimeReferenceReplaceCompileRequest replace = BankSelectionSourceRequests(prepared, request)[0].Replace;
            V2CompositionPlanCompileResult expected = BuiltInV2BundleRegistry.All[route.Local.Route.BundleId].CompileRuntimeReferenceReplace(
                route.Local.Route.ProfileId, route.Local.Route.ProfileVersion, identity.IcId, ExperienceIds.CtrlRamReplace,
                seed.Topology, [new FirmwareArtifactPayload("reference-base", prepared.Banks[0].Reference.Bytes)], replace);
            IcFileResult<IcCompiledRulePlan> actual = IcRuleCompiler.Compile(Comparison.Products.Catalog, selection, request);

            const string code = "profile.v2.runtime-reference-replace.binding-invalid";
            CompositionIssue invalid = new(code,
                "Runtime reference-replace bindings must be unique declared reference or source instances with valid exact lengths.");
            CompositionIssue[] issues = oversized
                ? [invalid, new CompositionIssue(code,
                    "Runtime reference-replace compilation requires exactly one map-capacity reference binding and one or more typed per-binding sources.")]
                : [invalid];
            Assert.False(expected.IsCompiled);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(issues, expected.Issues, "Bank.V2.Issues"));
            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(actual).Error;
            Assert.Empty(IcContractStructuralComparer.AllDifferences(issues, error.CompilationIssues, "Bank.Compiler.Issues"));
            Comparison.AssertBankBindingRefusal(identity, request, issues);
        }
    }

    private void AssertBankBindingRefusal(CapabilityRouteIdentity identity, IcBankReplaceCompileRequest request,
        IReadOnlyList<CompositionIssue> issues)
    {
        IcBuiltInFirmwareSource source = RuntimePinnedSource(identity,
            products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
        IcRuleCatalog catalog = source.Catalog.Require();
        IcPublishedRoute row = Assert.Single(catalog.PublishedRoutes, row => row.RouteId == identity.RouteId);
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
        IcFileError error = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(
            IcPublishedPlanBinding.Admit(row, declaration, catalog, source.Capture.Capture!.Identity,
                source.ReadRuntimeAuthority(identity).Require(), request)).Error;
        BuiltInFirmwareSourceResult<CompiledComposition> published = source.Compilation.CompileBankReplace(identity, declaration, request);

        Assert.Empty(IcContractStructuralComparer.AllDifferences(issues, error.CompilationIssues, "Bank.Binding.Issues"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(issues, published.GetIssues(), "Bank.Public.Issues"));
    }
}
