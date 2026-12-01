// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Reusable C4 contract over existing library, approval, sequence and audit types.</summary>
public abstract partial class UserScriptCatalogContractTests : IDisposable
{
    /// <summary>Owns adapter-specific setup, source paths, dependency faults and cleanup.</summary>
    protected abstract IUserScriptCatalogContractFixture Fixture { get; }

    /// <summary>Creates synthetic source files and approval storage behind the adapter under test.</summary>
    protected IUserScriptCatalog Create(UiPortSample sample, UserScriptStoreFailure? refusal = null)
    {
        return Fixture.Create(sample, refusal);
    }

    /// <summary>Returns an importable source with the extension of the requested name; adapters supply a real path.</summary>
    protected string ImportSource(string name)
    {
        return Fixture.ImportSource(name);
    }

    /// <summary>Releases every catalog and source owned by this test instance.</summary>
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Releases managed fixture resources for derived contract suites.</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            Fixture.Dispose();
        }
    }

    /// <summary>Normal, empty and 500-row catalogs preserve exact declared identities.</summary>
    [Theory]
    [InlineData(UiPortSample.Normal, 2)]
    [InlineData(UiPortSample.Empty, 0)]
    [InlineData(UiPortSample.LongList, 500)]
    public async Task CatalogReturnsAllRowsWithoutGrantingApproval(UiPortSample sample, int count)
    {
        IUserScriptCatalog catalog = Create(sample);

        UserScriptCatalogSnapshot snapshot = await ReadAsync(catalog);

        Assert.Equal(count, snapshot.Entries.Length);
        Assert.Equal(count, snapshot.Globals.Length);
        Assert.Empty(snapshot.SkippedGlobals);
        Assert.All(snapshot.Entries, entry => Assert.True(UserScriptIdentity.IsValidSha256(entry.Script.Sha256)));
    }

    /// <summary>Import owns verified bytes and does not implicitly approve their content hash.</summary>
    [Theory]
    [InlineData("imported.py", UserScriptLanguage.Python)]
    [InlineData("imported.ps1", UserScriptLanguage.PowerShell)]
    public async Task ImportedSourceIsListedVerifiedAndUnapproved(string name, UserScriptLanguage language)
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Empty);

        UserScriptLibraryResult imported = await catalog.ImportAsync(name, ImportSource(name), CancellationToken.None);
        UserScriptIdentity identity = Assert.IsType<UserScriptIdentity>(imported.Identity);
        UserScriptLibraryResult read = await catalog.ReadAsync(identity, CancellationToken.None);
        UserScriptCatalogEntry entry = Assert.Single((await ReadAsync(catalog)).Entries);

        Assert.Null(imported.Failure);
        Assert.Equal(imported.Bytes.ToArray(), read.Bytes.ToArray());
        Assert.Equal(identity, entry.Script);
        Assert.Equal(language, entry.Language);
        Assert.False(entry.Approved);
        Assert.Empty(entry.UsedByRules);
    }

    /// <summary>A source of another language is refused before anything is imported.</summary>
    [Theory]
    [InlineData("imported.ps1", "other.py")]
    [InlineData("imported.py", "other.ps1")]
    public async Task MismatchedSourceExtensionIsRefused(string name, string other)
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Empty);

        UserScriptLibraryResult imported = await catalog.ImportAsync(name, ImportSource(other), CancellationToken.None);

        Assert.Equal(UserScriptStoreFailure.InvalidName, imported.Failure);
        Assert.Empty((await ReadAsync(catalog)).Entries);
    }

    /// <summary>Members of the existing library and approval ports keep throwing on cancellation.</summary>
    [Fact]
    public async Task InheritedMembersThrowOnCancellation()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);
        UserScriptIdentity script = before.Entries[0].Script;
        CancellationToken cancelled = new(canceled: true);

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await catalog.ImportAsync("imported.py", ImportSource("imported.py"), cancelled));
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await catalog.ReadAsync(script, cancelled));
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await catalog.ReadApprovalAsync(script.Sha256, cancelled));
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await catalog.SetApprovalAsync(script.Sha256, true, cancelled));
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await catalog.IsApprovedAsync(script.Sha256, cancelled));
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await catalog.ApproveAsync(script.Sha256, cancelled));

        UserScriptCatalogSnapshot after = await ReadAsync(catalog);
        Assert.Equal(before.Revision, after.Revision);
        Assert.Equal(before.Entries.Length, after.Entries.Length);
        Assert.False(after.Entries[0].Approved);
    }

    /// <summary>A malformed hash is a caller error, and the void approval port throws a storage failure.</summary>
    [Fact]
    public async Task ApprovalPortsThrowOnMalformedHashAndUnpersistedConsent()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        IUserScriptCatalog unavailable = Create(UiPortSample.Normal, UserScriptStoreFailure.Unavailable);

        _ = await Assert.ThrowsAsync<ArgumentException>(async () =>
            await catalog.ReadApprovalAsync("not-a-hash", CancellationToken.None));
        _ = await Assert.ThrowsAsync<ArgumentException>(async () =>
            await catalog.SetApprovalAsync("not-a-hash", true, CancellationToken.None));
        _ = await Assert.ThrowsAnyAsync<IOException>(async () =>
            await unavailable.ApproveAsync(UiPortSamples.BaseHash, CancellationToken.None));
    }

    /// <summary>The existing sequence returns the exact missing hash before any interpreter starts.</summary>
    [Fact]
    public async Task FirstRunNeedsExactHashConfirmationBeforeExecution()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptSequenceStep step = CreateExecutionStep(await ReadAsync(catalog));
        NoProcessHost host = new();
        UserScriptSequence sequence = new(host, catalog, catalog);
        UserScriptSequenceRequest request = new(UserScriptRuleKind.User, new ReadOnlyMemory<byte>([0]),
            [], [step], [], [], UiPortSamples.MapScriptBytesAsync, UiPortSamples.CreateScriptRequest);

        UserScriptSequenceResult result = await sequence.RunAsync(request, CancellationToken.None);

        Assert.Equal(UserScriptSequenceCode.ApprovalRequired, result.Code);
        Assert.Equal<string>([step.Script.Sha256], result.MissingApprovalHashes);
        Assert.Equal(0, host.Calls);
        Assert.Empty(result.OutputBytes.ToArray());
    }

    /// <summary>Single-run consent permits host admission without persisting approval or granting other hashes.</summary>
    [Fact]
    public async Task SingleRunConsentIsExactAndDoesNotPersist()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptSequenceStep step = CreateExecutionStep(await ReadAsync(catalog));
        NoProcessHost host = new();
        UserScriptSequence sequence = new(host, catalog, catalog);
        UserScriptSequenceRequest request = new(UserScriptRuleKind.User, new ReadOnlyMemory<byte>([0]),
            [], [step], [], [], UiPortSamples.MapScriptBytesAsync, UiPortSamples.CreateScriptRequest, allowedScriptHashes: [step.Script.Sha256]);

        UserScriptSequenceResult result = await sequence.RunAsync(request, CancellationToken.None);

        Assert.Equal(1, host.Calls);
        Assert.Equal(UserScriptSequenceCode.ScriptFailed, result.Code);
        Assert.Empty(result.MissingApprovalHashes);
        Assert.False((await catalog.ReadApprovalAsync(step.Script.Sha256, CancellationToken.None)).Approved);
    }

    /// <summary>Consent and revocation address one complete hash, never all versions sharing a name.</summary>
    [Fact]
    public async Task ConsentDoesNotCarryToChangedHashAndCanBeRevoked()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptIdentity identity = (await ReadAsync(catalog)).Entries[0].Script;

        UserScriptApprovalResult approved = await catalog.SetApprovalAsync(identity.Sha256, true, CancellationToken.None);
        UserScriptApprovalResult other = await catalog.ReadApprovalAsync(UiPortSamples.OtherHash, CancellationToken.None);
        UserScriptApprovalResult revoked = await catalog.SetApprovalAsync(identity.Sha256, false, CancellationToken.None);

        Assert.True(approved.Approved);
        Assert.Null(approved.Failure);
        Assert.False(other.Approved);
        Assert.False(revoked.Approved);
        Assert.False((await ReadAsync(catalog)).Entries[0].Approved);
    }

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

    /// <summary>An obsolete global hash cannot silently skip a changed source.</summary>
    [Fact]
    public async Task StaleSkipIdentityCannotSkipChangedGlobal()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptIdentity script = (await ReadAsync(catalog)).Globals[0].Script;

        UserScriptCatalogResult result = await catalog.ReadCatalogAsync(
            [new UserScriptIdentity(script.Name, UiPortSamples.OtherHash)], CancellationToken.None);

        UserScriptCatalogSnapshot selected = Assert.IsType<UserScriptCatalogResult.Ready>(result).Snapshot;
        Assert.DoesNotContain(script, selected.SkippedGlobals);
        Assert.Equal(script, selected.Globals[0].Script);
        Assert.Equal(new UserScriptIdentity(script.Name, UiPortSamples.OtherHash), Assert.Single(selected.SkippedGlobals));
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

    private static async Task<UserScriptCatalogSnapshot> ReadAsync(IUserScriptCatalog catalog)
    {
        return Assert.IsType<UserScriptCatalogResult.Ready>(await catalog.ReadCatalogAsync([], CancellationToken.None)).Snapshot;
    }

    private static UserScriptSequenceStep CreateExecutionStep(UserScriptCatalogSnapshot snapshot)
    {
        UserScriptGlobalEntry global = snapshot.Globals[0];
        using JsonDocument parameters = JsonDocument.Parse("{}");
        UserScriptLanguage language = snapshot.Entries.First(entry => entry.Script == global.Script).Language;
        return new UserScriptSequenceStep(global.Script, language, parameters.RootElement);
    }

    private sealed class NoProcessHost : IUserScriptHost
    {
        // The test's sequence is the sole synchronous writer.
        internal int Calls { get; private set; }

        public ValueTask<UserScriptOutcome> RunUserScriptAsync(UserScriptRequest request, CancellationToken cancellationToken)
        {
            Calls++;
            return ValueTask.FromResult(UserScriptOutcome.Unusable(request.Script,
                UserScriptFailureReason.NotConfigured, "Synthetic host cannot execute processes."));
        }
    }
}
