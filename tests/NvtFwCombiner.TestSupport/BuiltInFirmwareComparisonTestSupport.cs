// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Infrastructure.ExternalTools;

namespace NvtFwCombiner.TestSupport;

// Linked into Bootstrap and UI smoke tests: the shared support assembly has no Bootstrap dependency.
internal static partial class BuiltInFirmwareComparisonTestSupport
{
    internal static async Task<CompositionHostServices> CreateHostAsync(
        CancellationToken cancellationToken)
    {
        ExternalProcessorEnvironmentLoader environment = new(RepositoryPaths.FromRepositoryRoot("external-tools"));
        string state = IsolatedLocalState.CreateDirectory("ctrlram-host");
        CompositionHostServices host = CompositionHostServices.Create(environment, state);
        CapabilityCatalogReloadResult reload = host.Catalog.Reload(cancellationToken);
        Assert.True(reload.Succeeded, string.Join("; ", reload.Issues.Select(static issue => $"{issue.Code}: {issue.Message}")));
        Assert.True((await host.ExternalEnvironmentLoader.LoadToCompletionAsync(null, cancellationToken)).Succeeded);
        return host;
    }
    internal static PinnedCapabilityDecision<TValue> Rebind<TValue>(
        PinnedCapabilityDecision<TValue> decision, string fingerprint) where TValue : struct, Enum
    {
        return new PinnedCapabilityDecision<TValue>(decision.DecisionId, decision.RouteId,
            fingerprint, decision.Value, decision.SourceReference);
    }
}
