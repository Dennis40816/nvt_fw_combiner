// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares the production IC host for Saved Rule persistence and retained-source refusals.</summary>
public sealed class SavedRuleSourceSwitchFixture : IAsyncLifetime
{
    /// <summary>Creates the production graph over its embedded IC source.</summary>
    public SavedRuleSourceSwitchFixture()
    {
        IcSource = CompositionHostServices.CreateBuiltInFirmwareSource();
        Production = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(
            RepositoryPaths.FromRepositoryRoot("external-tools")), null, IsolatedLocalState.CreateDirectory("switch-production"),
            builtInFirmwareSource: IcSource);
    }

    internal CompositionHostServices Ic => Production;
    internal CompositionHostServices Production { get; }
    internal IBuiltInFirmwareSource IcSource { get; }

    /// <summary>Loads the real processor environment for the successful IC preview.</summary>
    public async ValueTask InitializeAsync()
    {
        Assert.True((await Production.ExternalEnvironmentLoader.LoadToCompletionAsync(null, TestContext.Current.CancellationToken)).Succeeded);
    }

    /// <summary>Process-owned isolated local state is cleaned by the existing test support.</summary>
    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }
}
