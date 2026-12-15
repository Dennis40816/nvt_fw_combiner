using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Loads every built-in bundle migrated to canonical source-view coverage.</summary>
public sealed class CanonicalSourceProjectionBuiltInBundleTests
{
    /// <summary>Each source bundle must satisfy its exact manifest, schema, and projection contract.</summary>
    [Theory]
    [InlineData("nt51923-standard-merge", "4d1b570c9488c2df2e7124bbb48dde7da39669aa2ea68ad3d9e8349039a2d703")]
    [InlineData("nt51927-standard-merge", "e82c360843bc6d6d8cc154e22d680c2145fb086999043e884836ad8bf9b9c656")]
    [InlineData("nt51928-standard-merge", "e7f4fa034e59cefa80f438e8633862cd7975687d9ae4b07fd48555c6150dc386")]
    [InlineData("nt51929-standard-merge", "10428e02b26e3b11492abc36e4cd56fa84576eff5f2f02e9738f3c2638cd4eb5")]
    [InlineData("nt51919-nt51929-nt51932-ab-merge", "69b6086976d6fe01b2320df4e41199734f72335578d36934d9bacf10387b59e1")]
    [InlineData("nt51950-ab-merge", "72379edfe3f215fd9051984e330c339769c81a1df26fabddc27754bf8df5bc11")]
    [InlineData("nt51950-nt51951-standard-merge", "a7e32c2cf73f78d3a5e02fe20a50001582a40508db8febb70f313bfd9dba603a")]
    public void MigratedBundleLoadsFromItsManifestPinnedSources(
        string bundleDirectory,
        string bundleContentHash)
    {
        using var workspace = TempWorkspace.Create(
            $"nfc-canonical-source-projection-{bundleDirectory}");

        _ = BuiltInProfileMaterializationTestSupport.LoadSourceCandidateCatalog(
            workspace,
            bundleDirectory,
            bundleContentHash);
    }
}
