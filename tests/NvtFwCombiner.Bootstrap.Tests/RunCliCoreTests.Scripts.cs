// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.RuleRun;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Single-run script consent and unchanged legacy JSON witnesses.</summary>
public sealed partial class RunCliCoreTests
{
    /// <summary>Repeated, mixed-case digests become one immutable, lowercase run consent set.</summary>
    [Fact]
    public async Task ScriptGrantsReachServiceWithoutPersistence()
    {
        ScriptConsentService service = new();
        using StringWriter output = new();
        string first = new('A', 64);
        string second = new('b', 64);

        int code = await RunCliCommandHandler.RunAsync(["rule.yaml", "--allow-script", first,
            "--allow-script", second, "--allow-script", first.ToLowerInvariant()], service, output, CancellationToken.None);

        Assert.Equal(130, code);
        Assert.Equal([first.ToLowerInvariant(), second], Assert.IsType<RuleRunRequest>(service.Request).AllowedScriptHashes.Order(StringComparer.Ordinal));
    }

    /// <summary>Whitespace, prefixes and non-hex characters are refused without calling a service.</summary>
    [Theory]
    [InlineData(" aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("0xaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("gggggggggggggggggggggggggggggggggggggggggggggggggggggggggggggggg")]
    [InlineData("*")]
    public void ScriptConsentRejectsOtherForms(string hash)
    {
        RunCliParseResult.Invalid invalid = Assert.IsType<RunCliParseResult.Invalid>(
            RunCliArgumentParser.Parse(["rule.yaml", "--allow-script", hash]));

        Assert.Equal("cli.run.script-hash-invalid", invalid.Code);
    }

    /// <summary>The complete old JSON envelope remains byte-identical without script evidence.</summary>
    [Fact]
    public void NoScriptResultHasExactOldJson()
    {
        const string expected = """{"status":"cancelled","code":"rule.run.cancelled","subject":null,"output":null,"sha256":null,"confirmations":[],"issues":[],"usage":null,"evidence":[]}""";

        Assert.Equal(expected, RunCliCommandHandler.Serialize(new RuleRunResult.Cancelled()));
    }

    /// <summary>A completed report without scripts retains the exact previous wire text.</summary>
    [Fact]
    public void CompletedNoScriptReportHasExactOldJson()
    {
        const string expected = """{"status":"completed","code":null,"subject":null,"output":"image.bin","sha256":"4bf5122f344554c53bde2ebb8cd2b7e3d1600ad631c385a5d7cce23c7785459a","confirmations":[],"issues":[],"usage":null,"evidence":[]}""";

        Assert.Equal(expected, RunCliCommandHandler.Serialize(Completed([])));
    }

    /// <summary>A script confirmation gives the exact argument to add for this run.</summary>
    [Fact]
    public void ScriptConfirmationPrintsTheRequiredArgument()
    {
        string hash = new('a', 64);
        RuleRunResult.ConfirmationRequired result = new([new RuleRunConfirmation("rule.script.approval-required", "example.py") { Sha256 = hash }]);

        using JsonDocument document = JsonDocument.Parse(RunCliCommandHandler.Serialize(result));

        Assert.Equal("--allow-script " + hash, document.RootElement.GetProperty("confirmations")[0].GetProperty("argument").GetString());
    }

    private sealed class ScriptConsentService : IRuleRunService
    {
        internal RuleRunRequest? Request { get; private set; }

        public ValueTask<RuleRunResult> RunAsync(RuleRunRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Request = request;
            return ValueTask.FromResult<RuleRunResult>(new RuleRunResult.Cancelled());
        }
    }
}
