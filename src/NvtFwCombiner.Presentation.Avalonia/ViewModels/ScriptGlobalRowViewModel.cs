using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>A receipt-backed row with a separate timeout draft retained after refusals.</summary>
internal sealed partial class ScriptGlobalRowViewModel(
    UserScriptGlobalEntry entry, UserScriptCatalogEntry catalogEntry, int order, ScriptSettingsViewModel owner) : ObservableObject
{
    public UserScriptGlobalEntry Entry { get; } = entry;
    public UserScriptCatalogEntry CatalogEntry { get; } = catalogEntry;
    public ScriptSettingsViewModel Owner { get; } = owner;
    public ScriptTextResources Text => Owner.Text;
    public int Order { get; } = order;
    public string Name => Entry.Script.Name;
    public string Detail => $"{CatalogEntry.Language} · {Entry.Script.Sha256[..12]}";
    public string Badge => CatalogEntry.Approved ? Text.Allowed : Text.Asks;
    public bool NeedsApproval => !CatalogEntry.Approved;
    public string SavedTimeout { get; } = (entry.Timeout?.TotalSeconds ?? UserScriptLimits.DefaultTimeoutSeconds)
        .ToString(CultureInfo.InvariantCulture);
    public string TimeoutName => $"{Text.Timeout} · {Name}";
    public string RemoveName => $"{Text.Remove} · {Name}";
    public string DragName => $"{Text.Drag} · {Name}";

    [ObservableProperty]
    public partial string TimeoutText { get; set; } = string.Empty;

    partial void OnTimeoutTextChanged(string value)
    {
        if (value == SavedTimeout) { Owner.ForgetTimeoutFailure(Name); }
    }

    internal void RefreshText()
    {
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(Badge));
        OnPropertyChanged(nameof(TimeoutName));
        OnPropertyChanged(nameof(RemoveName));
        OnPropertyChanged(nameof(DragName));
    }
}
