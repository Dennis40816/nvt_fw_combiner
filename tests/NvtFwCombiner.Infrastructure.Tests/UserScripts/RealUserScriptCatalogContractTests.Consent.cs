// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Approval-document refusals and run-local selections use their actual storage owners.</summary>
public sealed partial class RealUserScriptCatalogContractTests
{
    /// <summary>Legacy approval bytes cannot grant consent and remain untouched even when malformed.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LegacyApprovalDocumentIsIgnoredWithoutRewritingStorage(bool malformed)
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        string json = malformed ? "{" : "{\"schemaVersion\":1,\"approvedSha256\":[\"" + script.Sha256 + "\"]}";
        byte[] legacy = System.Text.Encoding.UTF8.GetBytes(json);
        string path = fixture.Workspace.Write("user/script-approvals.json", legacy);
        UserScriptCatalogSnapshot before = await fixture.ReadAsync();
        UserScriptSequence sequence = new(new UserScriptCatalogTests.CatalogConsentHost(), fixture.Catalog);
        using System.Text.Json.JsonDocument parameters = System.Text.Json.JsonDocument.Parse("{}");
        UserScriptSequenceStep step = new(script, UserScriptLanguage.Python, parameters.RootElement);
        UserScriptSequenceRequest request = new(UserScriptRuleKind.User, ReadOnlyMemory<byte>.Empty,
            [], [step], [], [], UiPortSamples.MapScriptBytesAsync, UiPortSamples.CreateScriptRequest);

        UserScriptSequenceResult result = await sequence.RunAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.ApprovalRequired, result.Code);
        Assert.Equal<string>([script.Sha256], result.MissingApprovalHashes);
        Assert.Equal(script, Assert.Single(result.Audit).Script);
        Assert.All(before.Entries, static entry => Assert.False(entry.Approved));
        AssertCatalogUnchanged(before, await fixture.ReadAsync());
        Assert.Equal(legacy, await ScriptCatalogFixture.ReadBytesAsync(path));
        Assert.Null((await fixture.Catalog.ReadAsync(script, TestContext.Current.CancellationToken)).Failure);
    }

    /// <summary>Before any run, selecting skips preserves settings, usage, revision and the absent historical audit.</summary>
    [Fact]
    public async Task SkipSelectionBeforeRunDoesNotPersistOrInventLastRun()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);
        UserScriptIdentity identity = before.Globals[0].Script;

        UserScriptCatalogSnapshot selected = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.ReadCatalogAsync([identity], TestContext.Current.CancellationToken)).Snapshot;
        UserScriptCatalogSnapshot next = await ReadAsync(catalog);

        Assert.Null(before.LastRun);
        Assert.Null(selected.LastRun);
        Assert.Equal(identity, Assert.Single(selected.SkippedGlobals));
        Assert.Equal(new UserScriptRule("user-demo", "rule.yaml"), Assert.Single(selected.Entries[0].UsedByRules));
        AssertCatalogUnchanged(before, selected with { SkippedGlobals = [] });
        AssertCatalogUnchanged(before, next);
    }
}
