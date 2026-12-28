namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class HostInfrastructureBoundaryTests
{
    /// <summary>The pinned JSON loader keeps only its two live hash modes.</summary>
    [Fact]
    public void InfrastructureConvergenceRemovesUnusedPinnedJsonOverload()
    {
        string loader = ReadText("src/NvtFwCombiner.Infrastructure/PinnedJsonCatalogLoader.cs");

        Assert.Contains("internal static T LoadExact<T>(", loader, StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(loader, "JsonTypeInfo<T> typeInfo"));
    }

    /// <summary>The staged host and script runner use the same directory custody and cleanup.</summary>
    [Fact]
    public void InfrastructureConvergenceSharesStagingCleanup()
    {
        string host = ReadExternalToolSources("StagedExternalProcessorHost*.cs");
        string scripts = ReadExternalToolSources("UserScriptRunner.cs");
        string adapters = ReadExternalToolSources("LegacyCombinerProcessorAdapter*.cs");
        string stagingFileSystem = ReadText("src/NvtFwCombiner.Infrastructure/ExternalTools/ExternalStagingDirectory.cs")
            .ReplaceLineEndings("\n");

        Assert.DoesNotContain("private static void TryDeleteDirectory", host + scripts + adapters, StringComparison.Ordinal);
        Assert.Contains("internal sealed partial class ExternalStagingDirectory : IDisposable", stagingFileSystem, StringComparison.Ordinal);
        Assert.Contains("using ExternalStagingDirectory? staging = ExternalStagingDirectory.TryAcquire(session.RunDirectory);", host, StringComparison.Ordinal);
        Assert.Contains("if (staging is null)", host, StringComparison.Ordinal);
        string[] processors = [host, scripts, adapters];
        foreach (string processor in processors)
        {
            Assert.DoesNotContain("ExternalStagingDirectory.TryDelete", processor, StringComparison.Ordinal);
            Assert.DoesNotContain("Directory.Delete", processor, StringComparison.Ordinal);
        }

        Assert.Contains("Interlocked.Exchange(ref _owner, null)", stagingFileSystem, StringComparison.Ordinal);
        Assert.Contains("Interlocked.Decrement(ref owner.References) != 0", stagingFileSystem, StringComparison.Ordinal);
        Assert.Contains("Directory.Delete(owner.Path, recursive: true);", stagingFileSystem, StringComparison.Ordinal);
        Assert.Contains("catch (IOException)\n        {\n        }", stagingFileSystem, StringComparison.Ordinal);
        Assert.Contains("catch (UnauthorizedAccessException)\n        {\n        }", stagingFileSystem, StringComparison.Ordinal);
    }

    /// <summary>Embedded JSON schemas share resource loading while retaining separate lazy authorities.</summary>
    [Fact]
    public void InfrastructureConvergenceSharesEmbeddedSchemaLoading()
    {
        string validator = ReadText(
            "src/NvtFwCombiner.Infrastructure/Bundles/ProfileBundleSchemaValidator.cs");
        string eventBufferStorage = ReadText(
            "src/NvtFwCombiner.Infrastructure/Configuration/EventBufferFormatConfigurationStorage.cs");

        Assert.Contains("internal static JsonSchema LoadEmbeddedSchema(", validator, StringComparison.Ordinal);
        Assert.DoesNotContain("private static JsonSchema LoadSchema()", eventBufferStorage, StringComparison.Ordinal);
        Assert.Contains("ProfileBundleSchemaValidator.LoadEmbeddedSchema(", eventBufferStorage, StringComparison.Ordinal);
    }

}
