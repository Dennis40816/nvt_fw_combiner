using System.Text.Json;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class GeneralMergeCliCommandTests
{
    /// <summary>The same manual mapping and blank initializer drive preview and build.</summary>
    [Fact]
    public async Task GeneralMergeBuildPreservesInitializerAndPreviewIdentity()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10]);
        string output = workspace.PathFor("out.bin");
        string previewReport = workspace.PathFor("preview.json");
        string buildReport = workspace.PathFor("build.json");
        string[] options = ["--profile", "NT51950", "--size", "0x4", "--fill", "0xA5", "--mapping", $"0x0+0x1+0x1={source}"];

        CliRunResult preview = await RunCliAsync(["customized-merge", "preview", .. options, "--report", previewReport]);
        CliRunResult build = await RunCliAsync(["customized-merge", "build", .. options, "--output", output, "--report", buildReport]);

        Assert.Equal(0, preview.ExitCode);
        Assert.Equal(0, build.ExitCode);
        CancellationToken token = TestContext.Current.CancellationToken;
        GoldenAssert.AssertEqualsGolden((byte[])[0xA5, 0x10, 0xA5, 0xA5], await File.ReadAllBytesAsync(output, token));
        GoldenAssert.AssertEqualsGolden((byte[])[0x10], await File.ReadAllBytesAsync(source, token));
        using var previewDocument = JsonDocument.Parse(await File.ReadAllTextAsync(previewReport, token));
        using var buildDocument = JsonDocument.Parse(await File.ReadAllTextAsync(buildReport, token));
        JsonElement root = buildDocument.RootElement;
        Assert.Equal(
            previewDocument.RootElement.GetProperty("CompilationFingerprint").GetString(),
            root.GetProperty("CompilationFingerprint").GetString());
        JsonElement initialization = root.GetProperty("ImageInitialization");
        Assert.Equal(4, initialization.GetProperty("Capacity").GetInt64());
        Assert.Equal(0xA5, initialization.GetProperty("FillByte").GetInt32());
        JsonElement admission = root.GetProperty("GeneralAdmission");
        Assert.Null(admission.GetProperty("SavedRuleId").GetString());
        Assert.Equal(JsonValueKind.Null, admission.GetProperty("SavedRule").ValueKind);
        JsonElement operation = Assert.Single(root.GetProperty("Operations").EnumerateArray());
        Assert.Equal("runtime-general-mapping", operation.GetProperty("Provenance").GetProperty("Kind").GetString());
    }
}
