// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Retains the fake's blanket faults and synthetic history without imposing them on independent stores.</summary>
public sealed partial class FakeUserScriptCatalogContractTests
{
    /// <summary>Global skips are run-local exact identities and do not modify historical warnings or usage.</summary>
    [Fact]
    public async Task SkipSelectionDoesNotPersistOrRewriteLastRun()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);
        UserScriptIdentity identity = before.Globals[0].Script;

        UserScriptCatalogSnapshot selected = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.ReadCatalogAsync([identity], CancellationToken.None)).Snapshot;
        UserScriptCatalogSnapshot next = await ReadAsync(catalog);

        Assert.Equal(identity, Assert.Single(selected.SkippedGlobals));
        Assert.Empty(next.SkippedGlobals);
        Assert.Equal(new UserScriptRule("user-demo", "rule.yaml"), Assert.Single(selected.Entries[0].UsedByRules));
        Assert.Same(before.LastRun, selected.LastRun);
        Assert.Equal<UserScriptWarningCode>([UserScriptWarningCode.Script, UserScriptWarningCode.LengthChanged,
            UserScriptWarningCode.OutsideWriteRange, UserScriptWarningCode.InputCopyChanged],
            Assert.Single(Assert.IsType<NvtFwCombiner.Application.RuleRun.RuleRunScriptAudit>(selected.LastRun).Steps)
                .Warnings.Select(static warning => warning.Code));
    }

    /// <summary>Every storage refusal remains typed and cannot return approved or partial source data.</summary>
    [Theory]
    [InlineData(UserScriptStoreFailure.InvalidName)]
    [InlineData(UserScriptStoreFailure.NameCaseConflict)]
    [InlineData(UserScriptStoreFailure.UnsafePath)]
    [InlineData(UserScriptStoreFailure.TooLarge)]
    [InlineData(UserScriptStoreFailure.NotFound)]
    [InlineData(UserScriptStoreFailure.HashMismatch)]
    [InlineData(UserScriptStoreFailure.InvalidApprovalDocument)]
    [InlineData(UserScriptStoreFailure.Unavailable)]
    public async Task StorageFailureCannotGrantApproval(UserScriptStoreFailure failure)
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal, failure);

        UserScriptCatalogResult listing = await catalog.ReadCatalogAsync([], CancellationToken.None);
        UserScriptLibraryResult import = await catalog.ImportAsync("imported.py", ImportSource("imported.py"), CancellationToken.None);
        UserScriptApprovalResult approval = await catalog.SetApprovalAsync(UiPortSamples.BaseHash, true, CancellationToken.None);

        UserScriptCatalogResult saved = await catalog.SaveGlobalsAsync(new([], 0), CancellationToken.None);
        UserScriptCatalogResult removed = await catalog.RemoveAsync(new("missing.py", UiPortSamples.BaseHash), CancellationToken.None);

        Assert.Equal(failure, Assert.IsType<UserScriptCatalogResult.Refused>(saved).Failure);
        Assert.Equal(failure, Assert.IsType<UserScriptCatalogResult.Refused>(removed).Failure);
        Assert.Equal(failure, Assert.IsType<UserScriptCatalogResult.Refused>(listing).Failure);
        Assert.Equal(failure, import.Failure);
        Assert.Empty(import.Bytes.ToArray());
        Assert.False(approval.Approved);
        Assert.Equal(failure, approval.Failure);
    }
}
