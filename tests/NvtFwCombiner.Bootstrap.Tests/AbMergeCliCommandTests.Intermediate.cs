// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>CLI parity for mandatory Dummy intermediate delivery.</summary>
public sealed partial class AbMergeCliCommandTests
{
    /// <summary>Explicit CLI normal output overrides still produce the canonical, byte-identical Dummy intermediate.</summary>
    [Fact]
    public async Task CliNormalBuildIncludesTheSameIntermediateAsDummyBuildAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-cli-intermediate");
        string dp = workspace.Write("inputs/dp.bin", new byte[0x80000]);
        string tpA = workspace.Write("inputs/a.bin", CreateTp(0x80, 1));
        string tpB = workspace.Write("inputs/b.bin", CreateTp(0x81, 2));
        string reportPath = workspace.PathFor("report.json");
        string primary = workspace.PathFor("normal/custom.bin");
        string dummyPath = workspace.PathFor("dummy/only.bin");
        CliRunResult normal = await CliTestHarness.RunAsync([
            "ab-merge", "build", "--profile", "NT51929", "--dp-ab", dp, "--tp-a", tpA, "--tp-b", tpB,
            "--loose-files", "--output", primary, "--report", reportPath,
        ], TestContext.Current.CancellationToken);
        CliRunResult dummy = await CliTestHarness.RunAsync([
            "ab-merge", "build", "--profile", "NT51929", "--dp-mode", "dummy", "--acknowledge-non-tp-ff",
            "--tp-a", tpA, "--tp-b", tpB, "--output", dummyPath,
        ], TestContext.Current.CancellationToken);

        Assert.Equal(0, normal.ExitCode);
        Assert.Equal(0, dummy.ExitCode);
        using JsonDocument report = JsonDocument.Parse(await BootstrapTestHost.Services.LocalFiles.ReadTextAsync(
            reportPath, 16 * 1024 * 1024, TestContext.Current.CancellationToken));
        JsonElement artifact = Assert.Single(report.RootElement.GetProperty("BundleDelivery").GetProperty("Artifacts").EnumerateArray(),
            static candidate => candidate.GetProperty("Role").GetString() == "intermediate");
        string name = Assert.IsType<string>(artifact.GetProperty("DeliveredFileName").GetString());
        ReadOnlyMemory<byte> intermediate = await new FileArtifactReader([workspace.Root]).ReadAsync(workspace.PathFor("normal/" + name), TestContext.Current.CancellationToken);
        ReadOnlyMemory<byte> explicitDummy = await new FileArtifactReader([workspace.Root]).ReadAsync(dummyPath, TestContext.Current.CancellationToken);
        GoldenAssert.AssertEqualsGolden(explicitDummy.ToArray(), intermediate.ToArray());
        Assert.Equal(intermediate.Length, artifact.GetProperty("Size").GetInt32());
        Assert.Equal(2, Directory.EnumerateFiles(workspace.PathFor("normal")).Count());
        _ = Assert.Single(Directory.EnumerateFiles(workspace.PathFor("dummy")));
    }
}
