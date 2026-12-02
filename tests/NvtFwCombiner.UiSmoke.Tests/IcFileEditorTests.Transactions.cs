using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class IcFileEditorTests
{
    /// <summary>Every stale receipt blocks Save, offers Reload and keeps the complete draft.</summary>
    [AvaloniaTheory]
    [InlineData("save", "NotFound")]
    [InlineData("field", "NotFound")]
    [InlineData("file", "NotFound")]
    [InlineData("validate", "NotFound")]
    [InlineData("open", "NotFound")]
    [InlineData("reload", "NotFound")]
    [InlineData("save", "HashMismatch")]
    [InlineData("field", "HashMismatch")]
    [InlineData("file", "HashMismatch")]
    [InlineData("validate", "HashMismatch")]
    [InlineData("open", "HashMismatch")]
    [InlineData("reload", "HashMismatch")]
    [InlineData("save", "HashMismatchMessage")]
    [InlineData("field", "HashMismatchMessage")]
    [InlineData("file", "HashMismatchMessage")]
    [InlineData("validate", "HashMismatchMessage")]
    [InlineData("open", "HashMismatchMessage")]
    [InlineData("reload", "HashMismatchMessage")]
    public async Task StaleReceiptRequiresReloadWithoutLosingDraft(string operation, string kind)
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        await host.EditAsync();
        IcFileEditResult result = kind switch
        {
            "HashMismatch" => new IcFileEditResult.Invalid(
                [new UiPortFieldIssue("size-0", UiPortSamples.Message("ic.change.HashMismatch"))]),
            "HashMismatchMessage" => new IcFileEditResult.Unavailable(UiPortSamples.Message("ic.change.HashMismatch")),
            _ => Refusal(kind),
        };
        await RefuseOperationAsync(host, operation, result);
        Assert.True(host.Model.CanReload);
        Assert.False(host.Model.CanSave);
        Assert.Equal("0x002000", host.Model.Fields["size-0"].Draft);
        Assert.Equal("Retry reason", host.Model.Reason);
        host.Port.ValidationResult = null;
        host.Model.Reason = "Keep editing";
        await host.Model.PendingValidation;
        Assert.True(host.Model.CanReload);
        Assert.False(host.Model.CanSave);
    }

    /// <summary>A failed transaction cannot reuse a prior validation; a fresh draft can validate again.</summary>
    [AvaloniaTheory]
    [InlineData("save")]
    [InlineData("field")]
    [InlineData("file")]
    [InlineData("validate")]
    [InlineData("open")]
    [InlineData("reload")]
    public async Task FailedOperationRequiresFreshValidation(string operation)
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        await host.EditAsync();
        Assert.True(host.Model.CanSave);
        await RefuseOperationAsync(host, operation, Refusal("Unavailable"));
        Assert.False(host.Model.CanSave);
        Assert.Equal("0x002000", host.Model.Fields["size-0"].Draft);
        host.Port.ValidationResult = null;
        if (operation is "save" or "validate")
        {
            host.Model.Reason = "Validate this revision";
        }
        else
        {
            Assert.True(host.Model.IsValidating);
        }
        await host.Model.PendingValidation;
        Assert.True(host.Model.CanSave);
    }

    /// <summary>A refused session reload keeps the last-good draft even if Open could succeed.</summary>
    [AvaloniaFact]
    public async Task RefusedSessionReloadRetainsDraftAndRequiresRetry()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        await host.EditAsync();
        host.Session.QueueReload(host.Session.Current with
        {
            Problems = [new IcFileLoadProblem(new IcFileLocation("ic/demo.yaml", null, null),
                UiPortSamples.Message("ic.file.unavailable"))],
        });
        await host.Model.ReloadCommand.ExecuteAsync(null);
        await host.Model.ConfirmCommand.ExecuteAsync(null);
        Assert.Equal("0x002000", host.Model.Fields["size-0"].Draft);
        Assert.Equal("Update size", host.Model.Reason);
        Assert.False(host.Model.CanSave);
        Assert.True(host.Model.CanReload);
    }

    private static async Task RefuseOperationAsync(IcEditorTestHost host, string operation, IcFileEditResult result)
    {
        host.Model.Reason = "Retry reason";
        await host.Model.PendingValidation;
        host.Port.WriteResult = result;
        host.Port.OpenResult = result;
        host.Port.ValidationResult = result;
        switch (operation)
        {
            case "save":
                await host.Model.SaveCommand.ExecuteAsync(null);
                break;
            case "field":
                await host.Model.RestoreFieldAsync("size-0");
                break;
            case "file":
                host.Model.RestoreFileCommand.Execute(null);
                await host.Model.ConfirmCommand.ExecuteAsync(null);
                break;
            case "validate":
                host.Model.Reason = "Retry reason ";
                await host.Model.PendingValidation;
                host.Model.Reason = "Retry reason";
                await host.Model.PendingValidation;
                break;
            case "open":
                await host.Model.SelectFileAsync("other");
                await host.Model.ConfirmCommand.ExecuteAsync(null);
                break;
            case "reload":
                await host.Model.ReloadCommand.ExecuteAsync(null);
                await host.Model.ConfirmCommand.ExecuteAsync(null);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }
}
