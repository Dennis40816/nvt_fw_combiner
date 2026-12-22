using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.Tests.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.FlashMaps;

/// <summary>Checks the version slots projected from the embedded IC tree.</summary>
public sealed class BuiltInTpFlashMapCatalogVersionLoaderTests
{
    /// <summary>Removing the second boundary would give both maps the minimum version.</summary>
    [Fact]
    public void DuplicateEffectiveVersionRejectsProjection()
    {
        IcBuiltInFirmwareSource source = IcTreeResourceFixture.Changed(
            "    version-binding: \"nt51925-ctrlram-replace-fw200-runtime-cascade@nt51925-ctrlram-fw200-cascade-full-flash-256k\"\n",
            string.Empty, "ic/nt51925.yaml");

        IcFileResult<BuiltInTpFlashMapCatalog.Catalog> result = BuiltInTpFlashMapCatalog.Project(source);
        Assert.Equal(IcFileErrorCode.DuplicateId, (result as IcFileResult<BuiltInTpFlashMapCatalog.Catalog>.Failure)?.Error.Code);
    }
}
