// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.UserScripts;

/// <summary>Run preparation retains existing script values and collects complete, invocation-local consent.</summary>
public sealed class UserScriptRunPreparationTests
{
    /// <summary>Unsupported retained slots are refused by the preparation owner before it can return consent.</summary>
    [Theory]
    [InlineData("input name", "other")]
    [InlineData("輸入", "other")]
    [InlineData("payload", "Payload")]
    [InlineData("long", "other")]
    public async Task UnsupportedInputsPrecedeConsent(string first, string second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        string firstId = first == "long" ? new string('a', 121) : first;
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync();

        UserScriptRunPreparationResult.UnsupportedInput result = Assert.IsType<UserScriptRunPreparationResult.UnsupportedInput>(
            UserScriptRunPreparation.FromCatalog(snapshot, new(inputSlots: [firstId, second])));

        Assert.Equal(first == "payload" ? second : firstId, result.BindingId);
    }

    /// <summary>Slot identity admission does not rewrite valid retained names.</summary>
    [Fact]
    public async Task SupportedInputNamesRemainUnchanged()
    {
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync();
        string[] slots = ["payload-1", "other_2"];
        UserScriptRunPreparationRequest request = new(inputSlots: slots);
        slots[0] = "changed";

        _ = Assert.IsType<UserScriptRunPreparationResult.ConfirmationRequired>(UserScriptRunPreparation.FromCatalog(snapshot, request));

        Assert.Equal(["payload-1", "other_2"], request.InputSlots);
    }

    /// <summary>All missing identities are returned together with code, subject and exact digest.</summary>
    [Fact]
    public async Task PreparationReturnsEveryMissingConsentTogether()
    {
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync();

        UserScriptRunPreparationResult.ConfirmationRequired result = Assert.IsType<UserScriptRunPreparationResult.ConfirmationRequired>(
            UserScriptRunPreparation.FromCatalog(snapshot, new()));

        Assert.Equal<RuleRunConfirmation>(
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
        ActiveSessionSnapshot session = new(ExperienceIds.GeneralMerge, default, default, "route", "fingerprint", true,
            "IC", "single", "map", [], [], [], null, null, []);
        AcceptedCompositionExecutionRequest request = new(session, new Dictionary<string, string>(), true,
            allowedScriptHashes: hashes, userScriptSettingsRevision: 7);
        hashes.Clear();

        Assert.Equal(new string('a', 64), Assert.Single(request.AllowedScriptHashes));
        Assert.True(request.AllowedScriptHashes.SetEquals(preparation.AllowedScriptHashes));
        Assert.Equal(preparation.ExpectedRevision, request.UserScriptSettingsRevision);
        Assert.Empty(new AcceptedCompositionExecutionRequest(session, new Dictionary<string, string>(), true).AllowedScriptHashes);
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
