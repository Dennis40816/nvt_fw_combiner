using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Characterizes the range text printed by Replace commands.</summary>
public sealed partial class ReplaceCliCommandTests
{
    /// <summary>Replace mutation output preserves hexadecimal bounds, length, address space and change count.</summary>
    [Fact]
    public async Task CtrlRamReplacePreviewPrintsExactMutationRange()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        Nt51926SelectiveVnRegression fixture = LoadNt51926SelectiveVnRegression();
        string basePath = CanonicalGoldenTestData.ArtifactPath(fixture.BaseArtifact);
        string vnPath = CanonicalGoldenTestData.ArtifactPath(fixture.VnArtifact);

        CliRunResult result = await RunCliAsync([
            "ctrlram-replace",
            "preview",
            "--profile",
            "NT51926",
            "--ic-num",
            "cascade",
            "--base",
            basePath,
            "--ctrlram",
            $"replace-ctrlram-vn={vnPath}",
            "--report",
            workspace.PathFor("range-report.json"),
        ]);

        Assert.Equal(0, result.ExitCode);
        Assert.Empty(result.Error);
        Assert.Contains(
            $"  postbuild-cascade: output-image 0x0-0x3BFFF (len 0x3C000) changed=16{Environment.NewLine}",
            result.Output,
            StringComparison.Ordinal);
    }
}
