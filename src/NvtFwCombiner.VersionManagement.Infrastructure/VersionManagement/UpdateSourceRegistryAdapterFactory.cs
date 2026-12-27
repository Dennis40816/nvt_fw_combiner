using Nvt.Core.Launcher.Integration;
using static NvtFwCombiner.Infrastructure.VersionManagement.UpdateSourceRegistryDocumentParser;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Selects the one strict transport for an injected Registry locator.</summary>
internal static class UpdateSourceRegistryAdapterFactory
{
    internal static IUpdateSourceRegistry Create(string? locator)
    {
        return Uri.TryCreate(locator, UriKind.Absolute, out Uri? uri) && !uri.IsFile
            ? UpdateSources.HttpsRegistry(locator, MaximumRegistryBytes, Decode)
            : UpdateSources.FileRegistry(locator, MaximumRegistryBytes, Decode);
    }
}
