// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks definition-pinned IC runtime authority using isolated policy snapshots.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {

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

        /// <summary>The same pin gate also produces the declared Bank authority.</summary>
        [Fact]
        public void BankRuntimeAuthorityComesFromItsPinnedDefinition()
        {
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(static route => route.DynamicPublication is IcReferencePublication { Composite: not null });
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

    private static (IcPublishedRoute Row, IcRuleSelection Selection, IcRuleCompileRequest Request) PinnedReferenceRequest(
        IcBuiltInFirmwareSource source, CapabilityRouteIdentity identity)
    {
        IcRuleCatalog catalog = source.Catalog.Require();
        IcPublishedRoute row = catalog.PublishedRoutes.First(route => route.RouteId == identity.RouteId);
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.SelectPublished(catalog, row, declaration, [])).Value;
        IcStep step = Assert.Single(selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post),
            item => item.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(item.When, selection.Facts, item.Mark));
        IcExternalInvocation invocation = Assert.IsType<IcExternalInvocation>(catalog.Invocations[step.Run!]);
        int count = checked((int)IcRuleSelector.ParseInteger(selection.Facts["ic-count"]));
        NvtFwCombiner.Application.ExternalTools.LegacyCombinerPostbuildProfile profile = Assert.Single(
            BuiltInPostbuildProfileCatalog.GetProfiles(identity.IcId), profile => profile.ProcessorId == invocation.InvocationId);
        NvtFwCombiner.Application.ExternalTools.LegacyCombinerPostbuildPlanSelector selector = Assert.Single(
            profile.PlanSelectors, selector => selector.MatchesReportedChipCount(count));
        NvtFwCombiner.Application.ExternalTools.LegacyCombinerPostbuildCommandPlan command = profile.ResolvePlan(selector, count);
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

/// <summary>Retains current IC runtime source custody across compilation requests.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Retains current IC admission behavior through the shared fixture.</summary>
    public sealed partial class Group08
    {
        /// <summary>A definition mismatch cannot retry either admission path with a legal request.</summary>
        [Fact]
        public void RuntimeDefinitionMismatchNeverFallsBack()
        {
            CapabilityRouteIdentity identity = Comparison.PinnedReferenceIdentity();
            IcBuiltInFirmwareSource source = Comparison.RuntimePinnedSource(identity, new string('0', 64));
            (IcPublishedRoute row, IcRuleSelection _, IcRuleCompileRequest request) = PinnedReferenceRequest(source, identity);
            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(source.Compilation.CompileDynamicRequest(
                identity, row.Publication.Selections[0], request, new TopologySelection(1, "single", TopologySelectionSource.Requested, "ic-count"))).Refusal;
            Assert.Equal(CapabilityCatalogIssueCodes.SourceInvalid, refusal.Fact);
            Assert.Null(refusal.PlanBindingRefusal);
        }

        /// <summary>A verified authority cannot cross a tree or catalog boundary.</summary>
        [Theory]
        [InlineData(true, (int)IcFileErrorCode.InvalidCompilation, "capability.compilation.source-mismatch")]
        [InlineData(false, (int)IcFileErrorCode.DanglingReference, "profile.v2.selection.stale")]
        public void PinnedRuntimeAuthorityRetainsSourceRefusals(bool differentTree, int code, string subject)
        {
            CapabilityRouteIdentity identity = Comparison.PinnedReferenceIdentity();
            IcBuiltInFirmwareSource source = Comparison.RuntimePinnedSource(identity, Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
            (IcPublishedRoute row, IcRuleSelection _, IcRuleCompileRequest request) = PinnedReferenceRequest(source, identity);
            IcTreeSourceIdentity tree = source.Capture.Capture!.Identity;
            IcFileError error = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(
                IcPublishedPlanBinding.Admit(row, row.Publication.Selections[0], differentTree ? source.Catalog.Require() : Comparison.Products.Catalog,
                    differentTree ? new IcTreeSourceIdentity(new string('0', 64), tree.FileCount, tree.SchemaVersion) : tree,
                    source.ReadRuntimeAuthority(identity).Require(), request)).Error;
            Assert.Equal((IcFileErrorCode)code, error.Code);
            Assert.Equal(subject, error.Subject);
        }
    }
}
