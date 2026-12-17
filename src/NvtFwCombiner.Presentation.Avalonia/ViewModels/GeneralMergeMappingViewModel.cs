namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Typed General Merge source-to-target fields for one shared mapping row.</summary>
internal sealed class GeneralMergeMappingViewModel : GeneralMappingRowViewModel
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

}
