// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.RuleRun;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.Profiles.SavedRules;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>RuleRun retains exact preparation, mapping and cancellation evidence.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>A changed source among five scripts retains the exact typed failure and imported name.</summary>
    [Fact]
    public async Task RuleRunTamperedOneOfFiveSourcesRetainsStoreFailureAndName()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new();
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false, globalScripts: false);
        UserScriptIdentity fifth = await ImportRuleScriptAsync(workspace,
            new UserScriptLibrary(workspace.PathFor("user"), fixture.Clock), "fifth.py");
        WriteRule(workspace, fixture.Document with
        {
            Post = [RuleScript(fixture.Pre, "post"), RuleScript(fixture.Post, "post"), RuleScript(fixture.Global, "post"),
                RuleScript(fixture.Skipped, "post"), RuleScript(fifth, "post")],
        });
        _ = workspace.Write("user/scripts/" + fixture.Skipped.Name + "/" + fixture.Skipped.Sha256, Encoding.UTF8.GetBytes("changed source"));
        string destination = workspace.Write("output/example.bin", [0xA5]);
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Failed result = Assert.IsType<RuleRunResult.Failed>(await service.RunAsync(fixture.Request with
        {
            AllowedScriptHashes = ImmutableHashSet.Create(fixture.Pre.Sha256, fixture.Post.Sha256, fixture.Global.Sha256,
                fixture.Skipped.Sha256, fifth.Sha256),
        }, TestContext.Current.CancellationToken));

        Assert.Equal("rule.script.library-failure", result.Code);
        Assert.Equal(fixture.Skipped.Name, result.Subject);
        Assert.Equal(UserScriptStoreFailure.HashMismatch, result.StoreFailure);
        RuleRunScriptAudit audit = Assert.IsType<RuleRunScriptAudit>(result.UserScripts);
        Assert.Equal(5, audit.Steps.Length);
        Assert.All(audit.Steps, static step => Assert.Equal(UserScriptSequenceDisposition.NotStarted, step.Disposition));
        Assert.Empty(runner.Commands);
        Assert.Equal([0xA5], await ReadBytesAsync(destination, TestContext.Current.CancellationToken));
        using JsonDocument json = JsonDocument.Parse(RunCliCommandHandler.Serialize(result));
        Assert.Equal("HashMismatch", json.RootElement.GetProperty("storeFailure").GetString());
    }

    /// <summary>Caller cancellation after one completed invocation keeps its audit and starts no next process.</summary>
    [Fact]
    public async Task RuleRunCallerCancellationBetweenScriptsRetainsAudit()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        ScriptRunner runner = new(IncrementWorkAsync);
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false, globalScripts: false,
            decorateHost: host => new CancelAfterCompletedScriptHost(host, cancellation));
        WriteRule(workspace, fixture.Document with { Post = [RuleScript(fixture.Pre, "post"), RuleScript(fixture.Post, "post")] });
        using RuleRunService service = fixture.CreateService();
        string destination = workspace.Write("output/example.bin", [0xA5]);

        RuleRunResult.Cancelled result = Assert.IsType<RuleRunResult.Cancelled>(await service.RunAsync(fixture.Request, cancellation.Token));

        Assert.Equal("rule.run.cancelled", result.Code);
        RuleRunScriptAudit audit = Assert.IsType<RuleRunScriptAudit>(result.UserScripts);
        Assert.Equal([UserScriptSequenceDisposition.Ran, UserScriptSequenceDisposition.NotStarted],
            audit.Steps.Select(static step => step.Disposition));
        Assert.NotNull(audit.Steps[0].AfterSha256);
        Assert.Equal(2, runner.Commands.Count);
        Assert.Equal([0xA5], await ReadBytesAsync(destination, TestContext.Current.CancellationToken));
        Assert.Empty(Directory.EnumerateDirectories(workspace.PathFor("staging")));
        using JsonDocument json = JsonDocument.Parse(RunCliCommandHandler.Serialize(result));
        Assert.Equal("Ran", json.RootElement.GetProperty("userScripts").GetProperty("steps")[0].GetProperty("disposition").GetString());
    }

    /// <summary>An exception while recompiling changed pre bytes cannot erase the completed script evidence.</summary>
    [Fact]
    public async Task RuleRunMappingExceptionAfterPreRetainsAudit()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new((command, token) => WriteBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"),
            new ReadOnlyMemory<byte>([7, 8]), token));
        RuleFixture fixture = await RuleAsync(workspace, runner, decorateSource: static adapter => new RecompileFailureSource(adapter));
        using RuleRunService service = fixture.CreateService();
        string destination = workspace.Write("output/example.bin", [0xA5]);

        RuleRunResult.Failed result = Assert.IsType<RuleRunResult.Failed>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal("rule.execute.failed", result.Code);
        Assert.Equal([UserScriptSequenceDisposition.Ran, UserScriptSequenceDisposition.NotStarted,
            UserScriptSequenceDisposition.NotStarted, UserScriptSequenceDisposition.SkippedByRule],
            Assert.IsType<RuleRunScriptAudit>(result.UserScripts).Steps.Select(static step => step.Disposition));
        Assert.Equal(2, runner.Commands.Count);
        Assert.Equal([0xA5], await ReadBytesAsync(destination, TestContext.Current.CancellationToken));
    }

    /// <summary>Malformed execution facts from a host reach the same admission used by classifier tests.</summary>
    [Fact]
    public async Task RuleRunRejectsMalformedScriptFactsThroughCanonicalAdmission()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new();
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false,
            decorateHost: static host => new InvalidExecutionAuditHost(host));
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Blocked result = Assert.IsType<RuleRunResult.Blocked>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal("user-rule.facts.invalid", result.Code);
        Assert.Empty(Directory.EnumerateFiles(workspace.PathFor("output")));
    }

    private sealed class CancelAfterCompletedScriptHost(IUserScriptHost host, CancellationTokenSource cancellation) : IUserScriptHost
    {
        public async ValueTask<UserScriptOutcome> RunUserScriptAsync(UserScriptRequest request, CancellationToken cancellationToken)
        {
            UserScriptOutcome result = await host.RunUserScriptAsync(request, cancellationToken);
            cancellation.Cancel();
            return result;
        }
    }

    private sealed class InvalidExecutionAuditHost(IUserScriptHost host) : IUserScriptHost
    {
        public async ValueTask<UserScriptOutcome> RunUserScriptAsync(UserScriptRequest request, CancellationToken cancellationToken)
        {
            UserScriptOutcome result = await host.RunUserScriptAsync(request, cancellationToken);
            return UserScriptOutcome.FromAudit(result.OutputBytes, Assert.IsType<UserScriptMutationAudit>(result.Mutation),
                Assert.IsType<UserScriptExecutionAudit>(result.Execution) with { ExitCode = 7 }, [], []);
        }
    }

    private sealed class RecompileFailureSource(IcRuleRunAdapter adapter) : IRuleRunSource, IRuleRunScriptSource
    {
        // The owning test runs one invocation; its compiler calls are sequential.
        private int _compilations;

        public ValueTask<RuleRunSourceResult<RuleRunDeclaration>> ResolveAsync(RuleRunRequest request, CancellationToken token)
        {
            return adapter.ResolveAsync(request, token);
        }

        public ValueTask<RuleRunSourceResult<ImmutableDictionary<string, RuleRunSnapshot>>> BindAsync(
            RuleRunRequest request, RuleRunDeclaration rule, CancellationToken token)
        {
            return adapter.BindAsync(request, rule, token);
        }

        public ValueTask<RuleRunSourceResult<RuleRunPreparation>> PrepareAsync(RuleRunRequest request, RuleRunDeclaration rule,
            ImmutableDictionary<string, RuleRunSnapshot> inputs, CancellationToken token)
        {
            return adapter.PrepareAsync(request, rule, inputs, token);
        }

        public ValueTask<RuleRunSourceResult<RuleRunLoweredPlan>> CompileAsync(RuleRunHandle handle, CancellationToken token)
        {
            _compilations++;
            return _compilations > 1 ? throw new IOException("Injected recompile failure.") : adapter.CompileAsync(handle, token);
        }

        public ValueTask<RuleRunSourceResult<RuleRunSavedFacts>> ReadSavedFactsAsync(RuleRunHandle handle, CancellationToken token)
        {
            return adapter.ReadSavedFactsAsync(handle, token);
        }

        public Guid CreateRunNonce()
        {
            return adapter.CreateRunNonce();
        }

        public UserScriptRequest CreateScriptRequest(RuleRunHandle handle, CompositionPlan plan, UserScriptSequenceInvocation invocation,
            ImmutableDictionary<string, RuleRunSnapshot> inputs, string runId)
        {
            return adapter.CreateScriptRequest(handle, plan, invocation, inputs, runId);
        }

        public ImmutableArray<RuleRunIntegrityObservation> ReadFinalIntegrity(RuleRunHandle handle, ReadOnlyMemory<byte> finalBytes)
        {
            return adapter.ReadFinalIntegrity(handle, finalBytes);
        }
    }
}
