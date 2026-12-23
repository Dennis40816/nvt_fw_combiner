using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.InputInspection;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Typed General Merge source-to-target fields for one shared mapping row.</summary>
internal sealed partial class GeneralMergeMappingViewModel : GeneralMappingRowViewModel
{
    internal string? SlotName { get; set; }
    internal bool HasCopy => HasFile || SlotName is not null;
    internal bool NeedsSlotFile => SlotName is not null && !HasFile;
    public override string DisplayName => NeedsSlotFile ? SlotName! : base.DisplayName;

    public GeneralMergeMappingViewModel(
        string mappingId,
        int index,
        ShellTextResources? text = null)
        : base(mappingId, index, "No source BIN selected", text)
    {
    }

    /// <summary>The footer of this row's file, the IC it was read for and the text that renders it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFooterFacts), nameof(FooterFacts))]
    internal partial (string IcId, VendorFooterParseResult Fields, string Algorithm, ShellTextResources Text)? Footer
    { get; set; }

    public bool HasFooterFacts => Footer is not null;

    public IReadOnlyList<FirmwareSlotFactViewModel> FooterFacts => Footer is { } footer
        ? UiCompositionRunner.CreateFooterFacts(footer.Fields, footer.Algorithm, footer.Text) : [];

    internal override void InvalidateFileInspection()
    {
        base.InvalidateFileInspection();
        Footer = null;
    }
}
