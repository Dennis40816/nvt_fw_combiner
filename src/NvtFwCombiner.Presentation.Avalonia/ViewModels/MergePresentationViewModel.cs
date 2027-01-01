using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.UserScripts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Owns Merge-page presentation state, commands, and workflow-specific lifetime.</summary>
internal sealed partial class MergePresentationViewModel : ObservableObject
{
    private readonly PresentationCompositionServices _compositionServices;
    private readonly IUserScriptRunPreparation? _scriptPreparation;
    private readonly Func<ShellTextResources> _textProvider;

    internal MergePresentationViewModel(
        PresentationCompositionServices compositionServices,
        Func<ShellTextResources> textProvider,
        MergeStateBindings stateBindings, ILocalFileStore localFiles, IUserScriptRunPreparation? scriptPreparation = null)
    {
        _compositionServices = compositionServices ?? throw new ArgumentNullException(nameof(compositionServices));
        _textProvider = textProvider ?? throw new ArgumentNullException(nameof(textProvider));
        _stateBindings = stateBindings ?? throw new ArgumentNullException(nameof(stateBindings));
        _localFiles = localFiles ?? throw new ArgumentNullException(nameof(localFiles));
        _scriptPreparation = scriptPreparation;
        Issues = new MergeIssuePresentationViewModel(this, () => _generalMergeDraft);
        InspectionLifecycles = new(NotifyCommandStateChanged, NormalMergeMode, AbCodeMergeMode, GeneralMergeMode);
        ToggleAbSameTpCommand = new AsyncRelayCommand(ToggleAbSameTpAsync);
        KeepTpAForAbSameTpCommand = CreateKeepTpCommand(CompositionAddressSpaceIds.TpAInput);
        KeepTpBForAbSameTpCommand = CreateKeepTpCommand(CompositionAddressSpaceIds.TpBInput);
        CancelAbSameTpConflictCommand = new RelayCommand(CloseAbSameTpConflict);
        ToggleAbDummyDpCommand = new AsyncRelayCommand(ToggleAbDummyDpAsync,
            () => CanChangeAbDummyDp && !IsAbDummyDpPromptOpen);
        ConfirmAbDummyDpCommand = new AsyncRelayCommand(ConfirmAbDummyDpAsync,
            () => CanChangeAbDummyDp && IsAbDummyDpPromptOpen);
        CancelAbDummyDpCommand = new RelayCommand(CancelAbDummyDp);
        AddGeneralMergeMappingCommand = new RelayCommand(AddGeneralMergeMapping);
        GeneralMergeMappings.CollectionChanged += (_, _) =>
        {
            foreach (GeneralMergeMappingViewModel row in GeneralMergeMappings)
            {
                row.IsSoleManualRow = GeneralMergeMappings.Count == 1 && row.SlotName is null;
            }
        };
        PreviewMergeCommand = new AsyncRelayCommand(() => RunMergeAsync(new RunDestination.Preview()), CanRunMerge);
        BuildMergeCommand = new AsyncRelayCommand(RequestBuildOutputDeliveryAsync, CanRunMerge);
    }

    public MergeIssuePresentationViewModel Issues { get; }

    /// <summary>Gets the current localized text used by Merge-only presentation.</summary>
    public ShellTextResources Text => _textProvider();

    internal void ApplyLanguageChanged()
    {
        ApplyDummyDpDisplayText();
        ApplyFirmwareSlotText();
        foreach (GeneralMergeMappingViewModel row in GeneralMergeMappings)
        {
            row.Text = Text;
        }
        Issues.RefreshRuleText();
        ApplyAbSameTpPresentation();
        InspectionLifecycles.ForEach(lifecycle => lifecycle.ApplyText(Text));
        RefreshMergeMemoryMapState(refreshAuthoring: false);
        OnPropertyChanged(nameof(Text));
        PublishFullContext();
    }
}
