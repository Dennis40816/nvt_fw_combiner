// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Headless.XUnit;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Retains the production merged-pin review matrix through canonical CtrlRAM inputs.</summary>
public sealed partial class ReplaceOutputLayoutRenderTests
{
    /// <summary>Real CtrlRAM pins merge and expand under the original responsive, theme and language assertions.</summary>
    [AvaloniaTheory]
    [InlineData(960, false, false)]
    [InlineData(960, false, true)]
    [InlineData(960, true, false)]
    [InlineData(960, true, true)]
    [InlineData(1280, false, false)]
    [InlineData(1280, false, true)]
    [InlineData(1280, true, false)]
    [InlineData(1280, true, true)]
    public Task RenderCtrlRamMergedPinReviewMatrix(int width, bool dark, bool chinese)
    {
        return RenderProductionReplaceReviewMatrix("ctrlram-merged-pins", width, dark, chinese);
    }
}
