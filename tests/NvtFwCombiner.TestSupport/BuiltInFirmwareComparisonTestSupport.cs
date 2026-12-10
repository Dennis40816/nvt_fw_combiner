// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Infrastructure.ExternalTools;

namespace NvtFwCombiner.TestSupport;

// Linked into Bootstrap and UI smoke tests: the shared support assembly has no Bootstrap dependency.
internal static partial class BuiltInFirmwareComparisonTestSupport
{
    /// <summary>A real IC or V2 host whose catalog has loaded and whose external tools are ready.</summary>
    /// <param name="useIc">True selects the production IC source; false selects V2 with the rebound policy.</param>
    /// <param name="v2Policy">Frozen V2 policy that the V2 host rebinds to its own source.</param>
    /// <param name="cancellationToken">Cancels the catalog reload and the external tool load.</param>
    /// <param name="syntheticAbFormat">
    /// Wraps either source with <see cref="SyntheticAbFormatFirmwareSource"/> so both hosts offer the same
    /// test-only configurable format; every other source fact stays the real one.
    /// </param>
    /// <param name="configurationPath">Saved format file; null keeps the host's default path under local state.</param>
    internal static async Task<CompositionHostServices> CreateHostAsync(
        bool useIc, CanonicalCapabilityPolicySnapshot v2Policy, CancellationToken cancellationToken,
        bool syntheticAbFormat = false, string? configurationPath = null)
    {
        ExternalProcessorEnvironmentLoader environment = new(RepositoryPaths.FromRepositoryRoot("external-tools"));
        string state = IsolatedLocalState.CreateDirectory("ctrlram-host");
        CompositionHostServices host;
        if (useIc)
        {
            // The real factory and unchanged policy select IC; no diagnostic IC pin is supplied.
            host = syntheticAbFormat
                ? SyntheticAbFormatFirmwareSource.CreateHost(configurationPath, environment, state)
                : CompositionHostServices.Create(environment, loadPolicy: null, state, configurationPath: configurationPath);
        }
        else
        {
            V2BuiltInFirmwareSource source = new();
            CanonicalCapabilityPolicySnapshot policy = RebindV2Policy(v2Policy, source);
            host = CompositionHostServices.Create(environment, () => policy, state, configurationPath: configurationPath,
                builtInFirmwareSource: syntheticAbFormat ? new SyntheticAbFormatFirmwareSource(source) : source);
        }
        CapabilityCatalogReloadResult reload = host.Catalog.Reload(cancellationToken);
        Assert.True(reload.Succeeded, string.Join("; ", reload.Issues.Select(static issue => $"{issue.Code}: {issue.Message}")));
        Assert.True((await host.ExternalEnvironmentLoader.LoadToCompletionAsync(null, cancellationToken)).Succeeded);
        return host;
    }
}
