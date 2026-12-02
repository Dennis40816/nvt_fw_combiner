using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class IcFileEditorTests
{
    /// <summary>Non-field validation refusals explain why the Save button is disabled.</summary>
    [AvaloniaTheory]
    [InlineData("CannotWrite")]
    [InlineData("NotFound")]
    [InlineData("Unavailable")]
    public async Task ValidationRefusalExplainsDisabledSave(string kind)
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        host.Port.ValidationResult = Refusal(kind);
        await host.EditAsync();
        Assert.False(host.Model.CanSave);
        Assert.Equal(host.Model.Text.SaveBlocked(kind == "NotFound" ? "BaseChanged" : kind), host.Model.SaveLabel);
        Assert.Equal("0x002000", host.Model.Fields["size-0"].Draft);
    }

    /// <summary>Reload replaces edits only after an opened receipt; a refusal preserves the draft.</summary>
    [AvaloniaFact]
    public async Task FailedReloadKeepsDraftAfterConfirmation()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        await host.EditAsync();
        host.Port.WriteResult = Refusal("BaseChanged");
        await host.Model.SaveCommand.ExecuteAsync(null);
        Assert.True(host.Model.CanReload);
        host.Port.OpenResult = new IcFileEditResult.Unavailable(UiPortSamples.Message("future.reload.refusal"));
        host.Model.ReloadCommand.Execute(null);
        Assert.True(host.Model.IsConfirmationOpen);
        await host.Model.ConfirmCommand.ExecuteAsync(null);
        Assert.Equal("0x002000", host.Model.Fields["size-0"].Draft);
        Assert.Equal("Update size", host.Model.Reason);
        Assert.True(host.Model.HasEdits);
        Assert.True(host.Model.CanReload);
        Assert.Contains("future.reload.refusal", host.Model.Status, StringComparison.Ordinal);
    }

    /// <summary>A base-change refusal before any document is opened still has a working reload action.</summary>
    [AvaloniaFact]
    public async Task InitialBaseChangeCanReloadTheRequestedFile()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        host.Port.OpenResult = Refusal("BaseChanged");
        await host.OpenAsync();
        Assert.Null(host.Model.OpenedIcId);
        Assert.True(host.Model.CanReload);
        host.Port.OpenResult = null;
        await host.Model.ReloadCommand.ExecuteAsync(null);
        Assert.Equal("demo", host.Model.OpenedIcId);
        Assert.False(host.Model.CanReload);
    }

    /// <summary>Number parsing marks a malformed scalar without applying firmware validation in the view.</summary>
    [AvaloniaFact]
    public async Task MalformedNumberMarksTheInputAndBlocksSave()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync(tree: true);
        await host.OpenAsync();
        await host.EditAsync("not-a-number");
        Assert.Equal(host.Model.Text.InvalidNumber, Assert.Single(host.Model.Issues).Message);
        Assert.True(host.Model.Fields["size-0"].HasIssue);
        Assert.False(host.Modal.FindControl<Button>("SaveButton")!.IsEffectivelyEnabled);
    }
}
