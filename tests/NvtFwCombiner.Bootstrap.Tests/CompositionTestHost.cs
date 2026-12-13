using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

internal static class CompositionTestHost
{
    internal static async Task<CompositionHostServices> CreateLoadedHostAsync()
    {
        var host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        _ = await host.ExternalEnvironmentLoader.LoadToCompletionAsync(
            progress: null,
            TestContext.Current.CancellationToken);
        return host;
    }

    internal static async Task<CompositionHostServices> CreateFormatHostAsync(TempWorkspace workspace)
    {
        var host = CompositionHostServices.Create(
            new ExternalProcessorEnvironmentLoader(RepositoryPaths.FromRepositoryRoot("external-tools")),
            loadPolicy: null,
            localStateDirectory: IsolatedLocalState.CreateDirectory(),
            configurationPath: workspace.PathFor("format.json"));
        Assert.True((await host.ExternalEnvironmentLoader.LoadToCompletionAsync(
            null, TestContext.Current.CancellationToken)).Succeeded);
        IEventBufferFormatConfigurationSession configuration = await host.GetEventBufferFormatConfigurationAsync(
            TestContext.Current.CancellationToken);
        Assert.True((await configuration.SaveAsync(configuration.CreateDefaultsDraft(),
            TestContext.Current.CancellationToken)).Succeeded);
        return host;
    }
}
