using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Optional host delivery intent for one atomic output-and-sources folder.</summary>
public sealed class CompositionOutputBundleIntent
{
    internal CompositionOutputBundleIntent(
        CompositionOutputBundleAdmission admission,
        string parentDirectory,
        string folderName,
        string? additionalDeliveryKind = null,
        string? outputFileNameOverride = null,
        string? additionalOutputFileNameOverride = null)
    {
        ArgumentNullException.ThrowIfNull(admission);
        ArgumentException.ThrowIfNullOrWhiteSpace(parentDirectory);
        EnsurePlainFolderName(folderName);
        Admission = admission;
        OutputFileNameIsOverride = outputFileNameOverride is not null;
        PreparedOutputName = outputFileNameOverride is null
            ? admission.PreparedOutputName
            : admission.PreparedOutputName.WithExplicitOverride(
                admission.AcceptedCapability.CompiledComposition, outputFileNameOverride);
        ParentDirectory = parentDirectory;
        FolderName = folderName;
        AdditionalDelivery = CompositionAdditionalDeliveryPlanner.ResolveAdditionalDelivery(
            admission.OutputPreparation.AdditionalDeliveries,
            additionalDeliveryKind);
        if (additionalOutputFileNameOverride is not null)
        {
            AdditionalDelivery = AdditionalDelivery is { } delivery
                ? delivery.WithFileName(additionalOutputFileNameOverride)
                : throw new ArgumentException("An additional filename requires a selected declared delivery.", nameof(additionalOutputFileNameOverride));
        }
    }

    internal CompositionOutputBundleAdmission Admission { get; }

    internal OutputNameResolution PreparedOutputName { get; }

    internal bool OutputFileNameIsOverride { get; }

    /// <summary>Host-selected existing parent directory.</summary>
    public string ParentDirectory { get; }

    /// <summary>Validated plain proposed folder name; Infrastructure applies platform validation.</summary>
    public string FolderName { get; }

    /// <summary>Effective primary output filename used by destination preflight and execution.</summary>
    public string OutputFileName => PreparedOutputName.FileName;

    /// <summary>Locked Normal AB intermediate name from the same accepted preparation as the primary.</summary>
    public string? TpFirmwareFileName => Admission.OutputPreparation.TpFirmwareFileName;

    /// <summary>Accepted immutable sources used by destination preflight.</summary>
    public IReadOnlyList<CompositionExecutionBundleSource> Sources => Admission.Sources;

    /// <summary>Selected compiled additional delivery retained by this exact prepared admission.</summary>
    public CompositionAdditionalDeliveryPlan? AdditionalDelivery { get; }

    private static void EnsurePlainFolderName(string folderName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderName);
        if (FileNameRules.HasPathOrControlSyntax(folderName))
        {
            throw new ArgumentException(
                "Bundle folder name must be one plain name without path or control syntax.",
                nameof(folderName));
        }
    }
}
