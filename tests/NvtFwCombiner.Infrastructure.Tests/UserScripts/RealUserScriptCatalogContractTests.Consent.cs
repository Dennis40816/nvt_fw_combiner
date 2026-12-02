// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Approval-document refusals and run-local selections use their actual storage owners.</summary>
public sealed partial class RealUserScriptCatalogContractTests
{
    /// <summary>A corrupt approval file refuses consent and catalog operations while preserving its exact bytes.</summary>
    [Fact]
    public async Task InvalidApprovalDocumentCannotGrantApprovalOrRewriteStorage()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        byte[] corrupt = [0x7B];
        string path = fixture.Workspace.Write("user/script-approvals.json", corrupt);

        UserScriptApprovalResult read = await fixture.Catalog.ReadApprovalAsync(script.Sha256, TestContext.Current.CancellationToken);
        UserScriptApprovalResult write = await fixture.Catalog.SetApprovalAsync(script.Sha256, true, TestContext.Current.CancellationToken);
        UserScriptApprovalPersistenceException exception = await Assert.ThrowsAsync<UserScriptApprovalPersistenceException>(() =>
            fixture.Catalog.ApproveAsync(script.Sha256, TestContext.Current.CancellationToken).AsTask());

        Assert.Equal(new UserScriptApprovalResult(false, UserScriptStoreFailure.InvalidApprovalDocument), read);
        Assert.Equal(read, write);
        Assert.Equal(UserScriptStoreFailure.InvalidApprovalDocument, exception.Failure);
        Assert.False(await fixture.Catalog.IsApprovedAsync(script.Sha256, TestContext.Current.CancellationToken));
        await AssertCatalogStorageRefusedAsync(fixture.Catalog, script, UserScriptStoreFailure.InvalidApprovalDocument);
        Assert.Equal(corrupt, await ScriptCatalogFixture.ReadBytesAsync(path));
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
