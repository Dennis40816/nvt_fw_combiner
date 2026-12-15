using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Vendor section labels and typed port reasons.</summary>
internal sealed class VendorOptionsText(ShellLanguage language)
{
    private readonly ShellTextResources _text = ShellTextResources.For(language);
    public string Vendor => _text.Get("VendorLabel");
    public string None => _text.Get("VendorOptionsNone");
    public string FooterMethod => _text.Get("VendorOptionsFooterMethod");

    internal string Group(VendorKind kind)
    {
        return kind switch
        {
            VendorKind.PanelMaker => _text.Get("VendorKindPanelMaker"),
            VendorKind.Tier1 => _text.Get("VendorKindTier1"),
            VendorKind.Oem => _text.Get("VendorKindOem"),
            _ => kind.ToString(),
        };
    }

    internal string Capability(string titleKey)
    {
        return titleKey == VendorFooterOptionIds.TitleKey ? _text.Get("VendorAppendFooter") : titleKey;
    }

    internal string Unverified(string method)
    {
        return _text.Format("VendorUnverified", method);
    }

    internal string Message(UiPortMessage? message)
    {
        if (message is null) { return string.Empty; }
        string text = message.Code switch
        {
            "vendor-options.unavailable" => _text.Get("VendorUnavailable"),
            "vendor-options.read-only" => _text.Get("VendorReadOnly"),
            "vendor-options.method-required" => _text.Get("VendorMethodRequired"),
            "vendor-options.unknown-choice" => _text.Get("VendorUnknownChoice"),
            "vendor-options.unknown-vendor" => _text.Get("VendorUnknownVendor"),
            "vendor-options.unknown-setting" => _text.Get("VendorUnknownSetting"),
            _ => message.Code,
        };
        return message.Arguments.Count == 0 ? text : text + " · " + string.Join(" · ",
            message.Arguments.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                .Select(static pair => pair.Key + ": " + RuleValueDisplay.Format(pair.Value)));
    }
}
