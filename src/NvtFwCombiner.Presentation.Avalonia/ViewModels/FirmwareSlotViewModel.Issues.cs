// Copyright (c) 2026 Dennis Liu. All rights reserved.
using CommunityToolkit.Mvvm.ComponentModel;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class FirmwareSlotViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSemanticStateDetailVisible))]
    public partial bool IsIssueListed { get; internal set; }
}
