using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class IcFileEditorTests
{
    /// <summary>Session publications update badges on the UI dispatcher and stop with the modal owner.</summary>
    [AvaloniaFact]
    public async Task SessionPublicationUpdatesBadgesWithoutReplacingDraftsAndUnsubscribes()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        await host.EditAsync();
        host.Session.QueueReload(new IcFileStateSnapshot(
            [new IcFileState("demo", "ic/demo.yaml", IcFileOrigin.Override,
                [new IcFileValueChange("size-0", IcFileOrigin.Override,
                    new IcFileLocation("override.yaml", 1, 1), new RuleValue.Number(4096), new RuleValue.Number(8192))])], []));
        _ = await Task.Run(async () => await host.Session.ReloadAsync(TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken);
        host.Layout();
        Assert.True(Assert.Single(host.Model.Files).IsModified);
        Assert.True(host.Model.Fields["size-0"].StoredModified);
        Assert.Equal("0x002000", host.Model.Fields["size-0"].Draft);
        Assert.Equal("Update size", host.Model.Reason);
        Assert.True(host.Model.CanReload);
        Assert.False(host.Model.CanSave);
        host.Model.Reason = "Continue drafting";
        await host.Model.PendingValidation;
        Assert.True(host.Model.CanReload);
        Assert.False(host.Model.CanSave);
        IReadOnlyList<IcEditorFile> last = host.Model.Files;
        host.Window.Close();
        host.Session.QueueReload(new IcFileStateSnapshot([], []));
        _ = await host.Session.ReloadAsync(TestContext.Current.CancellationToken);
        host.Layout();
        Assert.Same(last, host.Model.Files);
    }

    /// <summary>Replacement source identity is stale even when its visible metadata is unchanged.</summary>
    [AvaloniaFact]
    public async Task NewSourcePublicationStaysStaleAcrossLanguageAndDiscard()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        await host.EditAsync();
        host.Session.QueueReload(host.Session.Current with
        {
            Files = [.. host.Session.Current.Files.Select(static file => file.IcId == "demo" ? file with { } : file)],
        });
        _ = await host.Session.ReloadAsync(TestContext.Current.CancellationToken);
        host.Layout();
        Assert.True(host.Model.CanReload);
        host.Model.ChangeLanguage(true);
        await host.Model.PendingValidation;
        Assert.Equal("0x002000", host.Model.Fields["size-0"].Draft);
        Assert.Equal("Update size", host.Model.Reason);
        Assert.True(host.Model.CanReload);
        Assert.False(host.Model.CanSave);
        host.Model.DiscardCommand.Execute(null);
        Assert.True(host.Model.CanReload);
        Assert.False(host.Model.HasEdits);
        await host.Model.ReloadCommand.ExecuteAsync(null);
        Assert.False(host.Model.CanReload);
    }

    /// <summary>Discard before the posted publication runs keeps the document stale.</summary>
    [AvaloniaFact]
    public async Task DiscardBeforeThePostedPublicationKeepsTheDocumentStale()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        await host.EditAsync();
        host.Session.QueueReload(host.Session.Current with
        {
            Files = [.. host.Session.Current.Files.Select(static file => file.IcId == "demo" ? file with { } : file)],
        });
        _ = await host.Session.ReloadAsync(TestContext.Current.CancellationToken);
        host.Model.DiscardCommand.Execute(null);
        host.Layout();
        Assert.True(host.Model.CanReload);
        await host.EditAsync();
        Assert.False(host.Model.CanSave);
    }

    /// <summary>An older adapter result is ignored even when the adapter completes after cancellation.</summary>
    [AvaloniaFact]
    public async Task LatestValidationWinsAndCancelsTheOlderRequest()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        var firstStarted = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = new TaskCompletionSource<IcFileEditResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var second = new TaskCompletionSource<IcFileEditResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        host.Port.ValidationHandler = token =>
        {
            if (++calls == 1)
            {
                firstStarted.SetResult(token);
                return first.Task;
            }
            secondStarted.SetResult();
            return second.Task;
        };
        host.Model.Fields["size-0"].Draft = "8192";
        host.Model.Reason = "First reason";
        CancellationToken oldToken = await firstStarted.Task;
        Task older = host.Model.PendingValidation;
        host.Model.Reason = "New reason";
        Assert.True(oldToken.IsCancellationRequested);
        await secondStarted.Task;
        second.SetResult(new IcFileEditResult.Valid());
        await host.Model.PendingValidation;
        Assert.True(host.Model.CanSave);
        first.SetResult(Refusal("Invalid"));
        await older;
        Assert.Empty(host.Model.Issues);
        Assert.True(host.Model.CanSave);
    }

    /// <summary>Read-only fields retain their reason in tooltips and accessibility names.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReadOnlyReasonAndUnknownKeysAreDisplayed(bool chinese)
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync(chinese: chinese);
        await host.OpenAsync();
        TextBox input = Assert.IsType<TextBox>(host.Field("size-1"));
        Assert.True(input.IsReadOnly);
        string reason = host.Model.Fields["size-1"].ReadOnlyReason;
        Assert.Contains(reason, input.GetValue(AutomationProperties.NameProperty), StringComparison.Ordinal);
        Assert.Contains(reason, Assert.IsType<string>(ToolTip.GetTip(input)), StringComparison.Ordinal);
        Assert.Equal("future.label", host.Model.Text.Label("future.label"));
        Assert.Equal("future.code", host.Model.Text.Message(UiPortSamples.Message("future.code")));
    }

    /// <summary>Control kind creates typed text, flag and numeric edits without another validator.</summary>
    [AvaloniaFact]
    public async Task TextAndFlagControlsPreserveTypesAndShareTheReason()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        host.Port.DocumentProjection = document => document with
        {
            Fields =
            [
                document.Fields[0] with { Kind = IcFileFieldKind.Text, Value = new RuleValue.Text("old"), AllowedValues = [] },
                document.Fields[1] with
                {
                    Kind = IcFileFieldKind.Flag, Value = new RuleValue.Flag(false), AllowedValues = [],
                    Target = document.Fields[0].Target, ReadOnlyReason = null,
                },
            ],
        };
        host.Port.ValidationResult = new IcFileEditResult.Valid();
        await host.OpenAsync();
        Assert.IsType<TextBox>(host.Field("size-0")).Text = "new";
        Assert.IsType<CheckBox>(host.Field("size-1")).IsChecked = true;
        host.Model.Reason = "One reason";
        await host.Model.PendingValidation;
        await host.Model.SaveCommand.ExecuteAsync(null);
        Assert.Equal(new RuleValue.Text("new"), host.Port.SavedEdits[0].Value);
        Assert.Equal(new RuleValue.Flag(true), host.Port.SavedEdits[1].Value);
        Assert.All(host.Port.SavedEdits, edit => Assert.Equal("One reason", edit.Reason));
    }

    /// <summary>Vertical tab contents also virtualize a 500-field tree.</summary>
    [AvaloniaFact]
    public async Task FiveHundredTabFieldsRenderAndAnOffscreenIssueReceivesFocus()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync(longList: true);
        host.Port.DocumentProjection = document => document with
        {
            Fields = [new IcFileField("group", "ic.field.fields", null, IcFileFieldKind.Group, [], null, null, document.Fields)],
        };
        await host.OpenAsync();
        Assert.Equal(500, Assert.Single(host.Model.Tabs).Rows.Count);
        host.Port.ValidationResult = new IcFileEditResult.Invalid(
            [new UiPortFieldIssue("size-498", UiPortSamples.Message("ic.change.SourceValidation"))]);
        host.Model.Fields["size-0"].Draft = "8192";
        host.Model.Reason = "Check last field";
        await host.Model.PendingValidation;
        host.Modal.FindControl<ListBox>("IssueList")!.SelectedIndex = 0;
        host.Layout();
        Assert.Same(host.Field("size-498"), host.Window.FocusManager!.GetFocusedElement());
    }
}
