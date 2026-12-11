using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class FirmwareSlotCard
{
    internal static readonly StyledProperty<ShellTextResources?> LabelsProperty =
        AvaloniaProperty.Register<FirmwareSlotCard, ShellTextResources?>(nameof(Labels));
    internal static readonly StyledProperty<FirmwareCardDisplay> DisplayProperty =
        AvaloniaProperty.Register<FirmwareSlotCard, FirmwareCardDisplay>(nameof(Display), new(null, null, ShellLanguage.English));
    private INotifyPropertyChanged? _observedContext;

    internal ShellTextResources? Labels
    {
        get => GetValue(LabelsProperty);
        set => SetValue(LabelsProperty, value);
    }
    internal FirmwareCardDisplay Display => GetValue(DisplayProperty);
    private string? SelectionId => Display.SelectionId;

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == DataContextProperty)
        {
            ObserveContext();
        }
        if (change.Property == DataContextProperty || change.Property == LabelsProperty)
        {
            RefreshDisplay();
        }
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ObserveContext();
        RefreshDisplay();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _observedContext?.PropertyChanged -= ContextChanged;
        _observedContext = null;
    }

    private void ObserveContext()
    {
        _observedContext?.PropertyChanged -= ContextChanged;
        _observedContext = DataContext as INotifyPropertyChanged;
        _observedContext?.PropertyChanged += ContextChanged;
    }

    private void ContextChanged(object? sender, PropertyChangedEventArgs e)
    {
        RefreshDisplay();
    }

    private void RefreshDisplay()
    {
        SetCurrentValue(DisplayProperty, new(DataContext as FirmwareSlotViewModel,
            DataContext as GeneralMergeMappingViewModel, Labels?.Language ?? ShellLanguage.English));
        if (this.FindControl<StackPanel>("SlotIdentity") is { } identity &&
            this.FindControl<Button>("SlotFileName") is { } fileName)
        {
            // A selected file sits under optional guidance. Typed states and CtrlRAM facts keep it under the header.
            int index = Display.HasFile && Display.IsOptionalGuidanceVisible && !Display.HasInputGuidanceFacts ? 3 : 1;
            if (identity.Children.IndexOf(fileName) != index)
            {
                identity.Children.Move(identity.Children.IndexOf(fileName), index);
            }
        }
    }

    private void ClearButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is GeneralMergeMappingViewModel mapping && ShellViewModel is { } shell)
        {
            int index = mapping.Index - 1;
            GeneralMergeSources? sources = this.FindAncestorOfType<GeneralMergeSources>();
            shell.WorkflowSession.RemoveGeneralMappingRow(mapping);
            sources?.FocusSource(index);
        }
    }
}

/// <summary>Forwards Standard state and source selection without reclassifying Application decisions.</summary>
internal sealed class FirmwareCardDisplay(FirmwareSlotViewModel? slot, GeneralMergeMappingViewModel? source, ShellLanguage language)
{
    public FirmwareSlotViewModel? Slot => slot;
    public GeneralMergeMappingViewModel? Source => source;
    public string? SelectionId => slot?.SlotId ?? source?.MappingId;
    public SourceCardTextResources Text => new(language);
    public bool IsSource => source is not null;
    public bool IsEmptySource => IsSource && !HasFile;
    public int Index => source?.Index ?? 0;
    public string Title => slot?.Title ?? (source is { } mapping ? Text.Source(mapping.Index) : string.Empty);
    public bool HasFile => slot?.HasFile ?? (source?.HasFile == true);
    public bool CanSelectFile => slot?.CanSelectFile ?? (source?.CanSelectFile == true);
    public bool CanClear => IsSource || HasFile;
    public bool IsOptional => slot?.IsOptional == true;
    public string? FilePath => slot?.FilePath ?? source?.FilePath;
    public string DisplayNameWithSelectionContext => slot?.DisplayNameWithSelectionContext ?? source?.DisplayName ?? string.Empty;
    public string DisplayDetail => slot?.DisplayDetail ?? source?.DisplayDetail ?? string.Empty;
    public string EmptyName => slot?.DisplayName ?? Text.EmptyFile;
    public bool HasDetectedBaseType => slot?.HasDetectedBaseType == true;
    public bool IsRequirementLabelVisible => slot?.IsRequirementLabelVisible == true;
    public bool HasSubtitle => slot?.HasSubtitle == true;
    public bool HasFirmwareFacts => slot?.HasFirmwareFacts == true;
    public bool HasAdditionalFirmwareFacts => slot?.HasAdditionalFirmwareFacts == true;
    public bool IsAdditionalFirmwareFactsExpanded => slot?.IsAdditionalFirmwareFactsExpanded == true;
    /// <summary>An optional slot without a typed state keeps its guidance, with or without a selected file.</summary>
    public bool IsOptionalGuidanceVisible => IsOptional && IsRequirementLabelVisible;
    public bool IsStandardGuidanceVisible => slot?.IsGuidanceVisible == true || IsOptionalGuidanceVisible;
    public bool IsGuidanceVisible => slot?.IsGuidanceVisible ?? !HasFile;
    public bool HasInputGuidanceFacts => slot?.HasInputGuidanceFacts == true;
    public bool HasSemanticState => slot?.HasSemanticState ?? HasFile;
    public bool IsSemanticStateChecking => slot?.IsSemanticStateChecking == true;
    public bool IsSemanticStateError => slot?.IsSemanticStateError == true;
    public bool IsSemanticStateNotApplicable => slot?.IsSemanticStateNotApplicable == true;
    public bool IsSemanticStateInspected => slot?.IsSemanticStateInspected == true;
    public bool IsSemanticStatePendingInput => slot?.IsSemanticStatePendingInput == true;
    public bool IsSemanticStateVerified => slot?.IsSemanticStateVerified ?? HasFile;
    public bool IsSemanticStateWarning => slot?.IsSemanticStateWarning == true;
    public bool IsSemanticStateDetailVisible => slot?.IsSemanticStateDetailVisible == true;
    public string SemanticStateLabel => slot?.SemanticStateLabel ?? Text.Loaded;
    public string SemanticStateAutomationText => slot?.SemanticStateAutomationText ?? Text.Loaded;
    public string SemanticStateIconPathData => slot?.SemanticStateIconPathData ?? string.Empty;
}
