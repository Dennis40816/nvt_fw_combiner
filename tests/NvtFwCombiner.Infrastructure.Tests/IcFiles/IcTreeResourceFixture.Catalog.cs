using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

internal sealed partial class IcTreeResourceFixture
{
    internal static IcRuleCatalog Catalog(BuiltInIcTreeCapture capture)
    {
        IcFileResult<IcRuleCatalog>.Success loaded = Assert.IsType<IcFileResult<IcRuleCatalog>.Success>(
            IcFileTreeLoader.Load(capture.Sources));
        return loaded.Value;
    }
}
