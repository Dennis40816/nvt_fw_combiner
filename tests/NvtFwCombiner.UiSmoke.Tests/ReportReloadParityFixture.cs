// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Loads one V2 host and one production IC host for the report reload comparison cases.</summary>
public sealed class ReportReloadParityFixture
{
    internal Task<(CompositionHostServices V2, CompositionHostServices Ic)> Hosts { get; } = CreateHostsAsync();

    private static async Task<(CompositionHostServices V2, CompositionHostServices Ic)> CreateHostsAsync()
    {
        CanonicalCapabilityPolicySnapshot policy = BuiltInCanonicalCapabilityPolicy.Load();
        CompositionHostServices v2 = await BuiltInFirmwareComparisonTestSupport.CreateHostAsync(
            false, policy, TestContext.Current.CancellationToken);
        CompositionHostServices ic = await BuiltInFirmwareComparisonTestSupport.CreateHostAsync(
            true, policy, TestContext.Current.CancellationToken);
        return (v2, ic);
    }
}
