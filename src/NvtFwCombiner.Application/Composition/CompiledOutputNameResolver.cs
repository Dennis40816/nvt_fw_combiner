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
            tokenValues.Add(ResolveVersion(CompiledOutputTokenSourceKind.DpcmiVersion));
        }

        tokenValues.Add(ResolveVersion(CompiledOutputTokenSourceKind.FirmwareConfigTpVersion));
        tokenValues.Add(OutputNameTokenValue.ForDate(runDateLocal ?? startedAtUtc));
        OutputNamingSummary summary = CreateSummary(output, tokenValues, acceptedInspection, inputSummaries, startedAtUtc,
            isExplicitOverride ? requestedFileName : null, admission, markUnverified);
        return new OutputNameResolution(summary.ActualFileName, summary, issues, causes);

        OutputNameTokenValue ResolveVersion(CompiledOutputTokenSourceKind kind)
        {
            bool dp = kind == CompiledOutputTokenSourceKind.DpcmiVersion;
            string tokenId = dp ? "dp-version" : "tp-version";
            if (!dp && ctrlRamVersionEdit is { } draft)
            {
                return new OutputNameTokenValue(
                    tokenId,
                    FormattableString.Invariant($"{draft.FirmwareVersion:X2}{draft.FirmwareSubVersion:X2}"),
                    SourceAddressSpaceId: null,
                    AcceptedSnapshotSha256: null,
                    "accepted-ctrlram-version-draft");
            }

            CompiledOutputTokenRequirement requirement = output.TokenRequirements.Single(candidate =>
                StringComparer.Ordinal.Equals(candidate.TokenId, tokenId));
            if (dp && requirement.SourceKind == CompiledOutputTokenSourceKind.Unspecified)
            {
                return ResolveMissingToken(
                    requirement, tokenId, sourceSpaceId: null, sourceSha256: null,
                    "compiled-unspecified", issues, causes);
            }

            if (requirement.SourceKind != kind ||
                requirement.MetadataBindingId is null ||
                requirement.MetadataSpaceId is null)
            {
                throw new InvalidOperationException(
                    $"Compiled output token '{tokenId}' does not retain its typed metadata source.");
            }

            string parser = dp ? "canonical-dpcmi" : "canonical-firmware-config-general-parameters";
            string? space = null;
            string? hash = null;
            if (acceptedInspection is { } inspection && inspection.TryGetOutputNamingSource(
                    requirement.MetadataBindingId, requirement.MetadataSpaceId, inputSummaries,
                    out space, out hash))
            {
                if (dp && DpcmiMetadataProjector.TryProject(
                        inspection.Snapshot, requirement.MetadataBindingId, out DpcmiMetadataFacts cmi))
                {
                    return new OutputNameTokenValue(tokenId, cmi.VersionToken, space, hash, parser);
                }

                if (!dp && FirmwareConfigGeneralParametersProjector.TryProject(
                        inspection.Snapshot, requirement.MetadataBindingId,
                        out FirmwareConfigGeneralParametersFacts config) &&
                    config.IsTpFirmwareVersionComplementValid)
                {
                    string version = FormattableString.Invariant(
                        $"{config.TpFirmwareVersion:X2}{config.TpFirmwareSubVersion:X2}");
                    return new OutputNameTokenValue(tokenId, version, space, hash, parser);
                }
            }

            return ResolveMissingToken(requirement, tokenId, space, hash, parser, issues, causes);
        }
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

    private static OutputNameTokenValue ResolveMissingToken(
        CompiledOutputTokenRequirement requirement,
        string tokenId,
        string? sourceSpaceId,
        string? sourceSha256,
        string parserId,
        List<CompositionIssue> issues,
        List<CompositionOutputNameIssueCause> causes)
    {
        bool hasPlaceholder =
            requirement.MissingPolicy == CompiledOutputTokenMissingPolicy.UsePlaceholder;
        string value = hasPlaceholder
            ? requirement.Placeholder!
            : string.Empty;
        CompositionIssue issue = new(
            hasPlaceholder
                ? CompositionPlanningIssueCodes.OutputNamingMetadataUnknown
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

}
