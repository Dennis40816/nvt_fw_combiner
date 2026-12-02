// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>The real catalog retains the existing sequence's exact-hash and transient-consent contract.</summary>
public sealed partial class UserScriptCatalogTests
{
    /// <summary>A new imported hash returns confirmation before the host receives any invocation.</summary>
    [Fact]
    public async Task FirstRunNeedsExactHashBeforeHostInvocation()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        CatalogConsentHost host = new();
        UserScriptSequence sequence = new(host, fixture.Catalog, fixture.Catalog);
        UserScriptSequenceRequest request = ConsentRequest(script, []);

        UserScriptSequenceResult result = await sequence.RunAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.ApprovalRequired, result.Code);
        Assert.Equal<string>([script.Sha256], result.MissingApprovalHashes);
        Assert.Equal(0, host.Calls);
        Assert.Empty(result.OutputBytes.ToArray());
    }

    /// <summary>Single-run consent reaches the existing host and never writes persistent approval.</summary>
    [Fact]
    public async Task TransientConsentNeverPersistsThroughCatalog()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        CatalogConsentHost host = new();
        UserScriptSequence sequence = new(host, fixture.Catalog, fixture.Catalog);
        UserScriptSequenceRequest request = ConsentRequest(script, [script.Sha256]);
        UserScriptCatalogSnapshot before = await fixture.ReadAsync();

        UserScriptSequenceResult result = await sequence.RunAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.ScriptFailed, result.Code);
        Assert.Equal(1, host.Calls);
        Assert.Empty(result.MissingApprovalHashes);
        Assert.False((await fixture.Catalog.ReadApprovalAsync(script.Sha256, TestContext.Current.CancellationToken)).Approved);
        AssertUnchanged(before, await fixture.ReadAsync());
    }

    private static UserScriptSequenceRequest ConsentRequest(UserScriptIdentity script, string[] allowed)
    {
        using JsonDocument parameters = JsonDocument.Parse("{}");
        UserScriptSequenceStep step = new(script, UserScriptLanguage.Python, parameters.RootElement);
        return new(UserScriptRuleKind.User, new ReadOnlyMemory<byte>([0]), [], [step], [], [],
            ConsentMappingAsync, ConsentInvocation, allowedScriptHashes: allowed);
    }

    private static ValueTask<UserScriptMappingResult> ConsentMappingAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(UserScriptMappingResult.Success(bytes));
    }

    private static UserScriptRequest ConsentInvocation(UserScriptSequenceInvocation invocation)
    {
        return new("catalog-consent", "synthetic-ic", new UserScriptRule("user-rule", "rule.yaml"),
            invocation.StepNumber, invocation.Phase, invocation.Step.Parameters, invocation.Step.Script, invocation.Step.Language,
            invocation.ScriptBytes, invocation.WorkBytes, [], [], [], [], allowedScriptHashes: invocation.AllowedScriptHashes);
    }

    private sealed class CatalogConsentHost : IUserScriptHost
    {
        // The sequence in the current test is the sole writer.
        internal int Calls { get; private set; }

        public ValueTask<UserScriptOutcome> RunUserScriptAsync(UserScriptRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            return ValueTask.FromResult(UserScriptOutcome.Unusable(request.Script,
                UserScriptFailureReason.NotConfigured, "Synthetic host does not execute processes."));
        }
    }
}
