using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.GoldenRegression.Tests;

/// <summary>Golden output tests must run with the build's real accepted admission source.</summary>
[Collection(nameof(GoldenHostCatalogReloadSerialGroup))]
public sealed class PrebuiltProfileCatalogAdmissionTests
{
    /// <summary>Golden runs require the actual host's IC admission without a rejection or fallback.</summary>
    [Fact]
    public async Task GoldenHostUsesEmbeddedIcAdmission()
    {
        CapabilityCatalogReloadResult? terminal = null;
        await foreach (CanonicalCapabilityCatalogLoadUpdate update in GoldenTestHost.Services.CanonicalCatalogLoader.LoadAsync(TestContext.Current.CancellationToken))
        {
            terminal = update.Result ?? terminal;
        }
        Assert.True(terminal?.Succeeded);
        Assert.Equal("embedded-ic", GoldenTestHost.Services.FirmwareAdmissionStatus.Current?.SourceToken);
        Assert.Null(GoldenTestHost.Services.FirmwareAdmissionStatus.Current?.RejectionCode);
    }
}
