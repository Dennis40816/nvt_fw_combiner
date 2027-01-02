using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class BuiltInCtrlRamAuthoringAdapter
{
    internal static CtrlRamReplaceRunContext CreateCtrlRamReplaceRunContext(
        IBuiltInFirmwareSource firmwareSource,
        ICompositionCapabilityExperience projection,
        string icId,
        string number,
        IReadOnlyDictionary<string, string> slotPaths,
        CtrlRamFirmwareVersionDraftState? firmwareVersionEdit,
        IReadOnlyDictionary<string, byte[]>? selectedInputBytes = null,
        CtrlRamCompilationPurpose purpose = CtrlRamCompilationPurpose.Execution)
    {
        var selection = IcNumberSelection.FromToken(number);
        List<CompositionIssue> validationIssues = [];
        List<CompiledInputArtifactInspectionFinding> findings = [];
        List<CompositionIssue> advisoryIssues = [];
        LegacyCombinerPostbuildProfile? postbuildProfile = null;
        LegacyCombinerPostbuildCommandPlan? commandPlan = null;
        FirmwareConfigVersionWritePlan? firmwareVersionWritePlan = null;
        FirmwareConfigMetadata? baseFirmwareConfig = null;
        IReadOnlyList<TpFlashMapRegion> regions = [];
        IReadOnlyList<TpCtrlRamPostbuildSource> sources = [];
        IReadOnlyList<TpCtrlRamPostbuildSource> selectedSources = [];
        TpFlashMapProfile? tpFlashMap = null;

        string? basePath = null;
        byte[]? baseBytes = null;
        long baseLength = 0;
        if (!slotPaths.TryGetValue(CompositionSlotIds.ReplaceBase, out string? suppliedBasePath) ||
            string.IsNullOrWhiteSpace(suppliedBasePath))
        {
            validationIssues.Add(new CompositionIssue(
                CompositionPlanningIssueCodes.InputMissing,
                "Base firmware BIN is required before DP/CtrlRAM Replace can run.",
                CompositionSlotIds.ReplaceBase));
        }
        else
        {
            basePath = Path.GetFullPath(suppliedBasePath);
            baseBytes = selectedInputBytes is null
                ? BuiltInFirmwareInspection.TryReadFirmwareImage(basePath)
                : selectedInputBytes.GetValueOrDefault(CompositionSlotIds.ReplaceBase);
            if (baseBytes is null)
            {
                validationIssues.Add(new CompositionIssue(
                    CompositionPlanningIssueCodes.InputArtifactReadFailed,
                    "Base firmware BIN path does not exist.",
                    CompositionSlotIds.ReplaceBase));
            }
            else
            {
                CapturedBase capturedBase = CapturedBase.From(baseBytes, firmwareSource.ReadCtrlRamBaseFooter(icId, baseBytes));
                if (capturedBase.Issue is { } footerIssue)
                {
                    validationIssues.Add(footerIssue);
                }
                if (capturedBase.Footer is not null)
                {
                    baseBytes = capturedBase.Payload.ToArray();
                }
                baseLength = baseBytes.LongLength;
                if (baseLength <= 0)
                {
                    validationIssues.Add(new CompositionIssue(
                        CompositionIssueCodes.InputAddressSpaceLengthMismatch,
                        "Base firmware BIN must not be empty.",
                        CompositionSlotIds.ReplaceBase));
                }

                if (BuiltInFirmwareInspection.TryReadFirmwareConfigBackupMetadata(
                        firmwareSource,
                        projection,
                        icId,
                        baseBytes,
                        out FirmwareConfigMetadata parsedFirmwareConfig))
                {
                    baseFirmwareConfig = parsedFirmwareConfig;
                    if (FirmwareConfigMetadataReader.CreateFallbackWriteRefusal(parsedFirmwareConfig, "postbuild") is { } fallbackRefusal)
                    {
                        validationIssues.Add(fallbackRefusal);
                    }
                }
            }
        }

        if (basePath is not null && baseLength > 0)
        {
            if (!BuiltInCommonFwSelector.TrySelect(icId, baseFirmwareConfig.HasValue, baseFirmwareConfig?.CommonFwVersion,
                    out BuiltInCommonFwSelection? commonFwSelection, out CompositionIssue? postbuildIssue))
            {
                validationIssues.Add(postbuildIssue!);
            }
            else
            {
                postbuildProfile = commonFwSelection!.PostbuildProfile;
                tpFlashMap = commonFwSelection.TpFlashMap;
                try
                {
                    if (!postbuildProfile!.TryResolvePlan(
                            selection, baseFirmwareConfig, out commandPlan, out CompositionIssue? selectionIssue))
                    {
                        validationIssues.Add(selectionIssue!);
                        if (selectionIssue!.Code == InputArtifactInspectionIssueCodes.TpChipCountRequired && baseFirmwareConfig is { } metadata)
                        {
                            findings.Add(CompiledInputArtifactInspectionFinding.FromIssue(selectionIssue, CompositionSlotIds.ReplaceBase,
                                CompositionAddressSpaceIds.ReferenceBase, FirmwareConfigChipCountDiagnostics.ChipNumberEvidence(
                                    metadata, CompositionAddressSpaceIds.ReferenceBase)));
                        }
                    }
                }
                catch (ArgumentException exception)
                {
                    validationIssues.Add(new CompositionIssue(
                        CompositionPlanningIssueCodes.ReplaceCtrlRamIcNumberUnsupported,
                        exception.Message,
                        "number"));
                }
            }
        }
        else if (BuiltInPostbuildProfileCatalog.GetProfiles(
                     IcIdentifier.Normalize(icId)).Count == 0)
        {
            validationIssues.Add(new CompositionIssue(
                CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildProfileMissing,
                $"No legacy Combiner postbuild profile is registered for {icId}.",
                "postbuild"));
        }

        if (commandPlan is not null &&
            baseFirmwareConfig is { } firmwareConfig &&
            firmwareConfig.ChipNumber != 0 &&
            commandPlan.TopologyCount != firmwareConfig.ChipNumber)
        {
            validationIssues.Add(new CompositionIssue(
                CompositionPlanningIssueCodes.ReplaceCtrlRamIcNumberMismatch,
                $"Selected Number is {commandPlan.TopologyCount} IC, but the base firmware FWConfig reports {firmwareConfig.ChipNumber} IC. Switch Number to the matching plan and review the CtrlRAM inputs before Build.",
                "number"));
        }

        if (commandPlan is not null &&
            baseFirmwareConfig is { } chipCountMetadata &&
            FirmwareConfigChipCountDiagnostics.CreateZeroIssue(
                chipCountMetadata,
                requirement: commandPlan.ChipCountRequirement,
                operationId: CompositionSlotIds.ReplaceBase,
                dependencyReason:
                    "Masked DiffDLM uses IC Count to resolve active records and the profile-owned FWConfig Backup policy.")
                is { } chipCountIssue)
        {
            if (StringComparer.Ordinal.Equals(chipCountIssue.Severity, CompositionIssueSeverity.Error))
            {
                validationIssues.Add(chipCountIssue);
                findings.Add(CompiledInputArtifactInspectionFinding.FromIssue(chipCountIssue, CompositionSlotIds.ReplaceBase,
                    CompositionAddressSpaceIds.ReferenceBase, FirmwareConfigChipCountDiagnostics.ChipNumberEvidence(
                        chipCountMetadata, CompositionAddressSpaceIds.ReferenceBase)));
            }
            else
            {
                advisoryIssues.Add(chipCountIssue);
            }
        }

        // If plan selection failed, there is no source list to validate.
        if (commandPlan is not null || postbuildProfile is null)
        {
            sources = commandPlan is null
                ? BuiltInTpFlashMapCatalog.GetPostbuildCtrlRamSourcesOf(
                    tpFlashMap,
                    selection,
                    postbuildProfile)
                : BuiltInTpFlashMapCatalog.GetPostbuildCtrlRamSourcesOf(
                    tpFlashMap,
                    commandPlan);
            regions = [.. sources.SelectMany(source => source.Regions)
                .DistinctBy(region => region.RegionId, StringComparer.Ordinal)
                .OrderBy(region => region.Range.Start)];

            if (regions.Count == 0)
            {
                validationIssues.Add(new CompositionIssue(
                    CompositionPlanningIssueCodes.ReplaceCtrlRamNoMappedRegion,
                    $"No postbuild-mapped CtrlRAM region is available for {icId} / {number}.",
                    ExperienceIds.CtrlRamReplace));
            }

            HashSet<string> availableSourceSlots =
            [
                .. sources.Select(source => DynamicCtrlRamReplacementIds.Create(source.SourceId)),
            ];
            foreach ((string slotId, string path) in slotPaths.Where(pair =>
                         pair.Key.StartsWith(
                             CompositionAddressSpaceIds.DynamicCtrlRamReplacementPrefix,
                             StringComparison.Ordinal) &&
                         !string.IsNullOrWhiteSpace(pair.Value) &&
                         !availableSourceSlots.Contains(pair.Key)))
            {
                validationIssues.Add(new CompositionIssue(
                    CompositionPlanningIssueCodes.ReplaceCtrlRamSourceUnavailable,
                    $"CtrlRAM source '{slotId}' is unavailable for the resolved {icId} / {number} route.",
                    slotId));
            }

            selectedSources =
            [
                .. sources
                    .Where(source => slotPaths.TryGetValue(DynamicCtrlRamReplacementIds.Create(source.SourceId), out string? path) &&
                        !string.IsNullOrWhiteSpace(path)),
            ];
            if (selectedSources.Count == 0)
            {
                validationIssues.Add(new CompositionIssue(
                    CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput,
                    "Select at least one CtrlRAM replacement BIN.",
                    ExperienceIds.CtrlRamReplace));
            }
        }

        Dictionary<string, long> selectedSourceLengths = new(StringComparer.Ordinal);
        foreach (TpCtrlRamPostbuildSource source in selectedSources)
        {
            string slotId = DynamicCtrlRamReplacementIds.Create(source.SourceId);
            string path = Path.GetFullPath(slotPaths[slotId]);
            byte[]? selectedBytes = selectedInputBytes?.GetValueOrDefault(slotId);
            if ((selectedInputBytes is not null && selectedBytes is null) ||
                (selectedInputBytes is null && !File.Exists(path)))
            {
                validationIssues.Add(new CompositionIssue(
                    CompositionPlanningIssueCodes.InputArtifactReadFailed,
                    $"CtrlRAM source '{source.SourceFileName}' does not exist.",
                    slotId));
                continue;
            }

            long length = selectedBytes?.LongLength ?? new FileInfo(path).Length;
            LegacyCombinerBlockArgument? unsafeBlock = source.Blocks.FirstOrDefault(block =>
                block.SourceOffset > 0 && checked(block.SourceOffset + block.FirmwareRange.Length) > length);
            LegacyCombinerDiffDlmPolicy? diffDlmPolicy =
                commandPlan?.DiffDlmPolicy is { } candidate &&
                StringComparer.Ordinal.Equals(candidate.SourceFileName, source.SourceFileName)
                    ? candidate
                    : null;
            LegacyCombinerBlockArgument? missingActiveDlmBlock =
                diffDlmPolicy is null
                    ? null
                    : source.Blocks.FirstOrDefault(block =>
                        checked(block.SourceOffset + block.FirmwareRange.Length) > length);
            long? requiredActiveRecordPrefix = diffDlmPolicy?.GetRequiredSourceLength(
                commandPlan!.TopologyCount);
            bool missingCompleteActiveRecord =
                requiredActiveRecordPrefix is { } requiredPrefix &&
                length < requiredPrefix;
            if (length <= 0 ||
                unsafeBlock is not null ||
                missingActiveDlmBlock is not null ||
                missingCompleteActiveRecord)
            {
                validationIssues.Add(new CompositionIssue(
                    CompositionIssueCodes.InputAddressSpaceLengthMismatch,
                    length <= 0
                        ? $"CtrlRAM source '{source.SourceFileName}' must not be empty."
                        : missingCompleteActiveRecord
                            ? $"DiffDLM source is too short for {commandPlan!.TopologyCount} IC: complete active records require 0x{requiredActiveRecordPrefix!.Value:X} bytes, but the selected file has 0x{length:X} bytes."
                        : missingActiveDlmBlock is not null
                            ? $"DiffDLM source is missing active record '{missingActiveDlmBlock.BlockId}' ending at 0x{checked(missingActiveDlmBlock.SourceOffset + missingActiveDlmBlock.FirmwareRange.Length):X}."
                        : $"CtrlRAM source '{source.SourceFileName}' is too short for nonzero source offset 0x{unsafeBlock!.SourceOffset:X} and section length {unsafeBlock.FirmwareRange.Length} bytes.",
                    slotId));
                LegacyCombinerBlockArgument? incompleteBlock = missingActiveDlmBlock ?? unsafeBlock;
                ByteRange? sourceRange = length <= 0 ? null
                    : missingCompleteActiveRecord ? new ByteRange(0, requiredActiveRecordPrefix!.Value)
                    : new ByteRange(incompleteBlock!.SourceOffset, incompleteBlock.FirmwareRange.Length);
                findings.Add(CompiledInputArtifactInspectionFinding.FromIssue(validationIssues[^1], slotId, slotId,
                    new InputDiagnosticEvidence(slotId, length, sourceRange?.EndExclusive, sourceRange, null)));
                continue;
            }

            selectedSourceLengths.Add(source.SourceId, Math.Min(length, source.RequiredLength));
        }

        BuiltInCtrlRamRoute? selectedRoute = null;
        if (commandPlan is not null && baseLength > 0)
        {
            long requiredCapacity = LegacyCombinerPostbuildPlanCompiler.CalculateRequiredCapacity(
                commandPlan,
                selectedSources.SelectMany(source => source.Regions).Select(region => region.Range));
            if (baseLength < requiredCapacity)
            {
                validationIssues.Add(new CompositionIssue(
                    CompositionIssueCodes.InputAddressSpaceLengthMismatch,
                    $"Base firmware BIN is too short for {icId} / {number} CtrlRAM postbuild (actual {baseLength} bytes, required at least {requiredCapacity} bytes).",
                    CompositionSlotIds.ReplaceBase));
                findings.Add(CompiledInputArtifactInspectionFinding.FromIssue(validationIssues[^1], CompositionSlotIds.ReplaceBase,
                    CompositionAddressSpaceIds.ReferenceBase, new InputDiagnosticEvidence(CompositionAddressSpaceIds.ReferenceBase,
                        baseLength, requiredCapacity, new ByteRange(0, requiredCapacity), null)));
            }
            else
            {
                BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute> route = firmwareSource.ReadCtrlRamRoute(commandPlan, baseLength);
                foreach (CompositionIssue issue in route.GetIssues())
                {
                    validationIssues.Add(issue);
                    if (issue.Code == CompositionIssueCodes.InputAddressSpaceLengthMismatch &&
                        issue.OperationId == CompositionSlotIds.ReplaceBase)
                    {
                        IEnumerable<long>? allowed = route is BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Refused
                        { Refusal.ReferenceLength: { } lengthRefusal } && ReferenceEquals(lengthRefusal.Issue, issue)
                            ? lengthRefusal.AllowedLengths : null;
                        findings.Add(CompiledInputArtifactInspectionFinding.FromIssue(issue, CompositionSlotIds.ReplaceBase,
                            CompositionAddressSpaceIds.ReferenceBase, new InputDiagnosticEvidence(CompositionAddressSpaceIds.ReferenceBase,
                                baseLength, null, null, null, allowed)));
                    }
                }
                selectedRoute = (route as BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Available)?.Value;
                if (selectedRoute?.SourceEnvelope is { } envelope && !envelope.ExpectedOuterLengths.Contains(baseLength))
                {
                    advisoryIssues.Add(new CompositionIssue(envelope.UnexpectedLengthIssueCode,
                        $"Base firmware BIN length 0x{baseLength:X} is not a standard {icId} outer length; every byte beyond the 0x{envelope.LayoutTemplateCapacity:X} layout template is kept unchanged.",
                        CompositionSlotIds.ReplaceBase, CompositionIssueSeverity.Warning));
                }
            }
        }

        if (firmwareVersionEdit is not null && baseBytes is not null && commandPlan is not null &&
            baseFirmwareConfig is { } backupMetadata &&
            !TryCreateCtrlRamFirmwareVersionWritePlan(
                backupMetadata,
                postbuildProfile!,
                tpFlashMap,
                commandPlan,
                firmwareVersionEdit,
                baseBytes,
                out firmwareVersionWritePlan,
                out CompositionIssue? firmwareVersionIssue))
        {
            validationIssues.Add(firmwareVersionIssue!);
        }
        else if (firmwareVersionEdit is not null && basePath is not null && commandPlan is not null &&
                 firmwareVersionWritePlan is null)
        {
            validationIssues.Add(new CompositionIssue(
                CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareVersionSourceInvalid,
                "TP FW version editing requires readable metadata from the canonical NVT Backup.",
                CompositionSlotIds.ReplaceBase));
        }

        if (purpose == CtrlRamCompilationPurpose.InputInspection &&
            selectedInputBytes is not null && validationIssues.Count > 0 &&
            validationIssues.All(issue =>
                issue.Code == CompositionPlanningIssueCodes.InputArtifactReadFailed &&
                issue.OperationId is { } slotId &&
                selectedSources.Any(source =>
                    DynamicCtrlRamReplacementIds.Create(source.SourceId) == slotId &&
                    !selectedInputBytes.ContainsKey(slotId))))
        {
            foreach (TpCtrlRamPostbuildSource source in selectedSources.Where(source =>
                         !selectedInputBytes.ContainsKey(DynamicCtrlRamReplacementIds.Create(source.SourceId))))
            {
                selectedSourceLengths.Add(source.SourceId, source.RequiredLength);
            }
            validationIssues.Clear();
        }

        return new CtrlRamReplaceRunContext(
            commandPlan is { Profile.TopologySource: TopologySelectionSource.Derived } derivedPlan
                ? IcNumberSelection.FromToken(derivedPlan.Selector.Token)
                : selection,
            firmwareVersionEdit,
            basePath,
            baseBytes,
            postbuildProfile,
            commandPlan,
            selectedRoute,
            firmwareVersionWritePlan,
            regions,
            sources,
            selectedSources,
            selectedSourceLengths,
            validationIssues,
            advisoryIssues)
        {
            Findings = Array.AsReadOnly(findings.ToArray()),
        };
    }

    internal sealed record CtrlRamReplaceRunContext(
        IcNumberSelection Selection,
        CtrlRamFirmwareVersionDraftState? FirmwareVersionDraft,
        string? BasePath,
        byte[]? BaseBytes,
        LegacyCombinerPostbuildProfile? PostbuildProfile,
        LegacyCombinerPostbuildCommandPlan? CommandPlan,
        BuiltInCtrlRamRoute? Route,
        FirmwareConfigVersionWritePlan? FirmwareVersionWritePlan,
        IReadOnlyList<TpFlashMapRegion> Regions,
        IReadOnlyList<TpCtrlRamPostbuildSource> Sources,
        IReadOnlyList<TpCtrlRamPostbuildSource> SelectedSources,
        IReadOnlyDictionary<string, long> SelectedSourceLengths,
        IReadOnlyList<CompositionIssue> ValidationIssues,
        IReadOnlyList<CompositionIssue> AdvisoryIssues)
    {
        internal IReadOnlyList<CompiledInputArtifactInspectionFinding> Findings { get; init; } = [];
    }
}
