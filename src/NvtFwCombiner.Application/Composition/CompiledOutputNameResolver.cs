using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Resolves profile-owned output templates from accepted typed field values.</summary>
internal static partial class CompiledOutputNameResolver
{
    internal static OutputNameResolution Resolve(
        CompositionRunRequest request,
        IReadOnlyDictionary<string, byte[]> inputBytes,
        IReadOnlyList<InputArtifactSummary> inputSummaries,
        DateTimeOffset startedAtUtc,
        DateTimeOffset runDateLocal)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Resolve(request.CompiledComposition, request.OutputFileName, request.IsOutputFileNameOverride,
            request.OutputNamingInspection, request.OutputNamingAdmission, inputBytes, inputSummaries,
            startedAtUtc, runDateLocal: runDateLocal);
    }

    internal static OutputNameResolution Resolve(
        CompiledComposition composition,
        string requestedFileName,
        bool isExplicitOverride,
        AcceptedOutputNamingInspection? acceptedInspection,
        OutputNamingAdmissionIdentity? admission,
        IReadOnlyDictionary<string, byte[]> inputBytes,
        IReadOnlyList<InputArtifactSummary> inputSummaries,
        DateTimeOffset startedAtUtc,
        CtrlRamFirmwareVersionDraftState? ctrlRamVersionEdit = null,
        DateTimeOffset? runDateLocal = null)
    {
        CompiledOutputNamingRequirement output = composition.V2Details.OutputNamingRequirement;
        return output.RendererKind switch
        {
            CompiledOutputNameRendererKind.Static => OutputNameResolution.Static(requestedFileName),
            _ when acceptedInspection is { } inspection && !inspection.IsCurrent(inputSummaries) =>
                new OutputNameResolution(requestedFileName, null,
                    [new CompositionIssue("output-naming.inspection-stale",
                        output.RendererKind == CompiledOutputNameRendererKind.AbCodeV1
                            ? "The accepted metadata inspection does not match the immutable execution input."
                            : "The accepted metadata inspection does not match the immutable execution input; no inspected value was used for output naming.",
                        severity: CompositionIssueSeverity.Error)]),
            CompiledOutputNameRendererKind.AbCodeV1 when output.IsAbFlashCode =>
                ResolveBankFields(composition, requestedFileName, isExplicitOverride, acceptedInspection,
                    inputBytes, inputSummaries, startedAtUtc, runDateLocal ?? startedAtUtc),
            CompiledOutputNameRendererKind.NormalFlashCodeV1 or CompiledOutputNameRendererKind.TpFirmwareV1 =>
                ResolveNormal(composition.V2Details.Provenance.Context.MemberId, output, requestedFileName,
                    isExplicitOverride, acceptedInspection, inputSummaries, startedAtUtc, admission,
                    ctrlRamVersionEdit, UnverifiedCandidateOutputName.Applies(composition), runDateLocal),
            CompiledOutputNameRendererKind.AbCodeV1 or CompiledOutputNameRendererKind.DeferredTokenTemplate =>
                throw new InvalidOperationException(
                    "A delivery-only or deferred output-name template cannot execute."),
            _ => throw new ArgumentOutOfRangeException(
                nameof(composition), output.RendererKind, "Unknown compiled output-name renderer."),
        };
    }

    internal static OutputNameResolution ResolveNormal(
        string compiledIcId,
        CompiledOutputNamingRequirement output,
        string requestedFileName,
        bool isExplicitOverride,
        AcceptedOutputNamingInspection? acceptedInspection,
        IReadOnlyList<InputArtifactSummary> inputSummaries,
        DateTimeOffset startedAtUtc,
        OutputNamingAdmissionIdentity? admission = null,
        CtrlRamFirmwareVersionDraftState? ctrlRamVersionEdit = null,
        bool markUnverified = false, DateTimeOffset? runDateLocal = null)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentException.ThrowIfNullOrWhiteSpace(requestedFileName);
        ArgumentNullException.ThrowIfNull(inputSummaries);
        if (output.RendererKind is not (
                CompiledOutputNameRendererKind.NormalFlashCodeV1 or
                CompiledOutputNameRendererKind.TpFirmwareV1))
        {
            throw new ArgumentException(
                "Normal output resolution requires a compiled normal FlashCode or TP-firmware renderer.",
                nameof(output));
        }

        if (markUnverified && isExplicitOverride)
        {
            return new OutputNameResolution(
                requestedFileName,
                Summary: null,
                [
                    new CompositionIssue(
                        "output-naming.unverified-override-rejected",
                        "An unverified candidate output cannot use a custom file name; the unverified marker is part of the output name.",
                        severity: CompositionIssueSeverity.Error),
                ]);
        }

        List<CompositionIssue> issues = [];
        List<CompositionOutputNameIssueCause> causes = [];
        List<OutputNameTokenValue> tokenValues = [OutputNameTokenValue.ForIc(compiledIcId)];
        if (output.RendererKind == CompiledOutputNameRendererKind.NormalFlashCodeV1)
        {
            tokenValues.Add(ResolveDpVersion(output, acceptedInspection, inputSummaries, issues, causes));
        }

        tokenValues.Add(ResolveTpVersion(output, acceptedInspection, inputSummaries, issues, causes, ctrlRamVersionEdit));
        tokenValues.Add(OutputNameTokenValue.ForDate(runDateLocal ?? startedAtUtc));
        OutputNamingSummary summary = CreateSummary(output, tokenValues, acceptedInspection, inputSummaries, startedAtUtc,
            isExplicitOverride ? requestedFileName : null, admission, markUnverified);
        return new OutputNameResolution(summary.ActualFileName, summary, issues, causes);
    }

    private static OutputNamingSummary CreateSummary(
        CompiledOutputNamingRequirement output, List<OutputNameTokenValue> tokenValues,
        AcceptedOutputNamingInspection? inspection, IReadOnlyList<InputArtifactSummary> inputSummaries,
        DateTimeOffset startedAtUtc, string? overrideName, OutputNamingAdmissionIdentity? admission = null, bool markUnverified = false)
    {
        string template = output.FileNameTemplate;
        if (output.FindLdcVersionPart() is { } ldc && inspection is not null &&
            inspection.TryGetOutputNamingSource(ldc.BindingId, CompositionAddressSpaceIds.LdcInput, inputSummaries,
                out string? space, out string? hash))
        {
            byte? version = LdcVersionMetadataProjector.Read(inspection.Snapshot);
            tokenValues.Add(new OutputNameTokenValue(ldc.TokenId,
                version is { } value ? FormattableString.Invariant($"{value:X2}") : null,
                space, hash, "canonical-ldc-version", MissingValue: ldc.MissingValue));
            template = ldc.Template;
        }

        string automaticFileName = ResolveTemplate(template, tokenValues);
        List<OutputNamingTokenSummary> tokens = [.. tokenValues.Select(static token => token.Summary)];
        if (markUnverified)
        {
            automaticFileName = UnverifiedCandidateOutputName.Apply(automaticFileName);
            CompiledOutputNamingRequirement.ValidateRuntimeLiteralFileName(automaticFileName, nameof(automaticFileName));
            tokens.Add(new OutputNamingTokenSummary(
                "verification",
                "unverified",
                IsKnown: true,
                null,
                null,
                "compiled-promotion-stage"));
        }

        return new OutputNamingSummary(
            output.RuleId ?? "ab-code-v1",
            template,
            automaticFileName,
            overrideName ?? automaticFileName,
            overrideName is not null,
            "run-date-local",
            startedAtUtc.ToUniversalTime(),
            tokens,
            admission is null
                ? null
                : new OutputNamingAdmissionSummary(
                    admission.RouteId,
                    admission.CompilationFingerprint,
                    admission.ResolutionToken.Value,
                    admission.AuthoringRevision));
    }

    private static OutputNameTokenValue ResolveDpVersion(
        CompiledOutputNamingRequirement output,
        AcceptedOutputNamingInspection? acceptedInspection,
        IReadOnlyList<InputArtifactSummary> inputSummaries,
        List<CompositionIssue> issues,
        List<CompositionOutputNameIssueCause> causes)
    {
        const string TokenId = "dp-version";
        if (output.TokenRequirements.Single(static candidate =>
                StringComparer.Ordinal.Equals(candidate.TokenId, TokenId)).SourceKind ==
            CompiledOutputTokenSourceKind.Unspecified)
        {
            return ResolveMissingToken(
                output, TokenId, sourceSpaceId: null, sourceSha256: null, "compiled-unspecified", issues, causes);
        }

        CompiledOutputTokenRequirement requirement =
            GetTokenRequirement(
                output,
                TokenId,
                CompiledOutputTokenSourceKind.DpcmiVersion);
        string? sourceSpaceId = null;
        string? sourceSha256 = null;
        OutputNameTokenValue? known = acceptedInspection is not null &&
            acceptedInspection.TryGetOutputNamingSource(
                requirement.MetadataBindingId!,
                requirement.MetadataSpaceId!,
                inputSummaries,
                out sourceSpaceId,
                out sourceSha256) &&
            DpcmiMetadataProjector.TryProject(
                acceptedInspection.Snapshot,
                requirement.MetadataBindingId!,
                out DpcmiMetadataFacts facts)
            ? new OutputNameTokenValue(
                TokenId,
                facts.VersionToken,
                sourceSpaceId,
                sourceSha256,
                "canonical-dpcmi")
            : null;
        return known ?? ResolveMissingToken(
                output,
                TokenId,
                sourceSpaceId,
                sourceSha256,
                "canonical-dpcmi",
                issues,
                causes);
    }

    private static OutputNameTokenValue ResolveTpVersion(
        CompiledOutputNamingRequirement output,
        AcceptedOutputNamingInspection? acceptedInspection,
        IReadOnlyList<InputArtifactSummary> inputSummaries,
        List<CompositionIssue> issues,
        List<CompositionOutputNameIssueCause> causes,
        CtrlRamFirmwareVersionDraftState? ctrlRamVersionEdit)
    {
        const string TokenId = "tp-version";
        if (ctrlRamVersionEdit is not null)
        {
            return new OutputNameTokenValue(
                TokenId,
                FormattableString.Invariant(
                    $"{ctrlRamVersionEdit.FirmwareVersion:X2}{ctrlRamVersionEdit.FirmwareSubVersion:X2}"),
                SourceAddressSpaceId: null,
                AcceptedSnapshotSha256: null,
                "accepted-ctrlram-version-draft");
        }

        CompiledOutputTokenRequirement requirement =
            GetTokenRequirement(
                output,
                TokenId,
                CompiledOutputTokenSourceKind.FirmwareConfigTpVersion);
        string? sourceSpaceId = null;
        string? sourceSha256 = null;
        OutputNameTokenValue? known = acceptedInspection is not null &&
            acceptedInspection.TryGetOutputNamingSource(
                requirement.MetadataBindingId!,
                requirement.MetadataSpaceId!,
                inputSummaries,
                out sourceSpaceId,
                out sourceSha256) &&
            FirmwareConfigGeneralParametersProjector.TryProject(
                acceptedInspection.Snapshot,
                requirement.MetadataBindingId!,
                out FirmwareConfigGeneralParametersFacts facts) &&
            facts.IsTpFirmwareVersionComplementValid
            ? new OutputNameTokenValue(
                TokenId,
                FormattableString.Invariant(
                    $"{facts.TpFirmwareVersion:X2}{facts.TpFirmwareSubVersion:X2}"),
                sourceSpaceId,
                sourceSha256,
                "canonical-firmware-config-general-parameters")
            : null;
        return known ?? ResolveMissingToken(
                output,
                TokenId,
                sourceSpaceId,
                sourceSha256,
                "canonical-firmware-config-general-parameters",
                issues,
                causes);
    }

    private static OutputNameTokenValue ResolveMissingToken(
        CompiledOutputNamingRequirement output,
        string tokenId,
        string? sourceSpaceId,
        string? sourceSha256,
        string parserId,
        List<CompositionIssue> issues,
        List<CompositionOutputNameIssueCause> causes)
    {
        CompiledOutputTokenRequirement requirement =
            output.TokenRequirements.Single(candidate =>
                StringComparer.Ordinal.Equals(candidate.TokenId, tokenId));
        bool hasPlaceholder =
            requirement.MissingPolicy == CompiledOutputTokenMissingPolicy.UsePlaceholder;
        string value = hasPlaceholder
            ? requirement.Placeholder!
            : string.Empty;
        CompositionIssue issue = new(
            hasPlaceholder
                ? "output-naming.metadata-unknown"
                : "output-naming.metadata-required",
            hasPlaceholder
                ? $"Output filename token '{tokenId}' could not be read from the accepted canonical metadata inspection; the compiled placeholder '{value}' was used."
                : $"Output filename token '{tokenId}' is required but unavailable from the accepted canonical metadata inspection.",
            sourceSpaceId,
            hasPlaceholder
                ? CompositionIssueSeverity.Warning
                : CompositionIssueSeverity.Error);
        issues.Add(issue);
        causes.Add(new CompositionOutputNameIssueCause(
            issue,
            new CompositionIssueCauseRef(CompositionIssueSource.OutputNaming, issue.Code, tokenId, parserId),
            tokenId,
            sourceSpaceId is null ? null : new CompositionIssueLocation(sourceSpaceId)));
        return new OutputNameTokenValue(
            tokenId,
            Value: null,
            sourceSpaceId,
            sourceSha256,
            parserId,
            MissingValue: value);
    }

    private static CompiledOutputTokenRequirement GetTokenRequirement(
        CompiledOutputNamingRequirement output,
        string tokenId,
        CompiledOutputTokenSourceKind sourceKind)
    {
        CompiledOutputTokenRequirement requirement =
            output.TokenRequirements.Single(candidate =>
                StringComparer.Ordinal.Equals(candidate.TokenId, tokenId));
        return requirement.SourceKind != sourceKind ||
               requirement.MetadataBindingId is null ||
               requirement.MetadataSpaceId is null
            ? throw new InvalidOperationException(
                $"Compiled output token '{tokenId}' does not retain its typed metadata source.")
            : requirement;
    }
}
