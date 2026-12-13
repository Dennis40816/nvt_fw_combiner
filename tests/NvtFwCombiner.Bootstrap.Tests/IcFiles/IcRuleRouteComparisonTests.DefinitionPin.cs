// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks definition-pinned IC runtime authority using isolated policy snapshots.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Only the 62 CtrlRAM definitions gain the complete capture tree binding.</summary>
        [Fact]
        public void RuntimeDefinitionFingerprintChangesAreLimitedToCtrlRam()
        {
            IcTreeSourceIdentity tree = Comparison.Products.DynamicSource.Capture.Capture!.Identity;
            string treeBinding = CanonicalCapabilityCompilationContract.RuntimeSourceTreeBinding(tree);
            CanonicalCapabilityPolicySnapshot currentPolicy = Comparison.Products.Policy;
            // Reconstruct the isolated pre-tree pin snapshot; the installed policy already includes the tree.
            CanonicalCapabilityPolicySnapshot originalPolicy = currentPolicy with
            {
                Routes = [.. currentPolicy.Routes.Select(row =>
                {
                    if (!CanonicalDynamicRouteInventory.IsDynamic(row.Identity))
                    {
                        return row;
                    }
                    CanonicalCapabilityCompilationContract contract = Comparison.Products.DynamicSource.ReadDynamicRoute(row.Identity).Require().CompilationContract;
                    string fingerprint = CapabilityDefinitionFingerprint.Compute(row.Identity,
                        contract.ProfileId, contract.ProfileVersion, contract.TrustedDefinitionSha256, contract.AllowedMapVariantIds,
                        contract.CompilerSemanticId, contract.SemanticBindingIds.Where(binding => binding != treeBinding));
                    return row with
                    {
                        CapabilityFingerprint = fingerprint,
                        Authoring = CanonicalCapabilityCatalogMigrationTests.Rebind(row.Authoring, fingerprint),
                        Publication = CanonicalCapabilityCatalogMigrationTests.Rebind(row.Publication, fingerprint),
                        Evidence = CanonicalCapabilityCatalogMigrationTests.Rebind(row.Evidence, fingerprint),
                    };
                })],
            };
            CanonicalCapabilityPolicyRoute[] changed = [.. currentPolicy.Routes.Where(row =>
                row.CapabilityFingerprint != originalPolicy.Routes.First(original => original.Identity == row.Identity).CapabilityFingerprint)];
            Assert.Equal(62, changed.Length);
            Assert.All(changed, static row => Assert.Equal(ExperienceIds.CtrlRamReplace, row.Identity.WorkflowId));
            Assert.All(originalPolicy.Routes.Where(row => CanonicalDynamicRouteInventory.IsDynamic(row.Identity)), row =>
            {
                CanonicalDynamicRoute publication = Comparison.Products.DynamicSource.ReadDynamicRoute(row.Identity).Require();
                CanonicalCapabilityCompilationContract contract = publication.CompilationContract;
                CanonicalCapabilityPolicyRoute current = currentPolicy.Routes.First(candidate => candidate.Identity == row.Identity);
                string[] originalBindings = [.. contract.SemanticBindingIds.Where(binding => binding != treeBinding)];
                CanonicalCapabilityCompilationContract original = new(contract.ProfileId, contract.ProfileVersion,
                    contract.TrustedDefinitionSha256, contract.AllowedMapVariantIds, contract.CompilerSemanticId,
                    originalBindings, contract.AllowsLogicalOutput, contract.DeclaredLogicalFamilyId);
                CanonicalCapabilityCompilationContract rebound = row.Identity.WorkflowId == ExperienceIds.CtrlRamReplace
                    ? original.WithRuntimeSourceTree(tree) : original;
                Assert.Equal(row.CapabilityFingerprint, CapabilityDefinitionFingerprint.Compute(row.Identity,
                    original.ProfileId, original.ProfileVersion, original.TrustedDefinitionSha256, original.AllowedMapVariantIds,
                    original.CompilerSemanticId, original.SemanticBindingIds));
                Assert.Equal(current.CapabilityFingerprint, CapabilityDefinitionFingerprint.Compute(row.Identity,
                    contract.ProfileId, contract.ProfileVersion, contract.TrustedDefinitionSha256, contract.AllowedMapVariantIds,
                    contract.CompilerSemanticId, rebound.SemanticBindingIds));
                Assert.Equal(current.CapabilityFingerprint, publication.CapabilityFingerprint);
                Assert.Empty(IcContractStructuralComparer.AllDifferences(rebound.SemanticBindingIds, contract.SemanticBindingIds, "SemanticBindingIds"));
                Assert.Empty(IcContractStructuralComparer.AllDifferences(row with
                {
                    CapabilityFingerprint = current.CapabilityFingerprint,
                    Authoring = CanonicalCapabilityCatalogMigrationTests.Rebind(row.Authoring, current.CapabilityFingerprint),
                    Publication = CanonicalCapabilityCatalogMigrationTests.Rebind(row.Publication, current.CapabilityFingerprint),
                    Evidence = CanonicalCapabilityCatalogMigrationTests.Rebind(row.Evidence, current.CapabilityFingerprint),
                }, current, "Policy"));
            });
        }

        /// <summary>Missing and mismatched definition pins refuse before a runtime authority can be returned.</summary>
        [Theory]
        [InlineData(true, "Dynamic.Publication.PolicyPin")]
        [InlineData(false, CapabilityCatalogIssueCodes.SourceInvalid)]
        public void RuntimeAuthorityRequiresTheDefinitionPin(bool missing, string expected)
        {
            CapabilityRouteIdentity identity = Comparison.PinnedReferenceIdentity();
            IcBuiltInFirmwareSource source = Comparison.RuntimePinnedSource(identity, missing ? null : new string('0', 64));
            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<IcRuntimePlanAuthority>.Refused>(
                source.ReadRuntimeAuthority(identity)).Refusal;
            Assert.Equal(expected, refusal.Fact);
            Assert.Equal(missing ? BuiltInFirmwareSourceRefusalKind.MissingFact : BuiltInFirmwareSourceRefusalKind.CompilationRejected, refusal.Kind);
            if (!missing)
            {
                string message = Assert.Single(refusal.CompilationIssues).Message;
                Assert.Contains("current " + source.ReadDynamicRoute(identity).Require().CapabilityFingerprint, message, StringComparison.Ordinal);
                Assert.Contains("policy " + new string('0', 64), message, StringComparison.Ordinal);
            }
        }

        /// <summary>A definition mismatch cannot retry either admission path with a legal request.</summary>
        [Fact]
        public void RuntimeDefinitionMismatchNeverFallsBack()
        {
            CapabilityRouteIdentity identity = Comparison.PinnedReferenceIdentity();
            IcBuiltInFirmwareSource source = Comparison.RuntimePinnedSource(identity, new string('0', 64));
            (IcPublishedRoute row, IcRuleSelection _, IcRuleCompileRequest request) = Comparison.PinnedReferenceRequest(source, identity);
            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(source.Compilation.CompileDynamicRequest(
                identity, row.Publication.Selections[0], request, new TopologySelection(1, "single", TopologySelectionSource.Requested, "ic-count"))).Refusal;
            Assert.Equal(CapabilityCatalogIssueCodes.SourceInvalid, refusal.Fact);
            Assert.Null(refusal.PlanBindingRefusal);
        }

        /// <summary>A runtime mapping differs from the example and still binds through the verified definition.</summary>
        [Fact]
        public void PinnedRuntimeReferenceAdmitsChangedMappingThroughTheHost()
        {
            CapabilityRouteIdentity identity = Comparison.PinnedReferenceIdentity();
            IcBuiltInFirmwareSource source = Comparison.RuntimePinnedSource(identity, Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
            (IcPublishedRoute row, IcRuleSelection selection, IcRuleCompileRequest request) = Comparison.PinnedReferenceRequest(source, identity);
            IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
            IcRuntimePlanAuthority authority = source.ReadRuntimeAuthority(identity).Require();
            (IcCompiledRulePlan plan, IcPublishedPlanBinding binding) = Assert.IsType<
                IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Success>(IcPublishedPlanBinding.Admit(
                    row, declaration, source.Catalog.Require(), source.Capture.Capture!.Identity, authority, request)).Value;
            Assert.Equal(IcPublishedPlanBindingKind.Runtime, binding.Kind);
            Assert.Equal(CompiledComposition.FingerprintRulePlan(plan.Plan), binding.PlanFingerprint);
            Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch, IcPublishedPlanBinding.Admit(row, declaration, plan.Plan).Refusal!.Kind);
            CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(Comparison.Products.FindCtrlRamDefinition(identity));
            FirmwareFamilyResolutionDefinition family = BuiltInV2BundleRegistry.All[definition.Route.BundleId]
                .GetFirmwareFamily(definition.Route.ProfileId, definition.Route.ProfileVersion);
            Assert.True(TryBuildReference(family, definition.Map, checked((int)request.Inputs[0].Length), selection.Facts,
                out byte[] bytes, out string blocker), blocker);
            CompiledComposition actual = source.Compilation.CompileDynamicRequest(identity, declaration, request,
                new TopologySelection(1, "single", TopologySelectionSource.Requested, "ic-count"),
                capturedArtifacts: [new FirmwareArtifactPayload("reference-base", bytes)]).Require();
            Assert.Empty(NeutralPlanComparison.Compare(plan.Plan, actual.Plan));
        }

        /// <summary>A verified authority cannot cross a tree or catalog boundary.</summary>
        [Theory]
        [InlineData(true, (int)IcFileErrorCode.InvalidCompilation, "capability.compilation.source-mismatch")]
        [InlineData(false, (int)IcFileErrorCode.DanglingReference, "profile.v2.selection.stale")]
        public void PinnedRuntimeAuthorityRetainsSourceRefusals(bool differentTree, int code, string subject)
        {
            CapabilityRouteIdentity identity = Comparison.PinnedReferenceIdentity();
            IcBuiltInFirmwareSource source = Comparison.RuntimePinnedSource(identity, Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
            (IcPublishedRoute row, IcRuleSelection _, IcRuleCompileRequest request) = Comparison.PinnedReferenceRequest(source, identity);
            IcTreeSourceIdentity tree = source.Capture.Capture!.Identity;
            IcFileError error = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(
                IcPublishedPlanBinding.Admit(row, row.Publication.Selections[0], differentTree ? source.Catalog.Require() : Comparison.Products.Catalog,
                    differentTree ? new IcTreeSourceIdentity(new string('0', 64), tree.FileCount, tree.SchemaVersion) : tree,
                    source.ReadRuntimeAuthority(identity).Require(), request)).Error;
            Assert.Equal((IcFileErrorCode)code, error.Code);
            Assert.Equal(subject, error.Subject);
        }

        /// <summary>The same pin gate also produces the declared Bank authority.</summary>
        [Fact]
        public void BankRuntimeAuthorityComesFromItsPinnedDefinition()
        {
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(static route => route.DynamicPublication?.CompositeProfileId is not null);
            CapabilityRouteIdentity identity = Comparison.Products.Policy.Routes.First(route => route.Identity.RouteId == row.RouteId).Identity;
            IcBuiltInFirmwareSource source = Comparison.RuntimePinnedSource(identity, Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
            Assert.Equal(IcRuntimePlanKind.Bank, source.ReadRuntimeAuthority(identity).Require().Kind);
        }
    }

    private CapabilityRouteIdentity PinnedReferenceIdentity()
    {
        return products.Policy.Routes.First(static row => row.Identity.IcId == "NT51926" &&
            row.Identity.WorkflowId == ExperienceIds.CtrlRamReplace && row.Identity.MapVariant == "nt51926-ctrlram-fw200-full-flash-256k" &&
            row.Identity.IcCountVariant == "1-ic").Identity;
    }

    private IcBuiltInFirmwareSource RuntimePinnedSource(CapabilityRouteIdentity identity, string? fingerprint)
    {
        CanonicalCapabilityPolicySnapshot policy = products.Policy with
        {
            Routes = [.. products.Policy.Routes.Where(row => fingerprint is not null || row.Identity != identity).Select(row =>
                row.Identity != identity || fingerprint is null ? row : row with
                {
                    CapabilityFingerprint = fingerprint,
                    Authoring = CanonicalCapabilityCatalogMigrationTests.Rebind(row.Authoring, fingerprint),
                    Publication = CanonicalCapabilityCatalogMigrationTests.Rebind(row.Publication, fingerprint),
                    Evidence = CanonicalCapabilityCatalogMigrationTests.Rebind(row.Evidence, fingerprint),
                })],
        };
        return new IcBuiltInFirmwareSource(BuiltInIcTreeSource.Instance,
            products.Catalog.PublishedRoutes.Select(static row => row.Publication), policy);
    }

    private (IcPublishedRoute Row, IcRuleSelection Selection, IcRuleCompileRequest Request) PinnedReferenceRequest(
        IcBuiltInFirmwareSource source, CapabilityRouteIdentity identity)
    {
        IcRuleCatalog catalog = source.Catalog.Require();
        IcPublishedRoute row = catalog.PublishedRoutes.First(route => route.RouteId == identity.RouteId);
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.SelectPublished(catalog, row, declaration, [])).Value;
        IcStep step = Assert.Single(selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post),
            item => item.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(item.When, selection.Facts, item.Mark));
        IcExternalInvocation invocation = Assert.IsType<IcExternalInvocation>(catalog.Invocations[step.Run!]);
        CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(products.FindCtrlRamDefinition(identity));
        NvtFwCombiner.Application.ExternalTools.LegacyCombinerPostbuildCommandPlan command = BuiltInPostbuildProfileCatalog.GetProfiles(identity.IcId)
            .First(profile => profile.ProcessorId == definition.Route.Key.PostbuildProcessorId).ResolvePlan(definition.Selector,
                checked((int)IcRuleSelector.ParseInteger(selection.Facts["ic-count"])));
        IcResolvedProcessor processor = IcRuleRouteComparisonFixture.ResolveDeclaredProcessor(invocation, step, command.ProtocolPlan);
        IcRegion region = selection.Layout.Regions[selection.Plan.UserMappings[0].AllowedRegions[0]];
        return (row, selection, new IcRuleCompileRequest(
            [new IcResolvedInput("reference-base", "reference-base", IcRuleSelector.ParseInteger(declaration.Facts["reference-base.length"])),
                new IcResolvedInput("ctrlram-source-1", "ctrlram-source", 3)],
            [new ExplicitMapping("pinned-runtime", 1, ExplicitMappingOperationKind.ReplaceRange, "ctrlram-source-1", new ByteRange(0, 3),
                CompositionAddressSpaceIds.OutputImage, new ByteRange(region.Range.Start, 3), OverlapPolicy.Reject, 1, "Runtime mapping")],
            ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(invocation.Id, processor)));
    }
}
