using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;

namespace NvtFwCombiner.TestSupport;

/// <summary>Supplies the Application catalog and compiler ports from one embedded IC tree.</summary>
public static class BuiltInCapabilityTestSource
{
    /// <summary>Shares the same immutable declaration capture across both ports.</summary>
    public static (BuiltInFirmwareCatalogBindings Catalog, ICanonicalDynamicCompilationAdapter Compiler) Create()
    {
        var source = new IcBuiltInFirmwareSource(BuiltInIcTreeSource.Instance);
        return (source.CreateCatalogBindings().Require(), source.CreateDynamicCompiler().Require());
    }
}
