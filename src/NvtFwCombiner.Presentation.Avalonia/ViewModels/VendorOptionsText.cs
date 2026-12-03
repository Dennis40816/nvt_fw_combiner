using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Vendor section labels and typed port reasons, separate from shell text.</summary>
internal sealed class VendorOptionsText(ShellLanguage language)
{
    public string Vendor => Pick("Vendor", "廠商");
    public string None => Pick("None", "無");
    public string FooterMethod => Pick("Footer method", "Footer 方法");

    internal string Group(VendorKind kind)
    {
        return kind switch
        {
            VendorKind.PanelMaker => Pick("Panel maker", "面板廠"),
            VendorKind.Tier1 => "Tier 1",
            VendorKind.Oem => Pick("OEM", "車廠"),
            _ => kind.ToString(),
        };
    }

    internal string Capability(string titleKey)
    {
        return titleKey == VendorFooterOptionIds.TitleKey ? Pick("Append footer", "附加 footer") : titleKey;
    }

    internal string Unverified(string method)
    {
        return Pick($"Ready · {method} not yet matched to a real sample", $"可繼續 · {method} 尚未對過真實樣本");
    }

    internal string Message(UiPortMessage? message)
    {
        if (message is null) { return string.Empty; }
        string text = message.Code switch
        {
            "vendor-options.unavailable" => Pick("Unavailable for the current IC and mode.", "目前的 IC 與模式無法使用。"),
            "vendor-options.read-only" => Pick("Read only", "唯讀"),
            "vendor-options.method-required" => Pick("Select a footer method.", "請選擇 Footer 方法。"),
            "vendor-options.unknown-choice" => Pick("The selected value is not available.", "無法使用所選的值。"),
            "vendor-options.unknown-vendor" => Pick("The selected vendor is not available.", "無法使用所選廠商。"),
            "vendor-options.unknown-setting" => Pick("The setting is not available.", "無法使用此設定。"),
            _ => message.Code,
        };
        return message.Arguments.Count == 0 ? text : text + " · " + string.Join(" · ",
            message.Arguments.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                .Select(static pair => pair.Key + ": " + RuleValueDisplay.Format(pair.Value)));
    }

    private string Pick(string english, string chinese)
    {
        return language == ShellLanguage.ChineseTraditional ? chinese : english;
    }
}
