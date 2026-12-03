using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>IC editor interactions through staged Application ports and linked contract fakes.</summary>
public sealed partial class IcFileEditorTests
{
    /// <summary>Both optional ports are required before Settings exposes the feature.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void EntryRequiresBothPorts(bool state, bool editor)
    {
        PresentationHostServices source = PresentationTestHost.CreateServices("1.3.0");
        var services = new PresentationHostServices(source.Composition, source.FileReveal, source.SupportMatrix,
            source.SystemInformation, source.SystemDiagnosticsExporter, source.RawBinaryEditorFileSessions,
            source.CanonicalCatalogLoader, source.ExternalEnvironmentLoader, source.LocalFiles, source.LocalStateDirectory,
            null, null, null, icFileStateSession: state ? new FakeIcFileStateSession() : null,
            icFileEditor: editor ? new FakeIcFileEditor() : null);
        var shell = new MainWindowViewModel("1.3.0", "1.3.0", ShellLanguage.English, services);
        Assert.Equal(state && editor, shell.CanEditIcFiles);
        AssertEntryVisibility(shell, state && editor);
        if (!state || !editor)
        {
            Assert.Null(shell.IcFileEditor);
        }
        else
        {
            Assert.NotNull(shell.IcFileEditor);
            Assert.False(shell.IcFileEditor.IsOpen);
        }
    }

    /// <summary>Real choice editing creates one typed edit with the entered reason and saves.</summary>
    [AvaloniaFact]
    public async Task OpenEditAndSaveUsesTheTypedPort()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        Assert.Equal("demo", host.Model.OpenedIcId);
        Assert.False(host.Modal.FindControl<Button>("SaveButton")!.IsEffectivelyEnabled);
        await host.EditAsync();
        Assert.True(host.Model.Fields["size-0"].HasMark);
        Assert.True(host.Modal.FindControl<Button>("SaveButton")!.IsEffectivelyEnabled);
        await host.Model.SaveCommand.ExecuteAsync(null);
        Assert.Equal([new IcFileEdit("size-0", new RuleValue.Number(8192), "Update size")], host.Port.SavedEdits);
        Assert.False(host.Model.HasEdits);
        Assert.Equal(host.Model.Text.Saved, host.Model.Status);
        Assert.Equal("002000", host.Model.Fields["size-0"].Draft);
    }

    /// <summary>Numbers load as hex; bare input is hex too, and the same value typed another way is not a change.</summary>
    [AvaloniaTheory]
    [InlineData("001000", false)]
    [InlineData("1000", false)]
    [InlineData("0x1000", false)]
    [InlineData("4096", true)]
    [InlineData("2000", true)]
    [InlineData("0x", true)]
    [InlineData("-4096", true)]
    public async Task LoadedNumbersShowAsHexAndCompareByValue(string typed, bool changed)
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        Assert.Equal("001000", host.Model.Fields["size-0"].Draft);

        host.Model.Fields["size-0"].Draft = typed;

        Assert.Equal(changed, host.Model.Fields["size-0"].IsChanged);
        Assert.Equal(changed, host.Model.HasEdits);
    }

    /// <summary>The field shows one "0x": its own steps aside for a typed or pasted one, and takes over on leaving.</summary>
    [AvaloniaFact]
    public async Task NumericInputShowsOneHexPrefixAndKeepsUndo()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync(tree: true);
        await host.OpenAsync();
        TextBox input = Assert.IsType<TextBox>(host.Field("size-0"));
        IcEditorField field = host.Model.Fields["size-0"];
        TextBlock prefix = Assert.IsType<TextBlock>(input.InnerLeftContent);
        Assert.Equal("0x", prefix.Text);
        Assert.True(prefix.IsEffectivelyVisible);
        Assert.Equal("001000", input.Text);

        Assert.True(input.Focus());
        input.SelectAll();
        foreach (char typed in "0x2000")
        {
            host.Window.KeyTextInput(typed.ToString());
            host.Layout();
        }
        Assert.Equal("0x2000", input.Text);
        Assert.Equal(string.Empty, prefix.Text);
        Assert.Equal(new RuleValue.Number(8192), field.ParsedValue);
        Assert.True(input.CanUndo);
        host.Model.Reason = "Update size";
        await host.Model.PendingValidation;
        Assert.True(host.Model.CanSave);

        Assert.True(host.Field("size-1").Focus());
        host.Layout();
        // Only the spelling changed, so Save is still ready for the click that took the focus.
        Assert.True(host.Model.CanSave);
        Assert.Equal("2000", input.Text);
        Assert.Equal("0x", prefix.Text);
        Assert.Equal(new RuleValue.Number(8192), field.ParsedValue);

        // Text that is not a number is left as the user typed it.
        Assert.True(input.Focus());
        input.Text = "0x0x1";
        host.Layout();
        Assert.True(host.Field("size-1").Focus());
        host.Layout();
        Assert.Equal("0x0x1", input.Text);
        Assert.Null(field.ParsedValue);

        input.Text = "0X1000";
        host.Layout();
        Assert.Equal(string.Empty, prefix.Text);
        Assert.False(field.IsChanged);

        // A negative number is not a hex digit string, so it stays decimal and has no prefix.
        input.Text = "-1";
        host.Layout();
        Assert.Equal(string.Empty, prefix.Text);
        Assert.Equal(new RuleValue.Number(-1), field.ParsedValue);
    }

    /// <summary>Canonical MissingReason prompts for a reason without marking the scalar invalid.</summary>
    [AvaloniaTheory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task BlankReasonBlocksSave(string reason)
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        await host.EditAsync(reason: reason);
        Assert.False(host.Model.CanSave);
        Assert.Equal(host.Model.Text.MissingReason, host.Model.SaveLabel);
        Assert.Empty(host.Model.Issues);
        Assert.False(host.Model.Fields["size-0"].HasIssue);
        Assert.False(host.Modal.FindControl<Button>("SaveButton")!.IsEffectivelyEnabled);
    }

    /// <summary>Canonical invalid edits are marked and the Issues selection focuses their actual input.</summary>
    [AvaloniaFact]
    public async Task InvalidEditBlocksSaveAndIssueFocusesField()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync(tree: true);
        await host.OpenAsync();
        await host.EditAsync("9000");
        _ = Assert.Single(host.Model.Issues);
        Assert.True(host.Model.Fields["size-0"].HasIssue);
        Assert.Equal(host.Model.Text.Errors(1), host.Model.SaveLabel);
        Assert.False(host.Modal.FindControl<Button>("SaveButton")!.IsEffectivelyEnabled);
        host.Modal.FindControl<ListBox>("IssueList")!.SelectedIndex = 0;
        host.Layout();
        Assert.Same(host.Field("size-0"), host.Window.FocusManager!.GetFocusedElement());
    }

    /// <summary>Each refused write leaves the original typed value and reason available.</summary>
    [AvaloniaTheory]
    [InlineData("Invalid")]
    [InlineData("BaseChanged")]
    [InlineData("CannotWrite")]
    [InlineData("NotFound")]
    [InlineData("Unavailable")]
    public async Task EveryWriteRefusalKeepsTheDraft(string kind)
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        await host.EditAsync();
        host.Port.WriteResult = Refusal(kind);
        await host.Model.SaveCommand.ExecuteAsync(null);
        Assert.True(host.Model.HasEdits);
        Assert.Equal("002000", host.Model.Fields["size-0"].Draft);
        Assert.Equal("Update size", host.Model.Reason);
        if (kind == "Invalid")
        {
            // The Issues panel is the visible state of a field refusal.
            _ = Assert.Single(host.Model.Issues);
            Assert.Empty(host.Model.Status);
        }
        else
        {
            Assert.Contains(host.Model.Text.Result(kind), host.Model.Status, StringComparison.Ordinal);
        }
        Assert.Equal(kind is "BaseChanged" or "NotFound", host.Model.CanReload);
        Assert.False(host.Model.CanSave);
    }

    /// <summary>Restore asks first, and per-field restore preserves another unsaved edit.</summary>
    [AvaloniaFact]
    public async Task RestoreUsesBothPortOperationsAndPreservesOtherDrafts()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync(tree: true);
        await host.OpenAsync();
        await host.EditAsync();
        await host.Model.SaveCommand.ExecuteAsync(null);
        host.Model.Fields["size-1"].Draft = "2000";
        host.Model.Reason = "Keep this draft";
        await host.Model.PendingValidation;
        Control input = host.Field("size-0");
        MenuItem restore = Assert.IsType<MenuItem>(Assert.Single(input.ContextMenu!.Items));
        await Assert.IsType<CommunityToolkit.Mvvm.Input.IAsyncRelayCommand>(restore.Command, exactMatch: false).ExecuteAsync(null);
        Assert.Equal("size-0", Assert.Single(host.Port.RestoredFields));
        Assert.Equal("001000", host.Model.Fields["size-0"].Draft);
        Assert.Equal("2000", host.Model.Fields["size-1"].Draft);
        Assert.Equal("Keep this draft", host.Model.Reason);
        host.Model.RestoreFileCommand.Execute(null);
        Assert.True(host.Model.IsConfirmationOpen);
        Assert.Equal(0, host.Port.RestoreFiles);
        await host.Model.ConfirmCommand.ExecuteAsync(null);
        Assert.Equal(1, host.Port.RestoreFiles);
        Assert.False(host.Model.HasEdits);
        Assert.Equal("001000", host.Model.Fields["size-0"].Draft);
    }

    /// <summary>Escape and the close icon both ask before discarding and Cancel retains input.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnsavedCloseRequiresConfirmation(bool escape)
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        await host.EditAsync();
        if (escape)
        {
            Assert.True(host.Field("size-0").Focus());
            host.Escape();
        }
        else
        {
            host.Click(host.Modal.FindControl<Button>("CloseButton")!);
        }
        Assert.True(host.Model.IsOpen);
        Assert.True(host.Model.IsConfirmationOpen);
        host.Layout();
        Assert.Same(host.Modal.FindControl<Button>("CancelButton"), host.Window.FocusManager!.GetFocusedElement());
        host.Model.CancelConfirmationCommand.Execute(null);
        Assert.True(host.Model.HasEdits);
        host.Model.CloseCommand.Execute(null);
        await host.Model.ConfirmCommand.ExecuteAsync(null);
        Assert.False(host.Model.IsOpen);
        Assert.False(host.Model.HasEdits);
    }

    /// <summary>All 500 ICs and root fields remain virtualized and search updates the visible list.</summary>
    [AvaloniaFact]
    public async Task FiveHundredFieldsAndFilesOpenWithoutRealizingTheWholeList()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync(longList: true);
        await host.OpenAsync();
        Assert.Equal(500, host.Model.Fields.Count);
        Assert.Equal(500, host.Model.Files.Count);
        Assert.InRange(host.Modal.GetVisualDescendants().OfType<IcEditorFieldControl>().Count(), 1, 40);
        ListBox files = host.Modal.FindControl<ListBox>("FileList")!;
        Assert.InRange(files.GetVisualDescendants().OfType<ListBoxItem>().Count(), 1, 100);
        host.Model.Search = "499";
        host.Layout();
        Assert.Equal("demo-499", Assert.Single(host.Model.Files).Id);
        ListBox roots = host.Modal.FindControl<ListBox>("RootList")!;
        roots.ScrollIntoView(host.Model.RootFields[499]);
        host.Layout();
        Assert.NotNull(host.Field("size-499"));
    }

    private static IcFileEditResult Refusal(string kind)
    {
        return kind switch
        {
            "Invalid" => new IcFileEditResult.Invalid([new UiPortFieldIssue("size-0", UiPortSamples.Message("ic.change.SourceValidation"))]),
            "BaseChanged" => new IcFileEditResult.BaseChanged(UiPortSamples.BaseHash, UiPortSamples.OtherHash),
            "CannotWrite" => new IcFileEditResult.CannotWrite(UiPortSamples.Message("ic.edit.cannot-write")),
            "NotFound" => new IcFileEditResult.NotFound(UiPortSamples.Message("ic.file.not-found")),
            "Unavailable" => new IcFileEditResult.Unavailable(UiPortSamples.Message("ic.edit.unavailable")),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }
}
