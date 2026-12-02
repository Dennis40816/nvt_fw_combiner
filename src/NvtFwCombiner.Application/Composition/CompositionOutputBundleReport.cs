using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Actual required artifact delivery retained by the run report.</summary>
public sealed class CompositionOutputBundleDeliverySummary
{
    internal CompositionOutputBundleDeliverySummary(
        string resolvedDirectory,
        IReadOnlyList<CompositionOutputBundleDeliveredArtifactSummary> artifacts)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resolvedDirectory);
        ArgumentNullException.ThrowIfNull(artifacts);
        ResolvedDirectory = resolvedDirectory;
        Artifacts = Array.AsReadOnly([.. artifacts]);
    }

    /// <summary>Actual directory containing the completed delivery.</summary>
    public string ResolvedDirectory { get; }

    /// <summary>Actual output, additional delivery, intermediate and source files in canonical order.</summary>
    public IReadOnlyList<CompositionOutputBundleDeliveredArtifactSummary> Artifacts { get; }

    internal static CompositionOutputBundleDeliverySummary FromReceipt(
        CompositionOutputBundleCommitReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        return new CompositionOutputBundleDeliverySummary(
            receipt.ResolvedDirectory,
            [
                .. receipt.Artifacts.Select(static artifact =>
                    new CompositionOutputBundleDeliveredArtifactSummary(
                        artifact.Role,
                        artifact.BindingId,
                        artifact.DeliveredFileName,
                        artifact.Size,
                        artifact.Sha256)),
            ]);
    }
}

/// <summary>One actual file in a completed required artifact delivery.</summary>
public sealed record CompositionOutputBundleDeliveredArtifactSummary(
    string Role,
    string? BindingId,
    string DeliveredFileName,
    long Size,
    string Sha256);
