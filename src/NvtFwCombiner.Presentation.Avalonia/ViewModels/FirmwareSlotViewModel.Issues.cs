// Copyright (c) 2026 Dennis Liu. All rights reserved.
using CommunityToolkit.Mvvm.ComponentModel;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class FirmwareSlotViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasListedMessage))]
    [NotifyPropertyChangedFor(nameof(HasIssueTooltip))]
    [NotifyPropertyChangedFor(nameof(SemanticStateAutomationText))]
    public partial IssueMessage? ListedMessage { get; internal set; }
    public bool HasListedMessage => ListedMessage is not null;
    public bool HasIssueTooltip => HasListedMessage || !IsIssueListed;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSemanticStateDetailVisible))]
    [NotifyPropertyChangedFor(nameof(HasIssueTooltip))]
    public partial bool IsIssueListed { get; internal set; }
}
