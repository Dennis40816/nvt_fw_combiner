// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Full report text is pinned independently of the runtime serializer.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>Every field for pre, post, global and skipped global matches the complete report witness.</summary>
    [Fact]
    public async Task RuleRunAllPhaseReportMatchesGoldenText()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new(IncrementWorkAsync);
        RuleFixture fixture = await RuleAsync(workspace, runner, createRunNonce: static () => Guid.Empty);
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Completed completed = Assert.IsType<RuleRunResult.Completed>(
            await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        string actual = RunCliCommandHandler.Serialize(completed)
            .Replace(JsonEncodedText.Encode(workspace.Root).ToString(), "WORKSPACE", StringComparison.Ordinal)
            .Replace("\\\\", "/", StringComparison.Ordinal);
        string expectedPath = Path.Combine(RepositoryPaths.FindRepositoryRoot(),
            "tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/RuleRunScriptReport.golden.json");
        string expected = Encoding.UTF8.GetString(await ReadBytesAsync(expectedPath, TestContext.Current.CancellationToken)).TrimEnd('\n');
        Assert.Equal(expected, actual);
    }
}
