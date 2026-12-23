using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Application plan for one caller-selected artifact declared by the compiled composition.</summary>
public sealed class CompositionAdditionalDeliveryPlan
{
    internal CompositionAdditionalDeliveryPlan(
        string profileId,
        string deliveryKind,
        ByteRange sourceRange,
        string suggestedFileName,
        ByteRange? fillRange = null)
    {
        ProfileId = profileId;
        DeliveryKind = deliveryKind;
        SourceRange = sourceRange;
        FillRange = fillRange;
        SuggestedFileName = suggestedFileName;
        FileName = suggestedFileName;
    }

    /// <summary>Compiled profile that owns this delivery.</summary>
    public string ProfileId { get; }

    /// <summary>Stable compiled delivery role.</summary>
    public string DeliveryKind { get; }

    /// <summary>Exact half-open primary-output range delivered by Build.</summary>
    public ByteRange SourceRange { get; }

    /// <summary>Compiled part of <see cref="SourceRange"/> that Build fills instead of copying.</summary>
    public ByteRange? FillRange { get; }

    /// <summary>Plain filename rendered from the accepted primary-output naming tokens.</summary>
    public string SuggestedFileName { get; }

    /// <summary>Effective plain filename used by destination validation and delivery.</summary>
    public string FileName { get; private init; }

    /// <summary>Whether the effective name differs from the accepted canonical suggestion.</summary>
    public bool FileNameIsOverride => !StringComparer.Ordinal.Equals(FileName, SuggestedFileName);

    internal CompositionAdditionalDeliveryPlan WithVendorFooter(VendorFooterDefinition footer)
    {
        return new(ProfileId, DeliveryKind, SourceRange, VendorFooterOutputNaming.Apply(SuggestedFileName, footer), FillRange)
        {
            FileName = VendorFooterOutputNaming.Apply(FileName, footer),
        };
    }

    internal CompositionAdditionalDeliveryPlan WithFileName(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        CompositionRunRequest.ValidateOutputFileName(fileName);
        return new(ProfileId, DeliveryKind, SourceRange, SuggestedFileName, FillRange) { FileName = fileName };
    }
}

/// <summary>One accepted automatic primary name and every compiled optional delivery suggestion.</summary>
public sealed record CompositionOutputPreparation(
    CompositionOutputNamePreview OutputName,
    IReadOnlyList<CompositionAdditionalDeliveryPlan> AdditionalDeliveries)
{
    /// <summary>Projects marked FlashCode suggestions before bundle destination validation; TPFW is unchanged.</summary>
    public CompositionOutputPreparation WithVendorFooter(VendorFooterDefinition footer)
    {
        OutputNameResolution name = VendorFooterOutputNaming.Apply(new OutputNameResolution(OutputName.FileName,
            OutputName.OutputNaming, OutputName.Issues, OutputName.IssueCauses), footer);
        return this with
        {
            OutputName = new CompositionOutputNamePreview(name.FileName, name.Summary, name.Issues, name.IssueCauses),
            AdditionalDeliveries = [.. AdditionalDeliveries.Select(delivery => delivery.WithVendorFooter(footer))],
        };
    }

    /// <summary>Mandatory files of this output beside the primary, named from the accepted primary tokens.</summary>
    public IReadOnlyList<PreparedOutput> RequiredOutputs { get; internal init; } = [];

    /// <summary>Exact mandatory Normal AB TP-firmware filename; null when the primary already fulfils that role.</summary>
    public string? TpFirmwareFileName => RequiredOutputs.SingleOrDefault(static output => output.HasFixedName)?.FileName;

    /// <summary>Why the mandatory AB artifact cannot be named, or null. The primary name stays available for display.</summary>
    public CompositionRefusal? Refusal { get; internal init; }
}

/// <summary>One declared optional delivery, or the Application reason it cannot be selected.</summary>
public sealed record CompositionAdditionalDeliveryAvailability(
    CompositionAdditionalDeliveryPlan? Delivery,
    CompositionIssue? UnavailableReason);

/// <summary>Renders additional-delivery filenames only from a compiled declaration and accepted naming provenance.</summary>
public static class CompositionAdditionalDeliveryPlanner
{
    internal static CompositionAdditionalDeliveryAvailability ResolveAbAFlashCodeAvailability(
        IReadOnlyList<CompositionAdditionalDeliveryPlan> preparedDeliveries, string icId)
    {
        CompositionAdditionalDeliveryPlan? delivery = FindDelivery(preparedDeliveries, CompiledAdditionalDelivery.AbAFlashCodeKind);
        return new(delivery, delivery is null
            ? new CompositionIssue("bundle.additional-delivery-unavailable",
                $"{icId} does not support exporting the A code by itself.", arguments: [icId])
            : null);
    }

    /// <summary>Returns the requested prepared delivery, or null when no delivery was requested.</summary>
    /// <exception cref="ArgumentException">The requested kind is blank or undeclared.</exception>
    public static CompositionAdditionalDeliveryPlan? ResolveAdditionalDelivery(
        IReadOnlyList<CompositionAdditionalDeliveryPlan> preparedDeliveries,
        string? additionalDeliveryKind)
    {
        ArgumentNullException.ThrowIfNull(preparedDeliveries);
        if (additionalDeliveryKind is null)
        {
            return null;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(additionalDeliveryKind);
        return FindDelivery(preparedDeliveries, additionalDeliveryKind) ??
            throw new ArgumentException(
                $"Bundle additional delivery '{additionalDeliveryKind}' is not declared by the exact prepared output.",
                nameof(additionalDeliveryKind));
    }

    private static CompositionAdditionalDeliveryPlan? FindDelivery(
        IReadOnlyList<CompositionAdditionalDeliveryPlan> preparedDeliveries, string deliveryKind)
    {
        return preparedDeliveries.SingleOrDefault(delivery => StringComparer.Ordinal.Equals(delivery.DeliveryKind, deliveryKind));
    }

    /// <summary>Creates the requested compiled delivery, or null when the profile does not declare it.</summary>
    public static CompositionAdditionalDeliveryPlan? TryCreate(
        CompiledComposition composition,
        OutputNamingSummary? outputNaming,
        string deliveryKind)
    {
        ArgumentNullException.ThrowIfNull(composition);
        ArgumentException.ThrowIfNullOrWhiteSpace(deliveryKind);
        CompiledAdditionalDelivery? delivery = composition.V2Details.AdditionalDeliveries
            .SingleOrDefault(candidate => StringComparer.Ordinal.Equals(candidate.Kind, deliveryKind));
        if (delivery is null)
        {
            return null;
        }

        string fileName = RenderFileName(delivery, outputNaming);
        return new CompositionAdditionalDeliveryPlan(
            composition.V2Details.ProfileId,
            delivery.Kind,
            delivery.SourceRange,
            fileName,
            delivery.FillRange);
    }

    private static string RenderFileName(
        CompiledAdditionalDelivery delivery,
        OutputNamingSummary? outputNaming)
    {
        if (outputNaming is null)
        {
            throw new InvalidOperationException(
                $"Compiled delivery '{delivery.Kind}' requires accepted output-naming provenance.");
        }

        var tokens = outputNaming.Tokens.ToDictionary(
            static token => token.TokenId,
            static token => token.Value,
            StringComparer.Ordinal);
        Dictionary<string, string> required = new(StringComparer.Ordinal);
        foreach (string tokenId in delivery.RequiredTokenIds)
        {
            if (!tokens.TryGetValue(tokenId, out string? tokenValue) ||
                string.IsNullOrWhiteSpace(tokenValue))
            {
                throw new InvalidOperationException(
                    $"Compiled delivery '{delivery.Kind}' requires output-naming token '{tokenId}'.");
            }

            required[tokenId] = tokenValue;
        }

        // Only the required tokens are supplied, so any other token in the template fails as before.
        string? fileName = CompiledOutputNameResolver.ExpandTemplate(delivery.FileNameTemplate, required);
        return fileName is null || FileNameRules.ContainsPathCharacter(fileName)
            ? throw new InvalidOperationException(
                $"Compiled delivery '{delivery.Kind}' did not render one plain filename.")
            : fileName;
    }
}
