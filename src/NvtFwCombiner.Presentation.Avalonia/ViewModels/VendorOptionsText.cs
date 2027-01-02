using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Application.VendorOptions;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Vendor section labels and typed port reasons.</summary>
internal sealed class VendorOptionsText(ShellLanguage language)
{
    private readonly ShellTextResources _text = ShellTextResources.For(language);
    public string Vendor => _text.Get("VendorLabel");
    public string None => _text.Get("VendorOptionsNone");
    public string FooterMethod => _text.Get("VendorOptionsFooterMethod");
    public string AppendFooter => _text.Get("VendorAppendFooter");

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
        return titleKey == VendorFooterOptionIds.TitleKey ? AppendFooter : titleKey;
    }

    internal string Unverified(string method)
    {
        return _text.Format("VendorUnverified", method);
    }

    internal string Message(UiPortMessage? message, string? vendor = null, string? setting = null)
    {
        return message is null ? string.Empty : message.Code switch
        {
            VendorOptionsIssueCodes.Unavailable => _text.Get("VendorUnavailable"),
            VendorOptionsIssueCodes.ReadOnly => _text.Get("VendorReadOnly"),
            VendorOptionsIssueCodes.MethodRequired => _text.Get("VendorMethodRequired"),
            VendorOptionsIssueCodes.UnknownChoice => _text.Get("VendorUnknownChoice"),
            VendorOptionsIssueCodes.UnknownVendor => _text.Get("VendorUnknownVendor"),
            VendorOptionsIssueCodes.UnknownSetting => _text.Get("VendorUnknownSetting"),
            _ => _text.Format("VendorProblem", vendor is null ? string.Empty :
                "\n" + vendor + (setting is null ? string.Empty : " · " + setting)),
        };
    }
}
