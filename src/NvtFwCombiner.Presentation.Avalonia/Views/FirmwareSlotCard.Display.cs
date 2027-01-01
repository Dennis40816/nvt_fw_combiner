using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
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

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == DataContextProperty)
        {
            ObserveContext();
        }
        else if (change.Property == LabelsProperty)
        {
            RefreshDisplay();
        }
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ObserveContext();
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
        RefreshDisplay();
    }

    private void ContextChanged(object? sender, PropertyChangedEventArgs e)
    {
        RefreshDisplay();
    }

    private void RefreshDisplay()
    {
        SetCurrentValue(DisplayProperty, new(DataContext as FirmwareSlotViewModel,
            DataContext as GeneralMergeMappingViewModel, Labels?.Language ?? ShellLanguage.English));
        // A message grows a loaded source card. Centred actions would move; the style margin keeps them at this top position.
        this.FindControl<StackPanel>("SlotActions")!.VerticalAlignment = Display.IsSource && Display.HasFile ? VerticalAlignment.Top : VerticalAlignment.Center;
        if (this.FindControl<StackPanel>("SlotIdentity") is { } identity &&
            this.FindControl<Button>("SlotFileName") is { } fileName)
        {
            // A selected file sits under optional guidance. Typed states and CtrlRAM facts keep it under the header.
            int index = Display.HasFile && Display.IsOptionalGuidanceVisible && !Display.HasInputGuidanceFacts ? 3 : 1;
            int current = identity.Children.IndexOf(fileName);
            if (current != index)
            {
                identity.Children.Move(current, index);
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
    public bool IsEmptyOptionalFrame => slot is { UsesOptionalFrame: true, IsOptional: true, HasFile: false };
    public bool HasEmptyFrame => IsEmptySource || IsEmptyOptionalFrame;
    public int Index => source?.Index ?? 0;
    public string Title => slot?.Title ?? (source is { } mapping ? Text.Source(mapping.Index) : string.Empty);
    public bool HasFile => slot?.HasFile ?? (source?.HasFile == true);
    public bool CanSelectFile => slot?.CanSelectFile ?? (source?.CanSelectFile == true);
    public bool CanClear => HasFile || source is { IsSoleManualRow: false };
    public bool IsOptional => slot?.IsOptional == true;
    public string? FilePath => slot?.FilePath ?? source?.FilePath;
    public string DisplayNameWithSelectionContext => slot?.DisplayNameWithSelectionContext ?? source?.DisplayName ?? string.Empty;
    public string DisplayDetail => slot?.DisplayDetail ?? source?.DisplayDetail ?? string.Empty;
    public string EmptyName => slot?.DisplayName ?? source?.SlotName ?? Text.EmptyFile;
    public bool IsRequirementLabelVisible => slot is not { UsesOptionalFrame: true, IsOptional: true } &&
        slot?.IsRequirementLabelVisible == true;
    public bool HasFirmwareFacts => slot?.HasFirmwareFacts == true;
    /// <summary>An optional slot without a typed state keeps its guidance, with or without a selected file.</summary>
    public bool IsOptionalGuidanceVisible => IsOptional && IsRequirementLabelVisible;
    public bool IsStandardGuidanceVisible => slot?.IsGuidanceVisible == true || IsOptionalGuidanceVisible;
    public bool IsGuidanceVisible => slot?.IsGuidanceVisible ?? !HasFile;
    public bool HasInputGuidanceFacts => slot?.HasInputGuidanceFacts == true;
    public bool HasSemanticState => slot?.HasSemanticState ?? (IsSemanticStateError || IsSemanticStateVerified);
    public bool IsSemanticStateChecking => slot?.IsSemanticStateChecking == true;
    public bool IsSemanticStateError => slot?.IsSemanticStateError ?? (source?.HasInspectionIssue == true);
    public bool IsSemanticStateNotApplicable => slot?.IsSemanticStateNotApplicable == true;
    public bool IsSemanticStatePendingInput => slot?.IsSemanticStatePendingInput == true;
    public bool IsSemanticStateVerified => slot?.IsSemanticStateVerified ?? (HasFile && !IsSemanticStateError);
    public bool IsSemanticStateWarning => slot?.IsSemanticStateWarning == true;
    public string SemanticStateLabel => slot?.SemanticStateLabel ?? (IsSemanticStateError
        ? ShellTextResources.For(language).FirmwareSlotErrorLabel
        : IsSemanticStateVerified ? Text.Loaded : string.Empty);
    public string SemanticStateAutomationText => slot?.SemanticStateAutomationText ?? SemanticStateLabel;
}
