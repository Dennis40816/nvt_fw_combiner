// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains the exclusions and complete definition pin authority of runtime admission.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>Both typed runtime entries retain the compiler's refusal of malformed firmware edits.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void PinnedRuntimeEntryRetainsMalformedFirmwareVersionRefusal(bool bank)
        {
            CapabilityRouteIdentity identity = bank
                ? CanonicalDynamicRouteInventory.FindBankReplaceBinding("NT51919", "2-8-ic")!.Identity : Comparison.PinnedReferenceIdentity();
            IcBuiltInFirmwareSource source = Comparison.RuntimePinnedSource(identity,
                Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
            IcPublishedRoute row = source.Catalog.Require().PublishedRoutes.First(row => row.RouteId == identity.RouteId);
            IcRuleCompileRequest request = new([], [], []) { FirmwareVersionEdit = VersionEdit(0x22000) };
            IcBankReplaceCompileRequest bankRequest = new(request, new FirmwareArtifactPayload("reference-base", new byte[1]),
                new IcResolvedInput("reference-base", "reference-base", 1),
                new TopologySelection(1, "single", TopologySelectionSource.Requested, "ic-count"), []);
            IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> result = bank
                ? IcPublishedPlanBinding.Admit(row, row.Publication.Selections[0], source.Catalog.Require(),
                    source.Capture.Capture!.Identity, source.ReadRuntimeAuthority(identity).Require(), bankRequest)
                : IcPublishedPlanBinding.Admit(row, row.Publication.Selections[0], source.Catalog.Require(),
                    source.Capture.Capture!.Identity, source.ReadRuntimeAuthority(identity).Require(), request);
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.SelectPublished(
                source.Catalog.Require(), row, row.Publication.Selections[0], [])).Value;
            IcFileResult<IcCompiledRulePlan> compiled = bank
                ? IcRuleCompiler.Compile(source.Catalog.Require(), selection, bankRequest)
                : IcRuleCompiler.Compile(source.Catalog.Require(), selection, request);
            IcFileError compilerError = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(compiled).Error;
            IcFileError bindingError = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(result).Error;
            Assert.Equal(compilerError.Code, bindingError.Code);
            Assert.Equal(compilerError.Mark, bindingError.Mark);
            Assert.Equal(compilerError.Subject, bindingError.Subject);
            Assert.Equal(compilerError.RelatedSubject, bindingError.RelatedSubject);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(compilerError.CompilationIssues, bindingError.CompilationIssues, "Binding.Issues"));
            if (!bank)
            {
                List<CompositionIssue> issues = [];
                _ = RuntimeReferenceMappingAdmission.ValidateRuntimeReferenceReplaceBindings(selection.Plan.Initial.Input!,
                    selection.Plan.UserMappings[0].Input, CompositionAddressSpaceIds.OutputImage,
                    new V2RuntimeReferenceReplaceCompileRequest([], [], request.FirmwareVersionEdit), issues);
                V2CompositionPlanCompileResult expected = V2CompositionPlanCompileResult.Failed(issues);
                Assert.Equal(IcFileErrorCode.InvalidCompilation, bindingError.Code);
                Assert.Equal(expected.Issues[0].Code, bindingError.Subject);
                Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, compilerError.CompilationIssues, "Compiler.V2.Issues"));
                Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, bindingError.CompilationIssues, "Binding.V2.Issues"));
            }
        }

        /// <summary>A matching bank pin preserves complete V2 results; mismatched pins and illegal requests remain refused.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task BankHostMatchesV2WithMatchingPinAndRetainsRefusals(bool mismatch)
        {
            (CapabilityRouteIdentity identity, IcRuleSelection _) = Comparison.BankProofSelection("NT51919", "2-8-ic");
            IcBuiltInFirmwareSource source = Comparison.RuntimePinnedSource(identity, mismatch ? new string('0', 64) :
                Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
            IcRuleCatalog catalog = source.Catalog.Require();
            IcPublishedRoute row = catalog.PublishedRoutes.First(row => row.RouteId == identity.RouteId);
            IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.SelectPublished(catalog, row, declaration, [])).Value;
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
                Comparison.PrepareCanonicalBankComparison(catalog, identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            BuiltInFirmwareSourceResult<CompiledComposition> result = source.Compilation.CompileBankReplace(identity, declaration, request);
            if (mismatch)
            {
                BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(result).Refusal;
                Assert.Equal(CapabilityCatalogIssueCodes.SourceInvalid, refusal.Fact);
                Assert.Null(refusal.PlanBindingRefusal);
                return;
            }
            CompiledComposition actual = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Available>(result).Value;
            await AssertReleasedBankCompilationAsync(identity, prepared, request, actual);
            _ = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(IcRuleCompiler.Compile(catalog, selection, request));
            IcBankReplaceCompileRequest[] excluded =
            [
                request with { Topology = new TopologySelection(request.Topology.ChipCount + 1, "cascade", TopologySelectionSource.Requested, "ic-count") },
                request with { Banks = [request.Banks[0]] },
            ];
            foreach (IcBankReplaceCompileRequest candidate in excluded)
            {
                IcFileError compilerError = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(IcRuleCompiler.Compile(catalog, selection, candidate)).Error;
                Assert.Equal(compilerError, Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(
                    IcPublishedPlanBinding.Admit(row, declaration, catalog, source.Capture.Capture!.Identity,
                        source.ReadRuntimeAuthority(identity).Require(), candidate)).Error);
            }
        }

        /// <summary>Compilation validates the semantic tree digest independently of source identity equality.</summary>
        [Fact]
        public void RuntimeTreeBindingMustMatchTheCompiledTree()
        {
            CapabilityRouteIdentity identity = new("NT51919", ExperienceIds.AbMerge, "selector-free", "nt51919-ab-merge-512k");
            CanonicalCapabilityCompilationContract baseline = Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CompilationContract;
            CanonicalCompiledRoute product = Comparison.Products.DynamicSource.Compilation
                .CompileMapBoundPublication(identity, null, [], null, null, null, declarationOnly: true).Require();
            IcTreeSourceIdentity tree = product.Composition.V2Details.Provenance.IcIdentity!.Tree;
            CanonicalCapabilityCompilationContract right = baseline.WithRuntimeSourceTree(tree);
            right.ValidateCompilation(identity, product.Composition, product.MetadataPlan, null);
            CanonicalCapabilityCompilationContract wrong = baseline.WithRuntimeSourceTree(
                new IcTreeSourceIdentity(new string('0', 64), tree.FileCount, tree.SchemaVersion)) with
            { IcSourceTree = tree };
            ArgumentException refusal = Assert.Throws<ArgumentException>(() =>
                wrong.ValidateCompilation(identity, product.Composition, product.MetadataPlan, null));
            Assert.Contains("Compiled semantic bindings", refusal.Message, StringComparison.Ordinal);
        }

        /// <summary>A policy row from another route cannot issue verified definition authority.</summary>
        [Fact]
        public void DefinitionPinRefusesAnotherPolicyRoute()
        {
            CapabilityRouteIdentity identity = Comparison.PinnedReferenceIdentity();
            CanonicalDynamicRoute publication = Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require();
            CanonicalCapabilityPolicyRoute other = Comparison.Products.Policy.Routes.First(row => row.Identity != identity);
            _ = Assert.Throws<InvalidDataException>(() => publication.VerifyDefinitionPin(other));
        }
    }
}
