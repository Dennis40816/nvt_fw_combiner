using System.Text.Json;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class BundleCliCommandTests
{
    /// <summary>Public automatic and explicit outputs retain renderer-specific naming evidence and identical full bytes.</summary>
    [Theory]
    [InlineData("standard-merge")]
    [InlineData("ctrlram-replace")]
    public async Task AutomaticAndExplicitOutputRetainDistinctNamingIdentity(string workflow)
    {
        using var workspace = TempWorkspace.Create("nfc-cli-naming-identity");
        byte[] expected = File.ReadAllBytes(BootstrapTestData.GoldenArtifactPath("51926", "expected-output", caseId: "nt51926-gen-flash"));
        string[] inputs;
        if (workflow == "standard-merge")
        {
            inputs = ["--dp", BootstrapTestData.GoldenArtifactPath("51926", "dp-input", caseId: "nt51926-gen-flash"),
                "--tp", BootstrapTestData.GoldenArtifactPath("51926", "tp-input", caseId: "nt51926-gen-flash")];
        }
        else
        {
            ReplaceCliCommandTests.Nt51926SelectiveVnRegression fixture = ReplaceCliCommandTests.LoadNt51926SelectiveVnRegression();
            inputs = ["--ic-num", "cascade", "--base", CanonicalGoldenTestData.ArtifactPath(fixture.BaseArtifact),
                "--ctrlram", $"replace-ctrlram-vn={CanonicalGoldenTestData.ArtifactPath(fixture.VnArtifact)}"];
            expected = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(fixture.ExpectedArtifact));
        }
        string automaticReportPath = workspace.PathFor("automatic-report.json");
        string explicitReportPath = workspace.PathFor("explicit-report.json");
        string explicitOutputPath = workspace.PathFor("explicit.bin");
        string? automaticOutputPath = null;
        try
        {
            CliRunResult automatic = await CliTestHarness.RunAsync(
                [workflow, "build", "--profile", "NT51926", .. inputs, "--report", automaticReportPath],
                TestContext.Current.CancellationToken);
            CliRunResult explicitResult = await CliTestHarness.RunAsync(
                [workflow, "build", "--profile", "NT51926", .. inputs, "--output", explicitOutputPath,
                    "--report", explicitReportPath], TestContext.Current.CancellationToken);
            Assert.True(automatic.ExitCode == 0, automatic.Error + Environment.NewLine + automatic.Output);
            Assert.True(explicitResult.ExitCode == 0, explicitResult.Error + Environment.NewLine + explicitResult.Output);
            using JsonDocument automaticReport = JsonDocument.Parse(await File.ReadAllTextAsync(
                automaticReportPath, TestContext.Current.CancellationToken));
            using JsonDocument explicitReport = JsonDocument.Parse(await File.ReadAllTextAsync(
                explicitReportPath, TestContext.Current.CancellationToken));
            string automaticFileName = automaticReport.RootElement.GetProperty("Output").GetProperty("FileName").GetString()!;
            Assert.Equal("explicit.bin", explicitReport.RootElement.GetProperty("Output").GetProperty("FileName").GetString());
            Assert.NotEqual("explicit.bin", automaticFileName);
            JsonElement automaticNaming = automaticReport.RootElement.GetProperty("OutputNaming");
            JsonElement explicitNaming = explicitReport.RootElement.GetProperty("OutputNaming");
            if (workflow == "standard-merge")
            {
                Assert.False(automaticNaming.GetProperty("IsExplicitOverride").GetBoolean());
                Assert.True(explicitNaming.GetProperty("IsExplicitOverride").GetBoolean());
                Assert.Equal("explicit.bin", explicitNaming.GetProperty("ActualFileName").GetString());
                Assert.Equal(automaticFileName, automaticNaming.GetProperty("AutomaticFileName").GetString());
                Assert.Equal(automaticFileName, automaticNaming.GetProperty("ActualFileName").GetString());
            }
            else
            {
                Assert.Equal(JsonValueKind.Null, automaticNaming.ValueKind);
                Assert.Equal(JsonValueKind.Null, explicitNaming.ValueKind);
            }
            automaticOutputPath = Path.GetFullPath(automaticFileName);
            string expectedSha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(expected));
            foreach (JsonElement output in new[]
            {
                automaticReport.RootElement.GetProperty("Output"), explicitReport.RootElement.GetProperty("Output"),
            })
            {
                Assert.Equal(expected.LongLength, output.GetProperty("Size").GetInt64());
                Assert.Equal(expectedSha256, output.GetProperty("Sha256").GetString());
            }
            GoldenAssert.AssertEqualsGolden(expected, await File.ReadAllBytesAsync(explicitOutputPath, TestContext.Current.CancellationToken));
            GoldenAssert.AssertEqualsGolden(expected, await File.ReadAllBytesAsync(automaticOutputPath, TestContext.Current.CancellationToken));
        }
        finally
        {
            if (automaticOutputPath is not null && File.Exists(automaticOutputPath))
            {
                File.Delete(automaticOutputPath);
            }
        }
    }
}
