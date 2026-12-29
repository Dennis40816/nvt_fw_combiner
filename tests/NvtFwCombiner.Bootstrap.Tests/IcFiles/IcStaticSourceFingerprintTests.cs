// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Requires independent IC source identity for static publication.</summary>
public sealed partial class IcStaticSourceFingerprintTests
{
    /// <summary>A valid SHA-256 policy pin cannot replace the IC definition's actual fingerprint.</summary>
    [Fact]
    public void StaticPublicationRefusesWrongPolicyPin()
    {
        CapabilityRouteIdentity identity = new("NT51926", ExperienceIds.StandardMerge,
            "selector-free", "nt51926-standard-merge-256k");
        (IcBuiltInFirmwareSource source, string wrongPin) = SourceWithWrongPin(identity);
        CanonicalCompiledRoute publication = source.ReadCompiledRoute(identity).Require();
        V2CompiledCompositionDetails details = publication.Composition.V2Details;

        Assert.Equal(CapabilityDefinitionFingerprint.Compute(identity, details.ProfileId, details.ProfileVersion,
            details.Provenance.IcIdentity!.Receipt.UnitH3, [identity.MapVariant],
            CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId,
            details.InputContract.SelectionGroups.SelectMany(static group => group.MemberSlotIds)), publication.CapabilityFingerprint);
        Assert.NotEqual(wrongPin, publication.CapabilityFingerprint);

        CapabilityCatalogLoadResult loaded = CompositionHostServices.CreateCanonicalCapabilityCatalogSource(
            source, loadPolicy: null).Load(TestContext.Current.CancellationToken);

        Assert.False(loaded.Succeeded);
        CapabilityCatalogIssue issue = Assert.Single(loaded.Issues);
        Assert.Equal(CapabilityCatalogIssueCodes.SourceInvalid, issue.Code);
        Assert.Equal($"Capability definition fingerprint does not match route '{identity.RouteId}' " +
            $"(current {publication.CapabilityFingerprint}, policy {wrongPin}).", issue.Message);
    }

    private static (IcBuiltInFirmwareSource Source, string WrongPin) SourceWithWrongPin(CapabilityRouteIdentity identity)
    {
        IcBuiltInFirmwareSource installed = new(BuiltInIcTreeSource.Instance);
        CanonicalCapabilityPolicySnapshot policy = installed.Policy;
        CanonicalCapabilityPolicyRoute route = policy.Routes.First(candidate => candidate.Identity == identity);
        string wrongPin = new('0', 64);
        CanonicalCapabilityPolicySnapshot wrongPolicy = policy with
        {
            Routes = [route with { CapabilityFingerprint = wrongPin }],
        };
        return (new IcBuiltInFirmwareSource(BuiltInIcTreeSource.Instance,
            installed.Catalog.Require().PublishedRoutes.Select(static row => row.Publication), wrongPolicy), wrongPin);
    }
}
