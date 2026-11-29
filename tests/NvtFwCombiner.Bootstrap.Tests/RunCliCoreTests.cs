// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Tests argv parsing and the unregistered handler through its service port.</summary>
public sealed class RunCliCoreTests
{
    /// <summary>Malformed arguments, with stable typed parser categories.</summary>
    public static TheoryData<string[], string> InvalidCases =>
    [
        new TheoryDataRow<string[], string>([], "cli.run.rule-required"),
        new TheoryDataRow<string[], string>(["rule.yaml", "--unknown", "value"], "cli.run.arguments.invalid"),
        new TheoryDataRow<string[], string>(["rule.yaml", "--input"], "cli.run.arguments.invalid"),
        new TheoryDataRow<string[], string>(["rule.yaml", "--input", "slot="], "cli.run.input.assignment-invalid"),
        new TheoryDataRow<string[], string>(["rule.yaml", "--input", "slot=a", "--input", "slot=b"], "cli.run.input.duplicate-or-invalid-id"),
        new TheoryDataRow<string[], string>(["rule.yaml", "--option", "id=one", "--option", "id=two"], "cli.run.option.duplicate-or-invalid-id"),
        new TheoryDataRow<string[], string>(["rule.yaml", "--allow-script", "short"], "cli.run.script-hash-invalid"),
        new TheoryDataRow<string[], string>(["rule.yaml", "--out", ""], "cli.run.value-empty"),
    ];

    /// <summary>All terminal outcomes retain distinct exit codes and JSON status tags.</summary>
    public static TheoryData<string, int, string> ResultCases =>
    [
        new TheoryDataRow<string, int, string>("completed", 0, "completed"),
        new TheoryDataRow<string, int, string>("warning", 10, "completed"),
        new TheoryDataRow<string, int, string>("blocked", 3, "blocked"),
        new TheoryDataRow<string, int, string>("confirmation", 4, "confirmation-required"),
        new TheoryDataRow<string, int, string>("failed", 1, "failed"),
        new TheoryDataRow<string, int, string>("cancelled", 130, "cancelled"),
    ];

    /// <summary>Rejects malformed argv without filesystem access.</summary>
    [Theory]
    [MemberData(nameof(InvalidCases))]
    public void InvalidArgumentsAreTyped(string[] args, string code)
    {
        RunCliParseResult.Invalid result = Assert.IsType<RunCliParseResult.Invalid>(RunCliArgumentParser.Parse(args));

        Assert.Equal(code, result.Code);
    }

    /// <summary>Windows paths retain spaces, Unicode, and every equals sign after the first.</summary>
    [Theory]
    [InlineData("inputs\\with space.bin")]
    [InlineData("inputs\\測試韌體.bin")]
    [InlineData("inputs\\version=a=b.bin")]
    public void PathsAreOpaqueAndSplitOnlyAtTheFirstEqualsSign(string path)
    {
        RunCliArguments parsed = Assert.IsType<RunCliParseResult.Parsed>(RunCliArgumentParser.Parse(
            ["rule.yaml", "--input", "source=" + path])).Arguments;

        Assert.Equal(path, parsed.Request.Inputs["source"]);
        _ = Assert.IsType<RuleReference.SavedFile>(parsed.Request.Rule);
    }

    /// <summary>Built-in identity, options, destination and confirmation consent cross the port unchanged.</summary>
    [Fact]
    public void ParsesBuiltInArguments()
    {
        RunCliArguments parsed = Assert.IsType<RunCliParseResult.Parsed>(RunCliArgumentParser.Parse(
            ["binding", "--ic", "NT-SYNTHETIC", "--input", "dp=input.bin", "--option", "ldc=true",
             "--out", "outputs/", "--name", "image.bin", "--report", "report.json", "--yes"])).Arguments;

        Assert.Equal("NT-SYNTHETIC", Assert.IsType<RuleReference.BuiltIn>(parsed.Request.Rule).IcId);
        Assert.Equal(new RuleValue.Flag(true), parsed.Request.Options["ldc"]);
        Assert.Equal(new RuleOutputTarget.Directory("outputs/"), parsed.Request.Output);
        Assert.Equal("image.bin", parsed.Request.OutputName);
        Assert.Equal("report.json", parsed.Request.ReportPath);
        Assert.True(parsed.Request.ConfirmAll);
    }

    /// <summary>Every outcome serializes the same finite JSON envelope.</summary>
    [Theory]
    [MemberData(nameof(ResultCases))]
    public void MapsEveryResultToExitCodeAndJson(string kind, int exitCode, string status)
    {
        RuleRunResult result = Result(kind);
        using JsonDocument json = JsonDocument.Parse(RunCliCommandHandler.Serialize(result));

        Assert.Equal(exitCode, RunCliCommandHandler.ExitCode(result));
        Assert.Equal(status, json.RootElement.GetProperty("status").GetString());
        Assert.Equal(["code", "confirmations", "evidence", "issues", "output", "sha256", "status", "subject", "usage"],
            json.RootElement.EnumerateObject().Select(static property => property.Name).Order(StringComparer.Ordinal));
    }

    /// <summary>A reserved script grant is refused before invoking the service.</summary>
    [Fact]
    public async Task ReservedScriptArgumentNeverCallsTheService()
    {
        StubService service = new();
        using StringWriter output = new();

        int exitCode = await RunCliCommandHandler.RunAsync(["rule.yaml", "--allow-script", new string('a', 64)], service, output, CancellationToken.None);

        Assert.Equal(3, exitCode);
        Assert.Equal(0, service.Calls);
        using JsonDocument json = JsonDocument.Parse(output.ToString());
        Assert.Equal("rule.script.not-supported", json.RootElement.GetProperty("code").GetString());
    }

    /// <summary>The handler forwards one immutable request and prints one JSON result.</summary>
    [Fact]
    public async Task HandlerCallsTheServiceOnce()
    {
        StubService service = new();
        using StringWriter output = new();

        int exitCode = await RunCliCommandHandler.RunAsync(["rule.yaml", "--input", "source=data.bin"], service, output, CancellationToken.None);

        Assert.Equal(1, service.Calls);
        Assert.Equal(130, exitCode);
        using JsonDocument json = JsonDocument.Parse(output.ToString());
        Assert.Equal("cancelled", json.RootElement.GetProperty("status").GetString());
    }

    private static RuleRunResult Result(string kind)
    {
        return kind switch
        {
            "completed" => Completed([]),
            "warning" => Completed([new CompositionIssue("warning", "message", severity: CompositionIssueSeverity.Warning)]),
            "blocked" => new RuleRunResult.Blocked("blocked-code", "subject"),
            "confirmation" => new RuleRunResult.ConfirmationRequired([new("consent", "subject")]),
            "failed" => new RuleRunResult.Failed("failed-code", "subject"),
            "cancelled" => new RuleRunResult.Cancelled(),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    private static RuleRunResult.Completed Completed(ImmutableArray<CompositionIssue> checks)
    {
        return new RuleRunResult.Completed(new RuleRunReport("rule", 1, "fingerprint", "image.bin", checks, [], DateTimeOffset.UnixEpoch),
            CompositionOutputCommitReceipt.CreateLoose("image.bin", "image.bin", [1]));
    }

    private sealed class StubService : IRuleRunService
    {
        internal int Calls { get; private set; }
        public ValueTask<RuleRunResult> RunAsync(RuleRunRequest request, CancellationToken cancellationToken)
        {
            Calls++;
            return ValueTask.FromResult<RuleRunResult>(new RuleRunResult.Cancelled());
        }
    }
}
