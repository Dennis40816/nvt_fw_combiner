using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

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
        string? additionalOutputFileNameOverride = null,
        VendorFooterDefinition? footer = null)
    {
        ArgumentNullException.ThrowIfNull(admission);
        ArgumentException.ThrowIfNullOrWhiteSpace(parentDirectory);
        EnsurePlainFolderName(folderName);
        Admission = admission;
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
        if (footer is not null)
        {
            PreparedOutputName = VendorFooterOutputNaming.Apply(PreparedOutputName, footer);
            AdditionalDelivery = AdditionalDelivery?.WithVendorFooter(footer);
        }
    }

    private CompositionOutputBundleIntent(CompositionOutputBundleIntent source, VendorFooterDefinition footer)
    {
        Admission = source.Admission;
        ParentDirectory = source.ParentDirectory;
        FolderName = source.FolderName;
        PreparedOutputName = VendorFooterOutputNaming.Apply(source.PreparedOutputName, footer);
        AdditionalDelivery = source.AdditionalDelivery?.WithVendorFooter(footer);
    }

    internal CompositionOutputBundleIntent WithVendorFooter(VendorFooterDefinition footer)
    {
        return new(this, footer);
    }

    internal CompositionOutputBundleAdmission Admission { get; }

    internal OutputNameResolution PreparedOutputName { get; }

    /// <summary>Host-selected existing parent directory.</summary>
    public string ParentDirectory { get; }

    /// <summary>Validated plain proposed folder name; Infrastructure applies platform validation.</summary>
    public string FolderName { get; }

    /// <summary>Effective primary output filename used by destination preflight and execution.</summary>
    public string OutputFileName => PreparedOutputName.FileName;

    /// <summary>Files promoted together with the primary, in receipt order; their bytes do not exist yet.</summary>
    public IReadOnlyList<PreparedOutput> RequiredOutputs =>
        CompositionOutputSet.OrderRequired(AdditionalDelivery, Admission.OutputPreparation.RequiredOutputs);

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
