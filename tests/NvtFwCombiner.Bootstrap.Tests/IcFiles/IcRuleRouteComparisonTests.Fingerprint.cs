// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains the IC source's contract identity and reviewed-policy refusal boundary.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>The IC contract determines its fingerprint while the catalog refuses a wrong reviewed pin.</summary>
        [Fact]
        public void IcDynamicPublicationComputesItsIdentityAndRefusesWrongPolicyPin()
        {
            CanonicalCapabilityPolicyRoute policy = Comparison.Products.Policy.Routes.First(static route =>
                route.Identity.WorkflowId == ExperienceIds.GeneralMerge);
            CapabilityRouteIdentity identity = policy.Identity;
            string wrongPin = new('0', 64);
            CanonicalCapabilityPolicySnapshot wrongPolicy = Comparison.Products.Policy with
            {
                Routes = [policy with { CapabilityFingerprint = wrongPin }],
            };
            IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance,
                Comparison.Products.Catalog.PublishedRoutes.Select(static route => route.Publication), wrongPolicy);
            CanonicalDynamicRoute publication = source.ReadDynamicRoute(identity).Require();
            CanonicalCapabilityCompilationContract contract = publication.CompilationContract;

            Assert.Equal(CapabilityDefinitionFingerprint.Compute(identity, contract.ProfileId, contract.ProfileVersion,
                contract.TrustedDefinitionSha256, contract.AllowedMapVariantIds, contract.CompilerSemanticId,
                contract.SemanticBindingIds), publication.CapabilityFingerprint);
            Assert.NotEqual(wrongPin, publication.CapabilityFingerprint);

            CapabilityCatalogLoadResult loaded = CompositionHostServices.CreateCanonicalCapabilityCatalogSource(
                source, loadPolicy: null).Load(TestContext.Current.CancellationToken);

            Assert.False(loaded.Succeeded);
            CapabilityCatalogIssue issue = Assert.Single(loaded.Issues);
            Assert.Equal(CapabilityCatalogIssueCodes.SourceInvalid, issue.Code);
            Assert.Equal($"Capability definition fingerprint does not match dynamic route '{identity.RouteId}' " +
                $"(current {publication.CapabilityFingerprint}, policy {wrongPin}).", issue.Message);
        }
    }
}
