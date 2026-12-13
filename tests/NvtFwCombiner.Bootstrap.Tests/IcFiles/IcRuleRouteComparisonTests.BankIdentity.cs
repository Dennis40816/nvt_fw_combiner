// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks bank source identity allowances through the route matrix comparison.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>A declaration-only layout remains unbound while its bank composition matches V2.</summary>
        [Fact]
        public void BankIdentityAllowanceRequiresTheCanonicalIcDefinition()
        {
            (CompiledComposition expected, CompiledComposition actual) = Comparison.CompileBankIdentityComparison();
            IReferenceBankCompilationContext bank = Assert.IsType<IcPhysicalMapCompilationContext>(actual.V2Details.Provenance.Context)
                .BankReference ?? throw new InvalidOperationException("No bank reference.");

            IcRuleRouteComparisonResult result = AppendDynamicResult(new IcRuleRouteComparisonResult("PASS", true, "bank identity"),
                expected, new BuiltInFirmwareSourceResult<CompiledComposition>.Available(actual));

            Assert.Null(bank.LayoutComposition.CapabilityFingerprint);
            Assert.NotEqual(expected.V2Details.Provenance.PhysicalContext.BankReference?.DefinitionContentHash, bank.DefinitionContentHash);
            Assert.Equal(actual.V2Details.Provenance.DefinitionContentHash, bank.DefinitionContentHash);
            Assert.Equal("PASS", result.Status);
        }

        /// <summary>Even a substituted V2 hash must fail the same comparison used by every bank route.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BankDefinitionHashTamperIsReportedByRouteComparison(bool substituteV2Hash)
        {
            (CompiledComposition expected, CompiledComposition actual) = Comparison.CompileBankIdentityComparison();
            IcReferenceBankCompilationContext bank = Assert.IsType<IcReferenceBankCompilationContext>(
                Assert.IsType<IcPhysicalMapCompilationContext>(actual.V2Details.Provenance.Context).BankReference);
            string changed = substituteV2Hash
                ? expected.V2Details.Provenance.PhysicalContext.BankReference?.DefinitionContentHash ??
                    throw new InvalidOperationException("No V2 bank definition.")
                : new string('1', 64);
            Assert.NotEqual(bank.DefinitionContentHash, changed);
            BankDefinitionHashForTamper(bank) = changed;

            IcRuleRouteComparisonResult result = AppendDynamicResult(new IcRuleRouteComparisonResult("PASS", true, "bank identity"),
                expected, new BuiltInFirmwareSourceResult<CompiledComposition>.Available(actual));

            Assert.Equal("DIFF", result.Status);
            Assert.Contains("Composition.Physical.BankReference.DefinitionContentHash", result.Detail, StringComparison.Ordinal);
            Assert.Contains(changed, result.Detail, StringComparison.Ordinal);
        }

        /// <summary>A bank cannot obtain its declaration-only layout when that layout has no policy pin.</summary>
        [Fact]
        public void BankReplaceRefusesLayoutWithoutPolicyPin()
        {
            (CapabilityRouteIdentity identity, IcRuleSelection rule) = Comparison.BankProofSelection("NT51919", "2-8-ic");
            (V2RuntimeReferenceBankReplacePlan _, IcBankReplaceCompileRequest request,
                ImmutableArray<PlanDifference> _) = Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, rule, 0, false,
                out string blocker) ?? throw new InvalidDataException(blocker);
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(candidate => candidate.RouteId == identity.RouteId);
            IcPublishedRoute layout = Assert.Single(Comparison.Products.DynamicSource.Publication.FindDynamicBankLayouts(identity, row));
            CanonicalCapabilityPolicySnapshot policy = Comparison.Products.Policy with
            {
                Routes = [.. Comparison.Products.Policy.Routes.Where(route => route.Identity.RouteId != layout.RouteId)],
            };
            // Existing diagnostic seams isolate the local policy-pin gate from the earlier whole-catalog association gate.
            IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, runtimePublications: [], diagnosticPolicy: policy);
            BuiltInFirmwareSourceRefusal expected = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused>(
                source.ReadAbCtrlRamRoute(identity, request.Reference)).Refusal;

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
                source.Compilation.CompileBankReplace(identity, Comparison.DynamicDeclaration(identity, rule), request)).Refusal;

            Comparison.CapturedOutput.WriteLine($"Actual refusal: {refusal}; " + CompositionExecutionTestSupport.FormatIssues(refusal.CompilationIssues) + " | " +
                JsonSerializer.Serialize(new
                {
                    refusal.Kind,
                    refusal.Fact,
                    refusal.IcError,
                    refusal.CaptureRefusal,
                    refusal.CompilationIssues,
                    refusal.CatalogIssue,
                    refusal.MetadataItems,
                    refusal.PlanBindingRefusal,
                }));
            Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
            Assert.Equal("Dynamic.Publication.PolicyPin", refusal.Fact);
            AssertAbInspectionRefusal(expected, refusal);
        }
    }

    private (CompiledComposition Expected, CompiledComposition Actual) CompileBankIdentityComparison()
    {
        (CapabilityRouteIdentity identity, IcRuleSelection rule) = BankProofSelection("NT51919", "2-8-ic");
        (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request,
            ImmutableArray<PlanDifference> _) = PrepareCanonicalBankComparison(products.Catalog, identity, rule, 0, false,
            out string blocker) ?? throw new InvalidDataException(blocker);
        return (products.AssembleBankProduct(prepared),
            products.DynamicSource.Compilation.CompileBankReplace(identity, DynamicDeclaration(identity, rule), request).Require());
    }

    // Fault injection only: the Domain constructor computes this immutable value, so ordinary construction cannot corrupt it.
    // Each caller owns a freshly materialized composition; no cached product or published declaration is mutated.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<DefinitionContentHash>k__BackingField")]
    private static extern ref string BankDefinitionHashForTamper(IcReferenceBankCompilationContext bank);
}
