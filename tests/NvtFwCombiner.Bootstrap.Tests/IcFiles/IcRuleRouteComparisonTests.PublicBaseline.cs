// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Builds comparison baselines exclusively through the public V2 source.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    internal static CanonicalCapabilityPolicySnapshot RebindV2Policy(
        CanonicalCapabilityPolicySnapshot policy, V2BuiltInFirmwareSource source)
    {
        return CanonicalCapabilityCatalogMigrationTests.RebindV2Policy(policy, source);
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>Rebinding preserves checked-in admission, ordering, decisions and source identity.</summary>
        [Fact]
        public void V2PolicyRebindingChangesOnlyRouteAndDecisionFingerprints()
        {
            CanonicalCapabilityPolicySnapshot policy = BuiltInCanonicalCapabilityPolicy.Load();
            CanonicalCapabilityPolicySnapshot rebound = RebindV2Policy(policy, new V2BuiltInFirmwareSource());
            Assert.Equal(policy with { Routes = rebound.Routes }, rebound);
            Assert.Equal(policy.Routes.Count, rebound.Routes.Count);
            Assert.Empty(RebindV2Policy(policy with { Routes = [] }, new V2BuiltInFirmwareSource()).Routes);
            Assert.All(policy.Routes.Zip(rebound.Routes), pair =>
            {
                (CanonicalCapabilityPolicyRoute expected, CanonicalCapabilityPolicyRoute actual) = pair;
                Assert.Equal(actual.CapabilityFingerprint, actual.Authoring.CapabilityFingerprint);
                Assert.Equal(actual.CapabilityFingerprint, actual.Publication.CapabilityFingerprint);
                Assert.Equal(actual.CapabilityFingerprint, actual.Evidence.CapabilityFingerprint);
                Assert.Equal(expected, actual with
                {
                    CapabilityFingerprint = expected.CapabilityFingerprint,
                    Authoring = CanonicalCapabilityCatalogMigrationTests.Rebind(actual.Authoring, expected.Authoring.CapabilityFingerprint),
                    Publication = CanonicalCapabilityCatalogMigrationTests.Rebind(actual.Publication, expected.Publication.CapabilityFingerprint),
                    Evidence = CanonicalCapabilityCatalogMigrationTests.Rebind(actual.Evidence, expected.Evidence.CapabilityFingerprint),
                });
            });
        }
    }

    private void AssertPublicBankComparison(CapabilityRouteIdentity identity, IcBuiltInFirmwareSource source,
        FirmwareArtifactPayload reference, V2RuntimeReferenceBankReplaceRequest[] requests)
    {
        BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> expectedRoute = new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, reference);
        BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> actualRoute = source.ReadAbCtrlRamRoute(identity, reference);
        if (expectedRoute is BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused routeRefused)
        {
            output.WriteLine($"Public V2 inspection refused {identity.RouteId}: {routeRefused.Refusal}");
            AssertAbInspectionRefusal(routeRefused.Refusal,
                Assert.IsType<BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused>(actualRoute).Refusal);
            return;
        }

        BuiltInAbCtrlRamRoute expected = expectedRoute.Require();
        BuiltInAbCtrlRamRoute actual = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Available>(actualRoute).Value;
        Assert.Equal(expected.NativeCount, actual.NativeCount);
        Assert.Equal(expected.LocalBankRange, actual.LocalBankRange);
        Assert.Empty(CompositionDifferences(expected.Layout, actual.Layout));
        BuiltInFirmwareSourceResult<CompiledComposition> expectedCompilation = expected.Compile(requests);
        BuiltInFirmwareSourceResult<CompiledComposition> actualCompilation = actual.Compile(requests);
        if (expectedCompilation is BuiltInFirmwareSourceResult<CompiledComposition>.Refused compilationRefused)
        {
            output.WriteLine($"Public V2 compilation refused {identity.RouteId}: {compilationRefused.Refusal}");
            AssertAbInspectionRefusal(compilationRefused.Refusal,
                Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(actualCompilation).Refusal);
            return;
        }

        CompiledComposition compiled = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Available>(actualCompilation).Value;
        Assert.Empty(CompositionDifferences(expectedCompilation.Require(), compiled));
    }
}
