using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Editable default bundle folder name paired with the accepted output naming projection that produced it.</summary>
public sealed class CompositionOutputBundleProposal
{
    internal CompositionOutputBundleProposal(
        string folderName,
        CompositionOutputPreparation outputPreparation,
        DateTimeOffset? resolvedAtUtc,
        CompositionOutputBundleAdmission admission)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderName);
        ArgumentNullException.ThrowIfNull(outputPreparation);
        ArgumentNullException.ThrowIfNull(admission);
        FolderName = folderName;
        OutputPreparation = outputPreparation;
        ResolvedAtUtc = resolvedAtUtc;
        Admission = admission;
        AbAFlashCode = admission.WorkflowId == ExperienceIds.AbMerge
            ? CompositionAdditionalDeliveryPlanner.ResolveAbAFlashCodeAvailability(
                outputPreparation.AdditionalDeliveries, admission.AcceptedCapability.Identity.IcId)
            : null;
        Sources = Array.AsReadOnly([
            .. admission.Sources.Select(static source => source.Summary),
        ]);
    }

    /// <summary>Application-proposed plain folder name that the host may let the user edit.</summary>
    public string FolderName { get; }

    /// <summary>Application-owned AB delivery default; other workflows retain their host's existing choice.</summary>
    public bool? DefaultBundleEnabled => Admission.WorkflowId == ExperienceIds.AbMerge
        ? TpFirmwareFileName is not null
        : null;

    /// <summary>A-only availability and refusal for AB Merge; absent for other workflows.</summary>
    public CompositionAdditionalDeliveryAvailability? AbAFlashCode { get; }

    /// <summary>The exact output-name preparation resolved in the same Application call.</summary>
    public CompositionOutputPreparation OutputPreparation { get; }

    /// <summary>Exact mandatory TP-firmware filename; absent when the primary already fulfils that role.</summary>
    public string? TpFirmwareFileName => OutputPreparation.TpFirmwareFileName;

    /// <summary>The injected UTC instant retained by typed output naming, when that route uses one.</summary>
    public DateTimeOffset? ResolvedAtUtc { get; }

    /// <summary>Exact path-free accepted source manifest in canonical binding order.</summary>
    public IReadOnlyList<CompositionOutputBundleSourceSummary> Sources { get; }

    /// <summary>Accepted facts captured by asynchronous confirmation preparation; legacy naming-only proposals omit this.</summary>
    public CompositionOutputConfirmationSummary? Confirmation { get; internal init; }

    /// <summary>Fresh vendor choices for this output confirmation; never reused for another output.</summary>
    public IVendorOptionsSession? VendorOptions { get; internal init; }

    internal ActiveSessionSnapshot? ConfirmationSession { get; init; }

    internal CompositionOutputBundleAdmission Admission { get; }

    /// <summary>Applies an editable host destination to this exact prepared admission.</summary>
    public CompositionOutputBundleIntent CreateIntent(
        string parentDirectory,
        string folderName,
        string? additionalDeliveryKind = null,
        string? outputFileNameOverride = null,
        string? additionalOutputFileNameOverride = null,
        VendorFooterDefinition? footer = null)
    {
        return new CompositionOutputBundleIntent(
            Admission,
            parentDirectory,
            folderName,
            additionalDeliveryKind,
            outputFileNameOverride,
            additionalOutputFileNameOverride, footer);
    }
}

/// <summary>Derives bundle defaults from accepted typed naming facts without parsing filenames in Presentation.</summary>
internal static class CompositionOutputBundleProposer
{
    internal static CompositionOutputBundleProposal Create(
        ActiveSessionSnapshot session,
        CompositionOutputPreparation outputPreparation,
        ICompositionArtifactIdentityPolicy identityPolicy,
        (AbMergeFormatSelection? Format, CompositionIssueSnapshot? Issues)? confirmation = null,
        IVendorOptionsSession? vendorOptions = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(outputPreparation);
        ArgumentNullException.ThrowIfNull(identityPolicy);
        OutputNamingSummary? naming = outputPreparation.OutputName.OutputNaming;
        string folderName = CreateFolderName(session.WorkflowId, outputPreparation);
        IReadOnlyList<CompositionOutputBundleSourceCandidate> candidates =
            CompositionOutputBundleSourcePlanner.CreateCandidates(session);
        List<CompositionOutputBundleSourceSummary>? logicalSources = confirmation is null ? null : [];
        // Retain distinct General Merge captures for the typed conflict refusal at run admission.
        CompositionOutputBundleAdmission admission = new(session, outputPreparation,
            CompositionOutputBundleSourcePlanner.Canonicalize(candidates, identityPolicy,
                preserveConflictingCaptures: session.WorkflowId == ExperienceIds.GeneralMerge, logicalSources: logicalSources));
        return new CompositionOutputBundleProposal(folderName, outputPreparation, naming?.ResolvedAtUtc, admission)
        {
            Confirmation = confirmation is { } captured && logicalSources is not null
                ? CompositionOutputConfirmationProjector.Create(session, logicalSources,
                    outputPreparation.OutputName.Issues.Any(static issue => issue.Code == "output-naming.dummy-dp") ||
                    (admission.AcceptedCapability.GeneralExecutionPlan is null && candidates.Count != logicalSources.Count),
                    captured.Format, captured.Issues)
                : null,
            ConfirmationSession = confirmation is null ? null : session,
            VendorOptions = vendorOptions,
        };
    }

    internal static string CreateFolderName(
        string workflowId,
        CompositionOutputPreparation outputPreparation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowId);
        ArgumentNullException.ThrowIfNull(outputPreparation);
        OutputNamingSummary? naming = outputPreparation.OutputName.OutputNaming;
        return StringComparer.Ordinal.Equals(workflowId, ExperienceIds.StandardMerge)
            ? CreateStandardMergeFolderName(naming ?? throw new InvalidOperationException(
                "Standard Merge bundle naming requires accepted typed output-naming facts."))
            : GetCanonicalOutputBasename(
                naming?.AutomaticFileName ?? outputPreparation.OutputName.FileName);
    }

    private static string CreateStandardMergeFolderName(OutputNamingSummary naming)
    {
        string date = GetToken(naming, "date");
        if (!StringComparer.Ordinal.Equals(naming.DateSource, "run-date-local"))
        {
            throw new InvalidOperationException(
                "Standard Merge bundle date must come from the accepted local output-naming token.");
        }

        Dictionary<string, string> tokens = new(StringComparer.Ordinal)
        {
            ["ic"] = GetToken(naming, "ic"),
            ["dp-version"] = GetToken(naming, "dp-version"),
            ["tp-version"] = GetToken(naming, "tp-version"),
            ["date"] = date,
        };
        return CompiledOutputNameResolver.ExpandTemplate(StandardMergeFolderTemplate, tokens) ??
            throw new InvalidOperationException("Bundle naming tokens must be literal text.");
    }

    private const string StandardMergeFolderTemplate = "{ic}_D{dp-version}T{tp-version}_{date}";

    private static string GetToken(OutputNamingSummary naming, string tokenId)
    {
        OutputNamingTokenSummary token = naming.Tokens.Single(candidate =>
            StringComparer.Ordinal.Equals(candidate.TokenId, tokenId));
        return string.IsNullOrWhiteSpace(token.Value)
            ? throw new InvalidOperationException(
                $"Bundle naming token '{tokenId}' has no accepted value.")
            : token.Value;
    }

    private static string GetCanonicalOutputBasename(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        int extensionSeparator = fileName.LastIndexOf('.');
        return extensionSeparator > 0
            ? fileName[..extensionSeparator]
            : fileName;
    }
}
