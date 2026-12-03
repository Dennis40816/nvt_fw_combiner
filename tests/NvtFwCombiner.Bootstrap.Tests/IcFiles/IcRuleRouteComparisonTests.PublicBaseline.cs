// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Builds comparison baselines exclusively through the public V2 source.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    internal static CanonicalCapabilityPolicySnapshot RebindV2Policy(
        CanonicalCapabilityPolicySnapshot policy, V2BuiltInFirmwareSource source)
    {
        BuiltInFirmwareCatalogBindings bindings = source.CreateCatalogBindings().Require();
        Func<CapabilityRouteIdentity, CanonicalDynamicRoute> resolveDynamic = bindings.CreateDynamicRouteResolver();
        return policy with
        {
            Routes = [.. policy.Routes.Select(row =>
            {
                string fingerprint = bindings.IsDynamicRoute(row.Identity)
                    ? resolveDynamic(row.Identity).CapabilityFingerprint : bindings.ResolveCompiledRoute(row.Identity).CapabilityFingerprint;
                return row with
                {
                    CapabilityFingerprint = fingerprint,
                    Authoring = CanonicalCapabilityCatalogMigrationTests.Rebind(row.Authoring, fingerprint),
                    Publication = CanonicalCapabilityCatalogMigrationTests.Rebind(row.Publication, fingerprint),
                    Evidence = CanonicalCapabilityCatalogMigrationTests.Rebind(row.Evidence, fingerprint),
                };
            })],
        };
    }

    private void AssertPublicBankComparison(CapabilityRouteIdentity identity, IcBuiltInFirmwareSource source,
        FirmwareArtifactPayload reference, V2RuntimeReferenceBankReplaceRequest[] requests)
    {
        BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> expectedRoute = new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, reference);
        BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> actualRoute = source.ReadAbCtrlRamRoute(identity, reference);
        output.WriteLine($"Public V2 inspection {identity.RouteId}: {IcStaticRoutePublicationTests.RefusalDescription(expectedRoute)}");
        output.WriteLine($"Public IC inspection {identity.RouteId}: {IcStaticRoutePublicationTests.RefusalDescription(actualRoute)}");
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
        output.WriteLine($"Public V2 compilation {identity.RouteId}: {IcStaticRoutePublicationTests.RefusalDescription(expectedCompilation)}");
        output.WriteLine($"Public IC compilation {identity.RouteId}: {IcStaticRoutePublicationTests.RefusalDescription(actualCompilation)}");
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
