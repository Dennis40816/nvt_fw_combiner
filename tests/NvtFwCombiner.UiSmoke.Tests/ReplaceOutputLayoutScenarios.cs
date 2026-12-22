// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Shared real-page authoring scenarios for Replace behavior and full-window captures.</summary>
internal static partial class ReplaceOutputLayoutScenarios
{
    /// <summary>Loads the single-chip NT51926 CtrlRAM fixture.</summary>
    internal static Task LoadAsync(ReplaceOutputLayoutTestHost host)
    {
        return host.LoadCtrlRamAsync("NT51926", "nt51926-fw200-single-auto-prj-597-20260718");
    }

    /// <summary>Loads a real AB Reference and NF input through the existing bank-scope authoring command.</summary>
    internal static async Task LoadAbAsync(ReplaceOutputLayoutTestHost host, AbCtrlRamBankSelection banks = AbCtrlRamBankSelection.A)
    {
        await LoadAbAsync(host.Shell, banks);
        await host.SettleAsync();
    }
}
