// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.UserScripts;

/// <summary>Run preparation retains existing script values and collects complete, invocation-local consent.</summary>
public sealed class UserScriptRunPreparationTests
{
    /// <summary>All missing identities are returned together with code, subject and exact digest.</summary>
    [Fact]
    public async Task PreparationReturnsEveryMissingConsentTogether()
    {
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync();

        UserScriptRunPreparationResult.ConfirmationRequired result = Assert.IsType<UserScriptRunPreparationResult.ConfirmationRequired>(
            UserScriptRunPreparation.FromCatalog(snapshot, new()));

        Assert.Equal<UserScriptConfirmation>(
        [
            new("rule.script.approval-required", snapshot.Globals[0].Script.Name) { Sha256 = snapshot.Globals[0].Script.Sha256 },
            new("rule.script.approval-required", snapshot.Globals[1].Script.Name) { Sha256 = snapshot.Globals[1].Script.Sha256 },
        ], result.Confirmation.Confirmations);
        Assert.Equal(snapshot.Revision, result.Preparation.Revision);
        Assert.Equal<UserScriptInterpreter>(snapshot.Interpreters, result.Preparation.Interpreters);
        Assert.Equal(snapshot.Globals.Select(static global => global.Script), result.Preparation.Globals.Select(static step => step.Script));
        Assert.All(result.Preparation.Globals, static step =>
        {
            Assert.Equal(UserScriptLimits.DefaultTimeoutSeconds, step.TimeoutSeconds);
            Assert.Equal(UserScriptLanguage.Python, step.Language);
            Assert.Equal("{}", step.Parameters.GetRawText());
            Assert.Null(step.InputSlot);
        });
    }

    /// <summary>Partial consent omits only the allowed hash and a later attempt starts without consent.</summary>
    [Fact]
    public async Task ConsentAppliesOnlyToTheCurrentAttempt()
    {
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync();
        UserScriptRunPreparationResult.ConfirmationRequired partial = Assert.IsType<UserScriptRunPreparationResult.ConfirmationRequired>(
            UserScriptRunPreparation.FromCatalog(snapshot, new(snapshot.Revision, [snapshot.Globals[0].Script.Sha256])));
        _ = Assert.IsType<UserScriptRunPreparationResult.Ready>(UserScriptRunPreparation.FromCatalog(snapshot,
            new(snapshot.Revision, snapshot.Globals.Select(static global => global.Script.Sha256))));
        UserScriptRunPreparationResult.ConfirmationRequired next = Assert.IsType<UserScriptRunPreparationResult.ConfirmationRequired>(
            UserScriptRunPreparation.FromCatalog(snapshot, new()));

        Assert.Equal(snapshot.Globals[1].Script.Sha256, Assert.Single(partial.Confirmation.Confirmations).Sha256);
        Assert.Equal(2, next.Confirmation.Confirmations.Length);
    }

    /// <summary>One hash grant covers every imported name for those exact bytes.</summary>
    [Fact]
    public async Task ConsentUsesBytesRatherThanImportedNames()
    {
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync();
        UserScriptIdentity alias = new("alias.py", snapshot.Globals[0].Script.Sha256);
        snapshot = snapshot with
        {
            Entries = [snapshot.Entries[0], new(alias, UserScriptLanguage.Python, [])],
            Globals = [snapshot.Globals[0], new(alias)],
        };

        UserScriptRunPreparationResult.Ready result = Assert.IsType<UserScriptRunPreparationResult.Ready>(
            UserScriptRunPreparation.FromCatalog(snapshot, new(snapshot.Revision, [alias.Sha256])));

        Assert.Equal([snapshot.Globals[0].Script, alias], result.Preparation.Globals.Select(static step => step.Script));
    }

    /// <summary>A skipped global needs no consent and no interpreter, but stays in the ordered sequence for the audit.</summary>
    [Fact]
    public async Task SkippedGlobalsNeedNeitherConsentNorInterpreter()
    {
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync();
        UserScriptIdentity first = snapshot.Globals[0].Script;
        UserScriptIdentity second = snapshot.Globals[1].Script;

        UserScriptRunPreparationResult.ConfirmationRequired partial = Assert.IsType<UserScriptRunPreparationResult.ConfirmationRequired>(
            UserScriptRunPreparation.FromCatalog(snapshot, new(skippedScripts: [first])));
        UserScriptRunPreparationResult.Ready all = Assert.IsType<UserScriptRunPreparationResult.Ready>(
            UserScriptRunPreparation.FromCatalog(snapshot with { Interpreters = [] }, new(skippedScripts: [first, second])));
        UserScriptRunPreparationResult noInterpreter = UserScriptRunPreparation.FromCatalog(snapshot with { Interpreters = [] },
            new(skippedScripts: [first]));

        Assert.Equal(second.Sha256, Assert.Single(partial.Confirmation.Confirmations).Sha256);
        Assert.Equal([first, second], partial.Preparation.Globals.Select(static step => step.Script));
        Assert.Equal([first, second], all.Preparation.Globals.Select(static step => step.Script));
        Assert.Equal(UserScriptStoreFailure.InterpreterNotFound, Assert.IsType<UserScriptRunPreparationResult.Refused>(noInterpreter).Failure);
    }

    /// <summary>A skip is an exact name and hash identity: a changed hash or another name for the same bytes is not skipped.</summary>
    [Fact]
    public async Task SkipMatchesTheExactIdentityOnly()
    {
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync();
        UserScriptIdentity first = snapshot.Globals[0].Script;
        UserScriptIdentity changedHash = new(first.Name, new string('a', 64));
        UserScriptIdentity otherName = new("other-" + first.Name, first.Sha256);

        UserScriptRunPreparationResult.ConfirmationRequired result = Assert.IsType<UserScriptRunPreparationResult.ConfirmationRequired>(
            UserScriptRunPreparation.FromCatalog(snapshot, new(skippedScripts: [changedHash, otherName])));

        Assert.Equal(snapshot.Globals.Select(static global => global.Script.Sha256),
            result.Confirmation.Confirmations.Select(static item => item.Sha256));
    }

    /// <summary>A saved skip of different content needs a choice even when the new hash is allowed.</summary>
    [Fact]
    public async Task ChangedRuleSkipRequiresAChoiceBeforeConsent()
    {
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync();
        UserScriptIdentity first = snapshot.Globals[0].Script;
        UserScriptIdentity second = snapshot.Globals[1].Script;
        UserScriptRunPreparationResult.ConfirmationRequired result = Assert.IsType<UserScriptRunPreparationResult.ConfirmationRequired>(
            UserScriptRunPreparation.FromCatalog(snapshot, new(allowedScriptHashes: [first.Sha256],
                ruleSkips: [new(first.Name, new string('0', 64)), second])));

        Assert.Equal(first.Name, Assert.Single(result.Confirmation.Confirmations).Subject);
        Assert.Null(result.Preparation.Choices[0].Run);
        Assert.False(result.Preparation.Choices[1].Run);
    }

    /// <summary>The first diagnostic follows the saved rule even when this machine runs scripts in reverse order.</summary>
    [Fact]
    public async Task ChangedScriptsKeepRuleDiagnosticOrderAndCatalogExecutionOrder()
    {
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync();
        UserScriptIdentity first = snapshot.Globals[0].Script;
        UserScriptIdentity second = snapshot.Globals[1].Script;
        UserScriptRunPreparationResult.ConfirmationRequired result = Assert.IsType<UserScriptRunPreparationResult.ConfirmationRequired>(
            UserScriptRunPreparation.FromCatalog(snapshot, new(ruleSkips:
                [new(second.Name, first.Sha256), new(first.Name, second.Sha256)])));

        Assert.Equal(second, result.Preparation.FirstChangedScript);
        Assert.Equal([first, second], result.Preparation.Choices.Select(static choice => choice.Script));
        Assert.All(result.Preparation.Choices, static choice => Assert.Null(choice.Run));
    }

    /// <summary>The accepted request owns a copy of the skip identities for this run only.</summary>
    [Fact]
    public void AcceptedExecutionOwnsRunSkips()
    {
        UserScriptIdentity script = new("prepare.py", new string('a', 64));
        List<UserScriptIdentity> skips = [script];
        UserScriptRunPreparationRequest preparation = new(7, skippedScripts: skips);
        ActiveSessionSnapshot session = new(ExperienceIds.GeneralMerge,
            new("route", "fingerprint", null, default, default), true,
            "IC", "single", "map", [], [], [], null, null, []);
        AcceptedCompositionExecutionRequest request = new(session, new RunDestination.Loose(new OutputTarget.Automatic("output")), userScriptSettingsRevision: 7, skippedScripts: skips);
        skips.Clear();

        Assert.Equal(script, Assert.Single(request.SkippedScripts));
        Assert.Equal(script, Assert.Single(preparation.SkippedScripts));
        Assert.Empty(new AcceptedCompositionExecutionRequest(session, new RunDestination.Loose(new OutputTarget.Automatic("output"))).SkippedScripts);
    }

    /// <summary>A stale revision refuses preparation even when every hash is allowed.</summary>
    [Fact]
    public async Task StaleRevisionCannotBeConfirmed()
    {
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync();
        UserScriptRunPreparationResult result = UserScriptRunPreparation.FromCatalog(snapshot,
            new(snapshot.Revision + 1, snapshot.Globals.Select(static global => global.Script.Sha256)));

        Assert.Equal(UserScriptStoreFailure.StaleRevision, Assert.IsType<UserScriptRunPreparationResult.Refused>(result).Failure);
    }

    /// <summary>Automatic selection fails closed when no interpreter of the script's language is known.</summary>
    [Fact]
    public async Task MissingAutomaticInterpreterRefusesPreparation()
    {
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync();
        UserScriptRunPreparationResult result = UserScriptRunPreparation.FromCatalog(snapshot with { Interpreters = [] }, new());

        Assert.Equal(UserScriptStoreFailure.InterpreterNotFound, Assert.IsType<UserScriptRunPreparationResult.Refused>(result).Failure);
    }

    /// <summary>An empty global list needs no consent and produces no sequence steps.</summary>
    [Fact]
    public async Task EmptyGlobalsAreReadyWithoutConsent()
    {
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync();
        UserScriptRunPreparationResult.Ready result = Assert.IsType<UserScriptRunPreparationResult.Ready>(
            UserScriptRunPreparation.FromCatalog(snapshot with { Globals = [] }, new()));

        Assert.Empty(result.Preparation.Globals);
    }

    /// <summary>The accepted request and preparation own normalized hashes without retaining a mutable grant list.</summary>
    [Fact]
    public void AcceptedExecutionOwnsRunConsentAndRevision()
    {
        List<string> hashes = [new('A', 64)];
        UserScriptRunPreparationRequest preparation = new(7, hashes);
        ActiveSessionSnapshot session = new(ExperienceIds.GeneralMerge,
            new("route", "fingerprint", null, default, default), true,
            "IC", "single", "map", [], [], [], null, null, []);
        AcceptedCompositionExecutionRequest request = new(session, new RunDestination.Loose(new OutputTarget.Automatic("output")),
            allowedScriptHashes: hashes, userScriptSettingsRevision: 7);
        hashes.Clear();

        Assert.Equal(new string('a', 64), Assert.Single(request.AllowedScriptHashes));
        Assert.True(request.AllowedScriptHashes.SetEquals(preparation.AllowedScriptHashes));
        Assert.Equal(preparation.ExpectedRevision, request.UserScriptSettingsRevision);
        Assert.Empty(new AcceptedCompositionExecutionRequest(session, new RunDestination.Loose(new OutputTarget.Automatic("output"))).AllowedScriptHashes);
    }

    /// <summary>Imported identities normalize an uppercase pin before it becomes a consent key.</summary>
    [Fact]
    public void ImportedScriptNormalizesUppercaseDigest()
    {
        UserScriptIdentity script = new("prepare.py", new string('A', 64));

        Assert.Equal(new string('a', 64), script.Sha256);
    }

    /// <summary>A full-length digest with a non-hex digit fails identity admission.</summary>
    [Fact]
    public void ImportedScriptRejectsNonHexDigest()
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() =>
            new UserScriptIdentity("prepare.py", new string('a', 63) + "g"));

        Assert.Equal(new ArgumentException("Script identity requires a SHA-256 hex digest.", "sha256").Message,
            error.Message);
    }

    /// <summary>Preparation retains the existing exact-hash admission rules.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("not-a-sha256")]
    public void InvalidConsentHashIsRejected(string hash)
    {
        ArgumentNullException.ThrowIfNull(hash);
        _ = Assert.Throws<ArgumentException>(() => new UserScriptRunPreparationRequest(allowedScriptHashes: [hash]));
    }

    private static async Task<UserScriptCatalogSnapshot> SnapshotAsync()
    {
        FakeUserScriptCatalog catalog = new();
        return Assert.IsType<UserScriptCatalogResult.Ready>(await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken)).Snapshot;
    }
}
