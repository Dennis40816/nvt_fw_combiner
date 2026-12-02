// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Complete-list validation refuses invalid edits before any settings or revision write.</summary>
public sealed partial class UserScriptCatalogTests
{
    /// <summary>Unrepresentable fractional and out-of-bound timeout values are rejected exactly.</summary>
    public static TheoryData<TimeSpan> InvalidStoredTimeouts =>
    [
        TimeSpan.MinValue,
        TimeSpan.FromSeconds(-1),
        TimeSpan.Zero,
        TimeSpan.FromTicks(TimeSpan.TicksPerSecond - 1),
        TimeSpan.FromTicks(TimeSpan.TicksPerSecond + 1),
        TimeSpan.FromSeconds(1.5),
        TimeSpan.FromSeconds(UserScriptLimits.MaximumTimeoutSeconds) + TimeSpan.FromTicks(1),
        TimeSpan.MaxValue,
    ];

    /// <summary>Fractional seconds cannot be rounded by a whole-second persisted document.</summary>
    [Theory]
    [MemberData(nameof(InvalidStoredTimeouts))]
    public async Task InvalidAndFractionalTimeoutsNeverWrite(TimeSpan timeout)
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(2);
        byte[] document = await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-globals.json"));
        ImmutableArray<UserScriptGlobalEntry> entries = [before.Globals[1], new(before.Globals[0].Script, timeout)];

        UserScriptCatalogResult result = await fixture.Catalog.SaveGlobalsAsync(new(entries, before.Revision), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.InvalidTimeout, Assert.IsType<UserScriptCatalogResult.Refused>(result).Failure);
        AssertUnchanged(before, await fixture.ReadAsync());
        Assert.Equal(document, await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-globals.json")));
    }

    /// <summary>Invalid lists, versions and interpreter selections preserve the complete existing document.</summary>
    [Theory]
    [InlineData("duplicate", UserScriptStoreFailure.DuplicateScript)]
    [InlineData("missing", UserScriptStoreFailure.NotFound)]
    [InlineData("unknown", UserScriptStoreFailure.InterpreterNotFound)]
    [InlineData("path", UserScriptStoreFailure.InterpreterNotFound)]
    [InlineData("language", UserScriptStoreFailure.InterpreterLanguageMismatch)]
    [InlineData("default", UserScriptStoreFailure.InvalidGlobals)]
    [InlineData("null-entry", UserScriptStoreFailure.InvalidGlobals)]
    [InlineData("null-script", UserScriptStoreFailure.InvalidGlobals)]
    public async Task InvalidCompleteListNeverWrites(string scenario, UserScriptStoreFailure failure)
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(2);
        byte[] document = await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-globals.json"));

        UserScriptCatalogResult result = await fixture.Catalog.SaveGlobalsAsync(InvalidEdit(scenario, before), TestContext.Current.CancellationToken);

        Assert.Equal(failure, Assert.IsType<UserScriptCatalogResult.Refused>(result).Failure);
        AssertUnchanged(before, await fixture.ReadAsync());
        Assert.Equal(document, await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-globals.json")));
    }

    /// <summary>Two adapters on the same folder serialize saves and reject an earlier revision.</summary>
    [Fact]
    public async Task IndependentInstancesRefuseStaleGlobalEdits()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(2);
        UserScriptCatalog second = fixture.CreateCatalog();
        UserScriptCatalogSnapshot current = Assert.IsType<UserScriptCatalogResult.Ready>(await second.SaveGlobalsAsync(
            new([before.Globals[1]], before.Revision), TestContext.Current.CancellationToken)).Snapshot;

        UserScriptCatalogResult rejected = await fixture.Catalog.SaveGlobalsAsync(new([], before.Revision), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.StaleRevision, Assert.IsType<UserScriptCatalogResult.Refused>(rejected).Failure);
        AssertUnchanged(current, await fixture.ReadAsync());
    }

    /// <summary>Direct library writes in another owner instance invalidate a previously read edit.</summary>
    [Fact]
    public async Task IndependentLibraryMutationInvalidatesCatalogRevision()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(1);
        UserScriptLibrary external = new(fixture.Workspace.PathFor("user"), TimeProvider.System);
        string source = fixture.Workspace.Write("new.py", [9]);
        UserScriptLibraryResult imported = await external.ImportAsync("new.py", source, TestContext.Current.CancellationToken);

        UserScriptCatalogResult result = await fixture.Catalog.SaveGlobalsAsync(new([], before.Revision), TestContext.Current.CancellationToken);
        UserScriptCatalogSnapshot current = await ScriptCatalogFixture.ReadAsync(fixture.CreateCatalog());

        Assert.Null(imported.Failure);
        Assert.Equal(UserScriptStoreFailure.StaleRevision, Assert.IsType<UserScriptCatalogResult.Refused>(result).Failure);
        Assert.True(current.Revision > before.Revision);
        Assert.Equal<UserScriptGlobalEntry>(before.Globals, current.Globals);
    }

    /// <summary>Approval and revocation through the existing store persist increasing revisions across restarts.</summary>
    [Fact]
    public async Task IndependentApprovalMutationsNeverReuseRevision()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        UserScriptCatalogSnapshot before = await fixture.ReadAsync();
        UserScriptApprovalStore external = new(fixture.Workspace.PathFor("user"), TimeProvider.System);

        _ = await external.SetApprovalAsync(script.Sha256, true, TestContext.Current.CancellationToken);
        UserScriptCatalogSnapshot approved = await ScriptCatalogFixture.ReadAsync(fixture.CreateCatalog());
        _ = await external.SetApprovalAsync(script.Sha256, false, TestContext.Current.CancellationToken);
        UserScriptCatalogSnapshot revoked = await ScriptCatalogFixture.ReadAsync(fixture.CreateCatalog());
        UserScriptCatalogResult stale = await fixture.Catalog.SaveGlobalsAsync(new([], before.Revision), TestContext.Current.CancellationToken);

        Assert.True(approved.Revision > before.Revision);
        Assert.True(revoked.Revision > approved.Revision);
        Assert.False(Assert.Single(revoked.Entries).Approved);
        Assert.Equal(UserScriptStoreFailure.StaleRevision, Assert.IsType<UserScriptCatalogResult.Refused>(stale).Failure);
    }

    /// <summary>Cancellation returns typed refusals without changing the saved catalog.</summary>
    [Fact]
    public async Task PreCancelledWritesRefuseWithoutMutation()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(1);
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        UserScriptCatalogResult saved = await fixture.Catalog.SaveGlobalsAsync(new([], before.Revision), cancellation.Token);
        UserScriptCatalogResult removed = await fixture.Catalog.RemoveAsync(before.Entries[0].Script, cancellation.Token);

        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(saved).Failure);
        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(removed).Failure);
        AssertUnchanged(before, await fixture.ReadAsync());
    }

    /// <summary>Exact hashes sharing a name remain distinct ordered global steps.</summary>
    [Fact]
    public async Task DifferentHashesOfSameNameAreNotDuplicates()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity first = await fixture.ImportAsync();
        UserScriptIdentity second = await fixture.ImportAsync(marker: 2);
        UserScriptCatalogSnapshot before = await fixture.ReadAsync();
        ImmutableArray<UserScriptGlobalEntry> entries = [new(first), new(second)];

        UserScriptCatalogSnapshot saved = Assert.IsType<UserScriptCatalogResult.Ready>(await fixture.Catalog.SaveGlobalsAsync(
            new(entries, before.Revision), TestContext.Current.CancellationToken)).Snapshot;

        Assert.Equal<UserScriptGlobalEntry>(entries, saved.Globals);
    }

    private static UserScriptGlobalsEdit InvalidEdit(string scenario, UserScriptCatalogSnapshot before)
    {
        UserScriptIdentity script = before.Globals[0].Script;
        ImmutableArray<UserScriptGlobalEntry> entries = scenario switch
        {
            "duplicate" => [before.Globals[0], before.Globals[0]],
            "missing" => [before.Globals[1], new(new UserScriptIdentity(script.Name, new string('a', 64)))],
            "unknown" => [new(script, null, new UserScriptInterpreterId("unknown"))],
            "path" => [new(script, null, new UserScriptInterpreterId("/untrusted/python"))],
            "language" => [new(script, null, before.Interpreters[1].Id)],
            "default" => default,
            "null-entry" => [before.Globals[0], null!],
            "null-script" => [before.Globals[0], new(null!)],
            _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
        };
        return new(entries, before.Revision);
    }

    private static void AssertUnchanged(UserScriptCatalogSnapshot before, UserScriptCatalogSnapshot after)
    {
        Assert.Equal(before.Revision, after.Revision);
        Assert.Equal<UserScriptGlobalEntry>(before.Globals, after.Globals);
        Assert.Equal<UserScriptCatalogEntry>(before.Entries, after.Entries);
        Assert.Equal<UserScriptInterpreter>(before.Interpreters, after.Interpreters);
        Assert.True(before.SkippedGlobals.SetEquals(after.SkippedGlobals));
        Assert.Equal(before.LastRun, after.LastRun);
    }
}
