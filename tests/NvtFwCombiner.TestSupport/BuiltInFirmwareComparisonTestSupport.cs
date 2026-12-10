// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Infrastructure.ExternalTools;

namespace NvtFwCombiner.TestSupport;

// Linked into Bootstrap and UI smoke tests: the shared support assembly has no Bootstrap dependency.
internal static partial class BuiltInFirmwareComparisonTestSupport
{
    internal static async Task<CompositionHostServices> CreateHostAsync(
        bool useIc, CanonicalCapabilityPolicySnapshot v2Policy, CancellationToken cancellationToken)
    {
        ExternalProcessorEnvironmentLoader environment = new(RepositoryPaths.FromRepositoryRoot("external-tools"));
        string state = IsolatedLocalState.CreateDirectory("ctrlram-host");
        CompositionHostServices host;
        if (useIc)
        {
            // The real factory and unchanged policy select IC; no diagnostic IC pin is supplied.
            host = CompositionHostServices.Create(environment, state);
        }
        else
        {
            V2BuiltInFirmwareSource source = new();
            CanonicalCapabilityPolicySnapshot policy = RebindV2Policy(v2Policy, source);
            // V2 predates the Normal AB TPFW intermediate; its side borrows only the IC rule's TPFW naming.
            host = CompositionHostServices.Create(environment, () => policy, state,
                builtInFirmwareSource: new V2ComparisonFirmwareSource(source));
        }
        CapabilityCatalogReloadResult reload = host.Catalog.Reload(cancellationToken);
        Assert.True(reload.Succeeded, string.Join("; ", reload.Issues.Select(static issue => $"{issue.Code}: {issue.Message}")));
        Assert.True((await host.ExternalEnvironmentLoader.LoadToCompletionAsync(null, cancellationToken)).Succeeded);
        return host;
    }
}
