// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares public AB layouts and exact bank admission independently of external tool execution.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Every measured failing bank/count tuple retains V2 plans and its exact published proof contract.</summary>
        [Theory]
        [InlineData("NT51950", "1-ic", 1, "a")]
        [InlineData("NT51950", "2-ic", 2, "a")]
        [InlineData("NT51951", "1-ic", 1, "a")]
        [InlineData("NT51951", "2-ic", 2, "a")]
        [InlineData("NT51932", "2-8-ic", 3, "both")]
        [InlineData("NT51950", "1-ic", 1, "b")]
        [InlineData("NT51950", "1-ic", 1, "both")]
        [InlineData("NT51950", "2-ic", 2, "b")]
        [InlineData("NT51950", "2-ic", 2, "both")]
        [InlineData("NT51951", "1-ic", 1, "b")]
        [InlineData("NT51951", "1-ic", 1, "both")]
        [InlineData("NT51951", "2-ic", 2, "b")]
        [InlineData("NT51951", "2-ic", 2, "both")]
        public void AbRuntimeBankAdmissionMatchesV2(string ic, string variant, int count, string banks)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(variant);
            ArgumentNullException.ThrowIfNull(banks);
            (CapabilityRouteIdentity identity, IcRuleSelection seed) = Comparison.BankProofSelection(ic, variant);
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                Comparison.Products.Catalog, ic, seed.Binding.Id, seed.Facts.SetItem("ic-count", IcFactValue.Integer(count))
                    .SetItem("setting.banks", IcFactValue.String(banks)))).Value;
            (V2RuntimeReferenceBankReplacePlan expected, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> commands) =
                Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            V2BuiltInFirmwareSource v2 = new();
            BuiltInAbCtrlRamRoute original = v2.ReadAbCtrlRamRoute(identity, request.Reference).Require();
            BuiltInAbCtrlRamRoute current = Comparison.Products.DynamicSource.ReadAbCtrlRamRoute(identity, request.Reference).Require();
            V2RuntimeReferenceBankReplaceRequest[] requests = Comparison.CompleteBankAdmissionRequests(expected, request, identity);

            CompiledComposition actual = current.Compile(requests).Require();
            CompiledComposition baseline = original.Compile(requests).Require();
            _ = RuntimeReferenceCompilationProof.CreateBankReplace(baseline, Comparison.BankPostbuildPlans(identity, request));
            RuntimeReferenceCompilationProof proof = RuntimeReferenceCompilationProof.CreateBankReplace(actual, Comparison.BankPostbuildPlans(identity, request));
            CanonicalDynamicRoute publication = Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require();

            publication.CompilationContract.ValidateCompilation(identity, actual, MetadataPlanDefinition.Empty, proof, publication.MemoryLayoutContext);
            Assert.Empty(commands);
            List<PlanDifference> differences = CompositionDifferences(baseline, actual);
            if (ic is "NT51950" or "NT51951")
            {
                // Replace still has the same executable plan and bank-local
                // contracts. Only its associated Merge layout now uses native AB.
                Comparison.AssertCapturedNativeAbPlan(original.Layout, current.Layout);
                CompiledRegionAccessContract access = NativeAbAccess(baseline.V2Details.RegionAccessContract);
                Assert.Null(IcContractStructuralComparer.FirstDifference(access, actual.V2Details.RegionAccessContract, "Access"));
                PlanDifference[] associatedLayout =
                [
                    .. IcContractStructuralComparer.AllDifferences(baseline.V2Details.RegionAccessContract, access, "RegionAccessContract"),
                    .. NeutralPlanComparison.Compare(original.Layout.Plan, current.Layout.Plan).Select(static difference =>
                        difference with { Path = "Physical.BankReference.LayoutComposition." + difference.Path }),
                    .. IcContractStructuralComparer.AllDifferences(original.Layout.V2Details.InputContract,
                        current.Layout.V2Details.InputContract, "Physical.BankReference.LayoutComposition.InputContract"),
                    .. IcContractStructuralComparer.AllDifferences(original.Layout.V2Details.RegionAccessContract,
                        current.Layout.V2Details.RegionAccessContract, "Physical.BankReference.LayoutComposition.RegionAccessContract"),
                ];
                Assert.All(associatedLayout.Except(ExpectedLdcDifferences(identity.RouteId)),
                    difference => Assert.True(differences.Remove(difference), difference.ToString()));
            }
            Assert.True(MatchesExpectedDifferences(identity.RouteId, [.. differences]), string.Join("; ", differences));
            Assert.Equal(original.Layout.V2Details.Provenance.PhysicalContext.TopologySelection,
                current.Layout.V2Details.Provenance.PhysicalContext.TopologySelection);
            Assert.Equal(baseline.V2Details.Provenance.PhysicalContext.TopologySelection,
                actual.V2Details.Provenance.PhysicalContext.TopologySelection);
        }

        /// <summary>An unrelated hash or mismatched postbuild tuple cannot borrow another admitted bank definition.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void AbRuntimeBankAdmissionRejectsForeignDefinitionOrBindings(bool foreignHash)
        {
            (CapabilityRouteIdentity identity, IcRuleSelection selection) = Comparison.BankProofSelection("NT51919", "2-8-ic");
            (V2RuntimeReferenceBankReplacePlan expected, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
                Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            CompiledComposition actual = Comparison.Products.DynamicSource.ReadAbCtrlRamRoute(identity, request.Reference).Require()
                .Compile(BankSelectionSourceRequests(expected, request)).Require();
            RuntimeReferenceCompilationProof proof = RuntimeReferenceCompilationProof.CreateBankReplace(actual, Comparison.BankPostbuildPlans(identity, request));
            CanonicalDynamicRoute publication = Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require();
            string hash = actual.V2Details.Provenance.PhysicalContext.BankReference!.DefinitionContentHash;
            string declared = foreignHash ? new string('1', 64) : hash;
            CanonicalCapabilityCompilationContract changed = publication.CompilationContract.WithBankDefinitions(
                ImmutableDictionary<string, ImmutableArray<string>>.Empty.Add(declared,
                    ["bank-definition:" + declared, "postbuild-selector:undeclared"]));

            _ = Assert.Throws<ArgumentException>(() => changed.ValidateCompilation(identity, actual,
                MetadataPlanDefinition.Empty, proof, publication.MemoryLayoutContext));
        }

        /// <summary>Swapping the same postbuild bindings between definitions changes the capability pin.</summary>
        [Fact]
        public void AbBankDefinitionPinBindsEachPostbuildTuple()
        {
            string first = new('1', 64);
            string second = new('2', 64);
            CapabilityRouteIdentity identity = new("NT51950", ExperienceIds.CtrlRamReplace, "1-ic", "nt51950-ab-merge-512k");
            CanonicalCapabilityCompilationContract original = new("bank", "1.0.0", first, [identity.MapVariant],
                CapabilityDefinitionFingerprint.RuntimeBankReplaceCompilerSemanticId);
            ImmutableDictionary<string, ImmutableArray<string>> declarations = ImmutableDictionary<string, ImmutableArray<string>>.Empty
                .Add(first, ["bank-definition:" + first, "postbuild-plan:first"])
                .Add(second, ["bank-definition:" + second, "postbuild-plan:second"]);
            ImmutableDictionary<string, ImmutableArray<string>> swapped = declarations
                .SetItem(first, ["bank-definition:" + first, "postbuild-plan:second"])
                .SetItem(second, ["bank-definition:" + second, "postbuild-plan:first"]);
            CanonicalCapabilityCompilationContract expected = original.WithBankDefinitions(declarations);
            CanonicalCapabilityCompilationContract changed = original.WithBankDefinitions(swapped);

            Assert.NotEqual(
                CapabilityDefinitionFingerprint.Compute(identity, expected.ProfileId, expected.ProfileVersion,
                    expected.TrustedDefinitionSha256, expected.AllowedMapVariantIds, expected.CompilerSemanticId, expected.SemanticBindingIds),
                CapabilityDefinitionFingerprint.Compute(identity, changed.ProfileId, changed.ProfileVersion,
                    changed.TrustedDefinitionSha256, changed.AllowedMapVariantIds, changed.CompilerSemanticId, changed.SemanticBindingIds));
        }
    }
}
