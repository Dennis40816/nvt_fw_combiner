// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>One census owner checks available products and complete typed refusals for both entry policies.</summary>
public sealed partial class IcRuntimeSourceTests
{
    internal static ImmutableArray<BuiltInFirmwareSourceRefusal> ObserveRefusals(
        IcBuiltInFirmwareSource source, CanonicalCapabilityPolicySnapshot policy,
        Func<CapabilityRouteIdentity, bool>? dynamicEntry = null)
    {
        BuiltInFirmwareCatalogBindings v2 = new V2BuiltInFirmwareSource().CreateCatalogBindings().Require();
        Func<CapabilityRouteIdentity, CanonicalDynamicRoute> resolveV2Dynamic = v2.CreateDynamicRouteResolver();
        dynamicEntry ??= v2.IsDynamicRoute;
        ImmutableArray<BuiltInFirmwareSourceRefusal>.Builder refusals = ImmutableArray.CreateBuilder<BuiltInFirmwareSourceRefusal>();
        foreach (CanonicalCapabilityPolicyRoute row in policy.Routes)
        {
            if (!dynamicEntry(row.Identity))
            {
                _ = v2.ResolveCompiledRoute(row.Identity);
                _ = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Available>(source.ReadCompiledRoute(row.Identity));
                continue;
            }
            if (v2.IsDynamicRoute(row.Identity))
            {
                _ = resolveV2Dynamic(row.Identity);
            }
            BuiltInFirmwareSourceResult<CanonicalDynamicRoute> result = source.ReadDynamicRoute(row.Identity);
            if (!v2.IsDynamicRoute(row.Identity))
            {
                BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused>(result).Refusal;
                Assert.Null(IcContractStructuralComparer.FirstDifference(ExpectedRefusal(row.Identity), refusal, "Refusal"));
                refusals.Add(refusal);
            }
            else
            {
                // Available is sealed; retain the exact accepted type and expose the refused route and fact.
                Assert.True(result is BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Available,
                    $"{row.Identity.RouteId} | {result}");
            }
        }
        return refusals.ToImmutable();
    }
}
