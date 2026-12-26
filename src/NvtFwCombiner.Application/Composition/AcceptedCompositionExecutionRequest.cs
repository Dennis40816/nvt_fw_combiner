using System.Collections.Frozen;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.Composition;

/// <summary>One accepted-session execution intent shared by every authoring workflow.</summary>
public sealed class AcceptedCompositionExecutionRequest(
    ActiveSessionSnapshot acceptedSession,
    RunDestination destination,
    string? reportPath = null,
    CapabilityActionReadinessSnapshot? actionReadiness = null,
    IEnumerable<string>? allowedScriptHashes = null,
    long? userScriptSettingsRevision = null,
    IEnumerable<UserScriptIdentity>? skippedScripts = null)
{
    /// <summary>Run-local footer selection, absent for an unchanged output.</summary>
    public VendorFooterIntent? FooterIntent { get; init; }

    /// <summary>Skips footer finishing, including an explicit intent and the inspected Base footer fallback.</summary>
    public bool DisableFooter { get; init; }

    /// <summary>The footer for execution, including the CtrlRAM Base fallback unless finishing is disabled.</summary>
    public VendorFooterIntent? EffectiveFooter => DisableFooter ? null : FooterIntent ?? AcceptedSession.ReferenceFooter;

    /// <summary>Per-Build confirmation of mapping and final script lengths before publication; never persisted.</summary>
    public Func<long, long, CancellationToken, ValueTask<bool>>? ConfirmScriptOutputLengthAsync { get; init; }

    /// <summary>Exact immutable authoring session admitted for this run.</summary>
    public ActiveSessionSnapshot AcceptedSession { get; } = CompositionSummaryValue.NotNull(
        acceptedSession,
        nameof(acceptedSession));

    /// <summary>Preview, loose-file or bundle destination selected for this run.</summary>
    public RunDestination Destination { get; } = CompositionSummaryValue.NotNull(destination, nameof(destination));

    /// <summary>Whether the run may commit output through the configured host writer.</summary>
    public bool Build => Destination.IsBuild;

    /// <summary>Selected IC identifier retained by the accepted session.</summary>
    public string IcId => AcceptedSession.SelectedIc;

    /// <summary>Optional report path protected from output aliasing.</summary>
    public string? ReportPath { get; } = reportPath;

    /// <summary>Exact action readiness publication required by readiness-gated workflows.</summary>
    public CapabilityActionReadinessSnapshot? ActionReadiness { get; } = actionReadiness;

    /// <summary>Exact consent for this run only; a new Build must collect consent again.</summary>
    public FrozenSet<string> AllowedScriptHashes { get; } = UserScriptIdentity.OwnAllowedHashes(allowedScriptHashes);

    /// <summary>Global settings revision confirmed for this run; execution must reject a stale revision.</summary>
    public long? UserScriptSettingsRevision { get; } = userScriptSettingsRevision;

    /// <summary>Exact global identities skipped for this run only; a new Build must choose again.</summary>
    public FrozenSet<UserScriptIdentity> SkippedScripts { get; } = (skippedScripts ?? []).ToFrozenSet();
}
