using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Settings projects staged receipts without enabling scripts or changing imported versions.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed partial class ScriptSettingsTests
{
    /// <summary>Rejects fractional/out-of-range drafts; the accepted endpoints survive a catalog round trip.</summary>
    [AvaloniaTheory]
    [InlineData("1", true)]
    [InlineData("600", true)]
    [InlineData("0", false)]
    [InlineData("-1", false)]
    [InlineData("601", false)]
    [InlineData("1.5", false)]
    [InlineData("1.0", false)]
    [InlineData("", false)]
    [InlineData("invalid", false)]
    [InlineData("999999999999", false)]
    public async Task TimeoutBoundsUseWholeSecondsAndRetainRejectedDrafts(string draft, bool valid)
    {
        RecordingCatalog catalog = new();
        ScriptSettingsViewModel vm = Model(catalog);
        await vm.LoadCommand.ExecuteAsync(null);
        ScriptGlobalRowViewModel row = vm.Rows[0];
        UserScriptGlobalEntry[] before = [.. vm.Rows.Select(item => item.Entry)];
        row.TimeoutText = draft;
        await vm.CommitTimeoutAsync(row);

        // The old WIP resets refused text; these checks require a distinct draft and receipt state.
        Assert.Equal(draft, vm.Rows[0].TimeoutText);
        Assert.Equal(!valid, vm.HasError);
        Assert.False(vm.IsBusy);
        if (valid)
        {
            UserScriptGlobalsEdit edit = Assert.Single(catalog.Saves);
            Assert.Equal(before[0] with { Timeout = TimeSpan.FromSeconds(int.Parse(draft, System.Globalization.CultureInfo.InvariantCulture)) },
                edit.Entries[0]);
            Assert.Equal(before[1], edit.Entries[1]);
            Assert.Equal(0, edit.Revision);
            Assert.Equal((await SnapshotAsync(catalog)).Globals, vm.Rows.Select(item => item.Entry));
            Assert.Equal(1, vm.Revision);
        }
        else
        {
            Assert.Same(row, vm.Rows[0]);
            Assert.Equal(before, vm.Rows.Select(item => item.Entry));
            Assert.Equal(vm.Text.Failure(UserScriptStoreFailure.InvalidTimeout, row.Name, draft), vm.Notice);
            Assert.Equal(0, vm.Revision);

            // Escape restores the saved text, so the refusal of the dropped draft goes with it.
            row.TimeoutText = row.SavedTimeout;
            Assert.False(vm.HasError);
        }
    }

    /// <summary>A delayed write cannot publish candidate rows or accept a concurrent edit before its receipt.</summary>
    [AvaloniaFact]
    public async Task PendingSaveAdoptsOnlyItsSuccessfulReceipt()
    {
        RecordingCatalog catalog = new() { SaveGate = new TaskCompletionSource() };
        ScriptSettingsViewModel vm = Model(catalog);
        await vm.LoadCommand.ExecuteAsync(null);
        ScriptGlobalRowViewModel row = vm.Rows[0];
        row.TimeoutText = "120";
        Task save = vm.CommitTimeoutAsync(row);
        try
        {
            // Optimistic adoption would change the entry/revision before the adapter completes.
            Assert.True(vm.IsBusy);
            Assert.False(vm.CanEdit);
            Assert.Same(row, vm.Rows[0]);
            Assert.Null(row.Entry.Timeout);
            Assert.Equal(0, vm.Revision);
            await vm.RemoveGlobalAsync(row);
            _ = Assert.Single(catalog.Saves);
        }
        finally
        {
            catalog.SaveGate.SetResult();
            await save;
        }
        Assert.Equal((await SnapshotAsync(catalog)).Globals, vm.Rows.Select(item => item.Entry));
        Assert.Equal(TimeSpan.FromSeconds(120), vm.Rows[0].Entry.Timeout);
        Assert.Equal(1, vm.Revision);
        Assert.False(vm.HasNotice);
        Assert.True(vm.CanEdit);
    }

    /// <summary>Typed refusals and thrown storage failures keep both rows and drafts available for retry.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedSaveRetainsDraftAndCanRecover(bool throws)
    {
        RecordingCatalog catalog = new();
        ShellLanguage language = ShellLanguage.English;
        ScriptSettingsViewModel vm = new(catalog, () => ShellTextResources.For(language));
        await vm.LoadCommand.ExecuteAsync(null);
        ScriptGlobalRowViewModel row = vm.Rows[0];
        row.TimeoutText = "123";
        catalog.ThrowOnSave = throws;
        catalog.NextSaveFailure = throws ? null : UserScriptStoreFailure.Unavailable;
        await vm.CommitTimeoutAsync(row);

        // Re-adopting the old snapshot or rebuilding rows on language changes loses the user's input.
        Assert.Same(row, vm.Rows[0]);
        Assert.Equal("123", row.TimeoutText);
        Assert.Null(row.Entry.Timeout);
        Assert.Equal(0, vm.Revision);
        Assert.Equal(vm.Text.Failure(UserScriptStoreFailure.Unavailable), vm.Notice);
        language = ShellLanguage.ChineseTraditional;
        vm.RefreshText();
        Assert.Same(row, vm.Rows[0]);
        Assert.Equal("123", row.TimeoutText);
        Assert.Equal(vm.Text.Failure(UserScriptStoreFailure.Unavailable), vm.Notice);

        // Revisiting the page must also retain a failed draft after a successful catalog read.
        await vm.LoadCommand.ExecuteAsync(null);
        row = vm.Rows[0];
        Assert.Equal("123", row.TimeoutText);
        await vm.CommitTimeoutAsync(row);
        Assert.Equal(2, catalog.Saves.Count);
        Assert.Equal(TimeSpan.FromSeconds(123), vm.Rows[0].Entry.Timeout);
        Assert.False(vm.HasNotice);
        Assert.True(vm.CanEdit);
    }

    /// <summary>A read that fails after a failed save does not cost the user the typed timeout.</summary>
    [AvaloniaFact]
    public async Task FailedReadAfterFailedSaveKeepsDraftOnRetry()
    {
        RecordingCatalog catalog = new();
        ScriptSettingsViewModel vm = Model(catalog);
        await vm.LoadCommand.ExecuteAsync(null);
        vm.Rows[0].TimeoutText = "125";
        catalog.NextSaveFailure = UserScriptStoreFailure.Unavailable;
        await vm.CommitTimeoutAsync(vm.Rows[0]);
        catalog.NextReadFailure = UserScriptStoreFailure.Unavailable;
        await vm.LoadCommand.ExecuteAsync(null);
        Assert.True(vm.NeedsReload);

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.False(vm.NeedsReload);
        Assert.Equal("125", vm.Rows[0].TimeoutText);
    }

    /// <summary>Stale writes reload the latest list; a failed reload never claims that new data was adopted.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StaleRevisionReloadsOrOffersReadRecovery(bool reloadFails)
    {
        RecordingCatalog catalog = new();
        ScriptSettingsViewModel vm = Model(catalog);
        await vm.LoadCommand.ExecuteAsync(null);
        UserScriptCatalogSnapshot before = await SnapshotAsync(catalog.Inner);
        UserScriptCatalogResult external = await catalog.Inner.SaveGlobalsAsync(
            new([.. before.Globals.Reverse()], before.Revision), TestContext.Current.CancellationToken);
        UserScriptCatalogSnapshot latest = Assert.IsType<UserScriptCatalogResult.Ready>(external).Snapshot;
        ScriptGlobalRowViewModel row = vm.Rows[0];
        row.TimeoutText = "77";
        catalog.NextReadFailure = reloadFails ? UserScriptStoreFailure.Unavailable : null;
        int reads = catalog.Reads;
        await vm.CommitTimeoutAsync(row);

        // A stale refusal must perform a fresh read instead of displaying the submitted candidate.
        Assert.Equal(reads + 1, catalog.Reads);
        if (reloadFails)
        {
            Assert.Same(row, vm.Rows[0]);
            Assert.Equal("77", row.TimeoutText);
            Assert.Equal(0, vm.Revision);
            Assert.True(vm.NeedsReload);
            Assert.False(vm.CanEdit);
            Assert.Equal(vm.Text.Failure(UserScriptStoreFailure.Unavailable), vm.Notice);
            await vm.LoadCommand.ExecuteAsync(null);
        }
        else
        {
            Assert.Equal(vm.Text.StaleReloaded, vm.Notice);
            Assert.False(vm.HasError);
        }
        Assert.Equal(latest.Globals, vm.Rows.Select(item => item.Entry));
        Assert.Equal(latest.Revision, vm.Revision);
        Assert.False(vm.NeedsReload);
        Assert.True(vm.CanEdit);
        Assert.DoesNotContain(vm.Rows, item => item.TimeoutText == "77");
    }

    /// <summary>Removal changes globals only, import uses the new revision, and row interpreter overrides survive edits.</summary>
    [AvaloniaFact]
    public async Task GlobalEditsPreserveLibraryPermissionsAndInterpreterIdentities()
    {
        RecordingCatalog catalog = new();
        UserScriptCatalogSnapshot initial = await SnapshotAsync(catalog.Inner);
        UserScriptGlobalEntry configured = initial.Globals[0] with { Interpreter = initial.Interpreters[0].Id };
        _ = await catalog.Inner.SaveGlobalsAsync(new(initial.Globals.SetItem(0, configured), initial.Revision),
            TestContext.Current.CancellationToken);
        ScriptSettingsViewModel vm = Model(catalog);
        await vm.LoadCommand.ExecuteAsync(null);
        vm.Rows[0].TimeoutText = "120";
        await vm.CommitTimeoutAsync(vm.Rows[0]);
        await vm.MoveAsync(vm.Rows[0], 1);

        // The old language selector rewrites every row; ordinary edits must preserve each exact ID.
        Assert.Equal([initial.Globals[1], configured with { Timeout = TimeSpan.FromSeconds(120) }],
            vm.Rows.Select(row => row.Entry));
        ScriptGlobalRowViewModel removed = vm.Rows[1];
        Assert.NotEmpty(removed.CatalogEntry.UsedByRules);
        await vm.RemoveGlobalAsync(removed);
        UserScriptCatalogSnapshot afterRemoval = await SnapshotAsync(catalog);
        _ = Assert.Single(vm.Rows);
        Assert.Equal(0, catalog.LibraryRemovals);
        Assert.Contains(afterRemoval.Entries, entry => entry.Script == removed.Entry.Script);
        Assert.Equal(initial.Entries, afterRemoval.Entries);

        await vm.ImportAsync("added.ps1", "import.ps1");
        Assert.Equal(afterRemoval.Revision + 1, catalog.Saves[^1].Revision);
        Assert.Equal("added.ps1", vm.Rows[^1].Name);
        Assert.False(vm.Rows[^1].CatalogEntry.Approved);
        Assert.Equal((await SnapshotAsync(catalog)).Globals, vm.Rows.Select(row => row.Entry));
        Assert.NotNull(catalog.LastSkipSet);
        Assert.Empty(catalog.LastSkipSet);
    }

    /// <summary>A failed import/add or remove retains the current list and unrelated draft for a later retry.</summary>
    [AvaloniaFact]
    public async Task FailedImportAndRemovalKeepGlobalRowsAndDrafts()
    {
        RecordingCatalog catalog = new();
        ScriptSettingsViewModel vm = Model(catalog);
        await vm.LoadCommand.ExecuteAsync(null);
        UserScriptGlobalEntry[] before = [.. vm.Rows.Select(row => row.Entry)];
        vm.Rows[0].TimeoutText = "pending";
        await vm.ImportAsync("missing.py", "missing.py");
        Assert.Equal(before, vm.Rows.Select(row => row.Entry));
        Assert.Equal("pending", vm.Rows[0].TimeoutText);
        catalog.NextSaveFailure = UserScriptStoreFailure.Unavailable;
        await vm.ImportAsync("added.py", "import.py");
        // Import may succeed while adding the global fails; never pretend that the new row was saved.
        Assert.Equal(before, vm.Rows.Select(row => row.Entry));
        Assert.Equal("pending", vm.Rows[0].TimeoutText);
        Assert.True(vm.HasError);
        await vm.ImportAsync("added.py", "import.py");
        Assert.Equal("added.py", vm.Rows[^1].Name);
        catalog.NextSaveFailure = UserScriptStoreFailure.Unavailable;
        await vm.RemoveGlobalAsync(vm.Rows[^1]);
        Assert.Equal("added.py", vm.Rows[^1].Name);
        Assert.Equal("pending", vm.Rows[0].TimeoutText);
        await vm.RemoveGlobalAsync(vm.Rows[^1]);
        Assert.Equal(before, vm.Rows.Select(row => row.Entry));
        Assert.Equal(0, catalog.LibraryRemovals);
    }

    /// <summary>Every typed failure has English and Traditional Chinese copy, with unknown codes left visible.</summary>
    [Fact]
    public void FailureCodesHaveBilingualMessages()
    {
        ScriptTextResources english = new(ShellLanguage.English);
        ScriptTextResources chinese = new(ShellLanguage.ChineseTraditional);
        foreach (UserScriptStoreFailure failure in Enum.GetValues<UserScriptStoreFailure>())
        {
            // Missing resource mappings otherwise fall back to an untranslated enum name.
            Assert.NotEqual(failure.ToString(), english.Failure(failure));
            Assert.NotEqual(english.Failure(failure), chinese.Failure(failure));
        }
        Assert.Equal("999", english.Failure((UserScriptStoreFailure)999));
        Assert.Equal("999", chinese.Failure((UserScriptStoreFailure)999));
    }
}
