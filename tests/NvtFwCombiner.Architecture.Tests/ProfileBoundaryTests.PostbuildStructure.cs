namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class ProfileBoundaryTests
{
    /// <summary>Verifies Postbuild command facts live in one hash-pinned data catalog, not static C# rows.</summary>
    [Fact]
    public void PostbuildProfileRowsStayDataOwned()
    {
        string catalog = ReadPostbuildCatalog();
        string loader = ReadText("src/NvtFwCombiner.Infrastructure/ExternalTools/BuiltInPostbuildProfileCatalog.cs");
        string pinnedJsonLoader = ReadText("src/NvtFwCombiner.Infrastructure/PinnedJsonCatalogLoader.cs");

        Assert.Contains("\"schemaVersion\": \"2.3\"", catalog, StringComparison.Ordinal);
        Assert.Contains("\"diffDlmPolicies\":", catalog, StringComparison.Ordinal);
        Assert.Equal(13, catalog.Split("\"effectiveCommonFwVersion\":", StringSplitOptions.None).Length - 1);
        Assert.Equal(13, catalog.Split("\"planSelectors\":", StringSplitOptions.None).Length - 1);
        Assert.DoesNotContain("\"branchRules\":", catalog, StringComparison.Ordinal);
        Assert.Equal(13, catalog.Split("\"processorId\":", StringSplitOptions.None).Length - 1);
        Assert.Contains("NT51917", catalog, StringComparison.Ordinal);
        Assert.Contains("NT51951", catalog, StringComparison.Ordinal);
        Assert.Contains("envelope.SourceContentHash", ReadText(
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwarePublication.Bank.cs"), StringComparison.Ordinal);
        Assert.Contains("PinnedJsonCatalogLoader.Load", loader, StringComparison.Ordinal);
        Assert.Contains(
            "UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow",
            pinnedJsonLoader,
            StringComparison.Ordinal);
        AssertNoProductionText("LegacyCombinerPostbuildCatalog");
    }

    /// <summary>Locks every Dynamic DiffDLM summary to active-prefix scatter and immutable inactive records.</summary>
    [Fact]
    public void DynamicDiffDlmSummariesPreserveInactiveRecords()
    {
        string[] summaries =
        [
            NormalizeWhitespace(ReadText(
                "docs/architecture/integrity-processing-matrix.md")),
            NormalizeWhitespace(ReadText(
                "docs/architecture/ctrlram-postbuild-command-matrix.md")),
        ];

        foreach (string summary in summaries)
        {
            Assert.Contains(
                "scatters only the declared `N - 1` active DLM prefixes",
                summary,
                StringComparison.Ordinal);
            Assert.Contains(
                "AE suffix after the active prefix does not enter the read set or write set",
                summary,
                StringComparison.Ordinal);
            Assert.Contains(
                "Every active Diff NF tail and every inactive target record remains byte-identical",
                summary,
                StringComparison.Ordinal);
        }

        static string NormalizeWhitespace(string text)
        {
            return string.Join(
                ' ',
                text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }
    }

    /// <summary>Only the host imports a complete image; the protocol adapter preserves selective short-tail normalization.</summary>
    [Fact]
    public void LegacyPostbuildPipelineReadsTheCompleteFirmwareOnlyAtFinalImport()
    {
        string host = ReadText("src/NvtFwCombiner.Infrastructure/ExternalTools/StagedExternalProcessorHost.cs");
        string processor = ReadText("src/NvtFwCombiner.Infrastructure/ExternalTools/LegacyCombinerProcessorAdapter.Postbuild.cs");
        string staging = ReadText("src/NvtFwCombiner.Infrastructure/ExternalTools/LegacyCombinerProcessorAdapter.PostbuildStaging.cs");

        Assert.Equal(1, CountOccurrences(host, "File.ReadAllBytesAsync(session.OutputPath"));
        Assert.DoesNotContain("File.ReadAllBytes", processor, StringComparison.Ordinal);
        Assert.DoesNotContain("File.ReadAllBytes", staging, StringComparison.Ordinal);
        Assert.Contains("if (!command.RetainShortOutputTail)", staging, StringComparison.Ordinal);
        Assert.Contains("expectedLength - minimumLength", staging, StringComparison.Ordinal);
        Assert.Contains("ReadExactlyAsync(tailBytes", staging, StringComparison.Ordinal);
        Assert.Contains("FileMode.Append", staging, StringComparison.Ordinal);
    }

    /// <summary>Locks bounded discovery, publication, and leases to one Infrastructure lifecycle owner.</summary>
    [Fact]
    public void ExternalProcessorDiscoveryUsesOneExplicitProcessLifetime()
    {
        string loader = ReadText(
            "src/NvtFwCombiner.Infrastructure/ExternalTools/ExternalProcessorEnvironmentLoader.cs");
        string host = ReadText("src/NvtFwCombiner.Bootstrap/CompositionHostServices.cs") +
            ReadText("src/NvtFwCombiner.Bootstrap/CompositionHostServices.FirmwareSource.cs") +
            ReadText("src/NvtFwCombiner.Bootstrap/CompositionHostServices.Toolchain.cs");
        string cli = ReadText("src/NvtFwCombiner.Cli/CliApplication.cs");
        string ctrlRam = ReadText(
            "src/NvtFwCombiner.Application/Composition/CompositionExecutionExperience.cs");

        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src/NvtFwCombiner.Bootstrap/ExternalProcessorFactory.cs")));
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src/NvtFwCombiner.Bootstrap/RuntimeDependencyReadinessLeaseProvider.cs")));
        Assert.Equal(1, CountOccurrences(host, "new ExternalProcessorEnvironmentLoader(session)"));
        Assert.Contains("Channel.CreateBounded<ExternalProcessorEnvironmentLoadUpdate>", loader,
            StringComparison.Ordinal);
        Assert.Contains("MaximumDepth = 16", loader, StringComparison.Ordinal);
        Assert.Contains("MaximumVisitedEntries = 4_096", loader, StringComparison.Ordinal);
        Assert.Contains("MaximumManifestCount = 256", loader, StringComparison.Ordinal);
        Assert.Contains("MaximumManifestBytes = 1_048_576", loader, StringComparison.Ordinal);
        Assert.Contains("MaximumCumulativeManifestBytes = 16_777_216", loader,
            StringComparison.Ordinal);
        Assert.Contains("ExternalProcessorEnvironmentLease AcquireCurrent()", loader,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Process.Start", loader, StringComparison.Ordinal);
        Assert.DoesNotContain("RefreshCtrlRamRuntimeDependencies", ctrlRam, StringComparison.Ordinal);
        Assert.Contains("_acquireExternalProcessor()", ctrlRam, StringComparison.Ordinal);
        Assert.Contains("_externalProcessorGenerationIsCurrent", ctrlRam, StringComparison.Ordinal);
        int version = cli.IndexOf("if (args is [\"--version\"]", StringComparison.Ordinal);
        int help = cli.IndexOf("if (args.Length == 0", StringComparison.Ordinal);
        int load = cli.IndexOf("ExternalEnvironmentLoader.LoadToCompletionAsync", StringComparison.Ordinal);
        Assert.True(version >= 0 && help > version && load > help);
    }
}
