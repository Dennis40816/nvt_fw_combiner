// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Strict JSON and staging contract coverage for all user-script phases.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>Malformed, ambiguous and incorrectly typed result fields fail closed.</summary>
    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"warnings\":null}")]
    [InlineData("{\"warnings\":[null]}")]
    [InlineData("{\"warnings\":[{}]}")]
    [InlineData("{\"warnings\":[{\"message\":1}]}")]
    [InlineData("{\"warnings\":[{\"message\":\"\"}]}")]
    [InlineData("{\"warnings\":[{\"message\":\"x\",\"region\":\"absent\"}]}")]
    [InlineData("{\"warnings\":[{\"message\":\"x\",\"range\":{\"addressSpace\":\"work\",\"start\":3,\"end\":2}}]}")]
    [InlineData("{\"warnings\":[{\"message\":\"x\",\"range\":{\"addressSpace\":\"work\",\"end\":2}}]}")]
    [InlineData("{\"warnings\":[{\"message\":\"x\",\"range\":{\"addressSpace\":\"input\",\"start\":0,\"end\":2}}]}")]
    [InlineData("{\"warnings\":[{\"message\":\"x\",\"region\":\"visible\",\"range\":{\"addressSpace\":\"work\",\"start\":0,\"end\":2}}]}")]
    [InlineData("{\"notes\":[2]}")]
    [InlineData("{\"notes\":[null]}")]
    [InlineData("{\"notes\":null}")]
    [InlineData("{\"notes\":[],\"notes\":[]}")]
    [InlineData("{\"changedRanges\":[]}")]
    public async Task InvalidResultCannotSupplyUsableOutput(string json)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ScriptRunner runner = new((command, token) => WriteResultAsync(command.WorkingDirectory, json, token));
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Unusable, outcome.Kind);
        Assert.Equal(UserScriptFailureReason.UnreadableResult, outcome.FailureReason);
        Assert.True(outcome.OutputBytes.IsEmpty);
    }

    /// <summary>Script message ranges remain annotations and cannot become host-observed mutations.</summary>
    [Fact]
    public async Task ScriptWarningRangeCannotForgeChangedRangeAudit()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ScriptRunner runner = new((command, token) => WriteResultAsync(command.WorkingDirectory,
            "{\"warnings\":[{\"message\":\"inspect\",\"range\":{\"addressSpace\":\"work\",\"start\":1,\"end\":3}}],\"notes\":[\"done\"]}", token));
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Usable, outcome.Kind);
        Assert.Equal(new byte[8], outcome.OutputBytes.ToArray());
        Assert.Equal([new UserScriptWarning(UserScriptWarningCode.Script, "inspect", Range: new("work", 1, 3))], outcome.Warnings);
        Assert.Equal(["done"], outcome.Notes);
        Assert.Empty(Assert.IsType<UserScriptMutationAudit>(outcome.Mutation).ChangedRanges);
        UserScriptExecutionAudit audit = Assert.IsType<UserScriptExecutionAudit>(outcome.Execution);
        Assert.Equal(audit.BeforeSha256, audit.AfterSha256);
        Assert.Equal("Synthetic interpreter 3.0", audit.InterpreterVersion);
    }

    /// <summary>Exactly 64 KB is admitted, including trailing whitespace.</summary>
    [Fact]
    public async Task ResultAtMaximumByteLengthIsAccepted()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ScriptRunner runner = new((command, token) => WriteResultAsync(command.WorkingDirectory,
            "{}" + new string(' ', UserScriptLimits.MaximumResultBytes - 2), token));
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Usable, outcome.Kind);
        Assert.Empty(outcome.Warnings);
        Assert.Empty(outcome.Notes);
    }

    /// <summary>All phases expose the same complete request shape and timeout contract.</summary>
    [Theory]
    [InlineData(UserScriptPhase.Pre, "pre")]
    [InlineData(UserScriptPhase.Post, "post")]
    [InlineData(UserScriptPhase.Global, "global")]
    public async Task StagingRequestIncludesCanonicalFactsAndCopies(UserScriptPhase phase, string phaseName)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        ScriptRunner runner = new(async (command, token) =>
        {
            using JsonDocument document = JsonDocument.Parse(await ReadBytesAsync(Path.Combine(command.WorkingDirectory, "request.json"), token));
            JsonElement root = document.RootElement;
            Assert.Equal(1, root.GetProperty("protocolVersion").GetInt32());
            Assert.Equal("SyntheticIC", root.GetProperty("ic").GetString());
            Assert.Equal("synthetic-rule", root.GetProperty("rule").GetProperty("id").GetString());
            Assert.Equal(phaseName, root.GetProperty("step").GetProperty("phase").GetString());
            Assert.Equal(123, root.GetProperty("step").GetProperty("parameters").GetProperty("value").GetInt32());
            Assert.Equal("hidden", root.GetProperty("regions")[1].GetProperty("access").GetString());
            Assert.Equal(JsonValueKind.Null, root.GetProperty("fields")[0].GetProperty("value").ValueKind);
            Assert.Equal(8, root.GetProperty("outputLength").GetInt64());
            Assert.Equal("work", root.GetProperty("outputKeyword").GetString());
            JsonElement input = root.GetProperty("inputs")[0];
            Assert.Equal("inputs/dp.bin", input.GetProperty("path").GetString());
            Assert.Equal(3, input.GetProperty("length").GetInt64());
            Assert.Equal(UserScriptProcessorAdapter.Hash(InputSource), input.GetProperty("sha256").GetString());
            Assert.Equal(InputSource, await ReadBytesAsync(Path.Combine(command.WorkingDirectory, "inputs", "dp.bin"), token));
            Assert.Equal(ScriptSource, await ReadBytesAsync(Path.Combine(command.WorkingDirectory, "script", "example.py"), token));
        });
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(phase: phase, timeout: 600), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Usable, outcome.Kind);
        Assert.All(runner.Commands, command => Assert.Equal(TimeSpan.FromSeconds(600), command.Timeout));
        Assert.Equal("user-script", UserScriptProcessorAdapter.ProcessorKind);
    }

    /// <summary>Timeout bounds are rejected at typed request admission, without a clock-based assertion.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(601)]
    public void TimeoutOutsideContractIsRejected(int timeout)
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => CreateRequest(timeout: timeout));
    }

    /// <summary>A mismatched imported script is rejected even when the request consents to its declared hash.</summary>
    [Fact]
    public async Task IdentityMismatchCannotUseExistingApproval()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        UserScriptRequest original = CreateRequest();
        UserScriptRequest request = new(original.RunId, original.Ic, original.Rule, original.StepNumber,
            original.Phase, original.Parameters, original.Script, original.Language, new byte[1], original.WorkBytes,
            original.Regions, original.Fields, original.Inputs, original.Writable,
            allowedScriptHashes: [original.Script.Sha256]);
        ScriptRunner runner = new();
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptFailureReason.IdentityMismatch, outcome.FailureReason);
        Assert.Empty(runner.Commands);
    }
}
