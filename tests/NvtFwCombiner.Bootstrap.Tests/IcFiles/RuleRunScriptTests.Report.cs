// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>The report fixture pins the output receipt and the complete script audit.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>Every field for pre, post, global and skipped global matches the complete report witness.</summary>
    [Fact]
    public async Task RuleRunAllPhaseReportMatchesGoldenAudit()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new(IncrementWorkAsync);
        RuleFixture fixture = await RuleAsync(workspace, runner, createRunNonce: static () => Guid.Empty);
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Completed completed = Assert.IsType<RuleRunResult.Completed>(
            await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        string expectedPath = Path.Combine(RepositoryPaths.FindRepositoryRoot(),
            "tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/RuleRunScriptReport.golden.json");
        using JsonDocument golden = JsonDocument.Parse(await ReadBytesAsync(expectedPath, TestContext.Current.CancellationToken));
        JsonElement expected = golden.RootElement;
        Assert.Equal(expected.GetProperty("output").GetString(), completed.Receipt.OutputId
            .Replace(workspace.Root, "WORKSPACE", StringComparison.Ordinal).Replace('\\', '/'));
        Assert.Equal(expected.GetProperty("sha256").GetString(), completed.Receipt.OutputSha256);
        Assert.Empty(completed.Report.Checks);
        Assert.Empty(completed.Report.CheckEvidence);

        RuleRunScriptAudit audit = Assert.IsType<RuleRunScriptAudit>(completed.Report.UserScripts);
        JsonElement scripts = expected.GetProperty("userScripts");
        Assert.Equal(scripts.GetProperty("processedByUserScript").GetBoolean(), audit.ProcessedByUserScript);
        JsonElement steps = scripts.GetProperty("steps");
        Assert.Equal(steps.GetArrayLength(), audit.Steps.Length);
        Assert.All(audit.Steps, (step, index) =>
        {
            JsonElement entry = steps[index];
            JsonElement script = entry.GetProperty("script");
            Assert.Equal(script.GetProperty("name").GetString(), step.Script.Name);
            Assert.Equal(script.GetProperty("sha256").GetString(), step.Script.Sha256);
            Assert.Equal(entry.GetProperty("inputSlot").GetString(), step.InputSlot);
            Assert.Equal(entry.GetProperty("phase").GetString(), step.Phase.ToString());
            Assert.Equal(entry.GetProperty("stepNumber").GetInt32(), step.StepNumber);
            Assert.Equal(entry.GetProperty("disposition").GetString(), step.Disposition.ToString());
            Assert.True(JsonElement.DeepEquals(entry.GetProperty("parameters"), step.Parameters));
            Assert.Equal(entry.GetProperty("interpreterPath").GetString(), step.InterpreterPath?
                .Replace(workspace.Root, "WORKSPACE", StringComparison.Ordinal).Replace('\\', '/'));
            Assert.Equal(entry.GetProperty("interpreterArguments").EnumerateArray().Select(static arg => arg.GetString()),
                step.InterpreterArguments.Select(arg => arg.Replace(workspace.Root, "WORKSPACE", StringComparison.Ordinal).Replace('\\', '/')));
            Assert.Equal(entry.GetProperty("interpreterVersion").GetString(), step.InterpreterVersion);
            Assert.Equal(entry.GetProperty("exitCode").Deserialize<int?>(), step.ExitCode);
            Assert.Equal(entry.GetProperty("duration").Deserialize<TimeSpan?>(), step.Duration);
            Assert.Equal(entry.GetProperty("beforeSha256").GetString(), step.BeforeSha256);
            Assert.Equal(entry.GetProperty("afterSha256").GetString(), step.AfterSha256);
            Assert.Equal(entry.GetProperty("originalLength").Deserialize<long?>(), step.OriginalLength);
            Assert.Equal(entry.GetProperty("resultLength").Deserialize<long?>(), step.ResultLength);
            Assert.Equal(entry.GetProperty("lengthChange").Deserialize<long?>(), step.LengthChange);
            Assert.Equal(entry.GetProperty("changedRanges").Deserialize<UserScriptRange[]>(JsonSerializerOptions.Web), step.ChangedRanges);
            Assert.Empty(step.OutsideWriteRanges);
            Assert.Empty(step.ChangedInputSlots);
            Assert.Empty(step.Warnings);
            Assert.Empty(step.Notes);
            Assert.Null(step.FailureReason);
            Assert.Equal(entry.GetProperty("hostOutcomeKind").GetString(), step.HostOutcomeKind?.ToString());
            Assert.Equal(entry.GetProperty("standardErrorTail").GetString(), step.StandardErrorTail);
        });
    }
}
