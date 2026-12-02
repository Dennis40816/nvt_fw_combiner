using Avalonia.Automation;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class IcFileEditorTests
{
    /// <summary>Table cells identify their row as well as the column in either language.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TableAccessibleNamesIncludeRowAndColumn(bool chinese)
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync(chinese: chinese, tree: true);
        await host.OpenAsync();
        string start = host.Model.Text.Label("ic.field.start");
        string end = host.Model.Text.Label("ic.field.end");
        Assert.StartsWith("tp-code · " + start, host.Field("size-0").GetValue(AutomationProperties.NameProperty), StringComparison.Ordinal);
        Assert.StartsWith("tp-code · " + end, host.Field("size-1").GetValue(AutomationProperties.NameProperty), StringComparison.Ordinal);
        Assert.StartsWith("customer-info · " + start, host.Field("size-3").GetValue(AutomationProperties.NameProperty), StringComparison.Ordinal);
    }

    /// <summary>Contract IO codes produce readable localized messages instead of raw keys.</summary>
    [Theory]
    [InlineData(false, "ic.write.access-denied", "Write access denied.")]
    [InlineData(true, "ic.write.access-denied", "沒有檔案寫入權限。")]
    [InlineData(false, "ic.write.disk-full", "Disk is full.")]
    [InlineData(true, "ic.write.disk-full", "磁碟空間不足。")]
    [InlineData(false, "ic.write.unavailable", "File cannot be written now.")]
    [InlineData(true, "ic.write.unavailable", "目前無法寫入檔案。")]
    [InlineData(false, "ic.file.unavailable", "File unavailable.")]
    [InlineData(true, "ic.file.unavailable", "檔案無法使用。")]
    public void ContractMessagesAreTranslated(bool chinese, string code, string expected)
    {
        Assert.Equal(expected, new IcEditorText(chinese).Message(UiPortSamples.Message(code)));
    }
}
