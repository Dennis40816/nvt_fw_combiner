using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.Files;
using System.Text.RegularExpressions;

namespace NvtFwCombiner.Infrastructure.Composition;

/// <summary>Single built-in firmware inspection owner over one canonical runtime publication.</summary>
internal sealed partial class BuiltInFirmwareInspection : IFirmwareInspection
{
    private const int FirmwareIcHintHeaderProbeLength = 256 * 1024;
    private readonly IBuiltInFirmwareSource _firmwareSource;
    private readonly IFirmwareMetadataPlanAuthorityResolver _metadataPlanAuthority;
    private readonly ICompositionCapabilityExperience _projection;
    private readonly ICompiledInputSlotInspector<FirmwareInspectionStatusBatch>
        _standardMergeAuthoring;
    private readonly IAbMergeInputSlotInspector
        _abMergeAuthoring;
    private readonly ICompiledInputSlotInspector<FirmwareInspectionStatusBatch>
        _ctrlRamAuthoring;
    private readonly ISelectedFileContentInspector _contentInspector;
    private readonly IFirmwareArtifactClassificationResolver _artifactClassification;

    internal BuiltInFirmwareInspection(
        IBuiltInFirmwareSource firmwareSource,
        IFirmwareMetadataPlanAuthorityResolver metadataPlanAuthority,
        ICompositionCapabilityExperience projection,
        ICompiledInputSlotInspector<FirmwareInspectionStatusBatch> standardMergeAuthoring,
        IAbMergeInputSlotInspector abMergeAuthoring,
        ICompiledInputSlotInspector<FirmwareInspectionStatusBatch> ctrlRamAuthoring,
        IFirmwareArtifactClassificationResolver artifactClassification,
        ISelectedFileContentInspector? contentInspector = null)
    {
        _firmwareSource = firmwareSource ?? throw new ArgumentNullException(nameof(firmwareSource));
        _metadataPlanAuthority = metadataPlanAuthority ??
            throw new ArgumentNullException(nameof(metadataPlanAuthority));
        _projection = projection ?? throw new ArgumentNullException(nameof(projection));
        _standardMergeAuthoring = standardMergeAuthoring ??
            throw new ArgumentNullException(nameof(standardMergeAuthoring));
        _abMergeAuthoring = abMergeAuthoring ??
            throw new ArgumentNullException(nameof(abMergeAuthoring));
        _ctrlRamAuthoring = ctrlRamAuthoring ??
            throw new ArgumentNullException(nameof(ctrlRamAuthoring));
        _artifactClassification = artifactClassification ??
            throw new ArgumentNullException(nameof(artifactClassification));
        _contentInspector = contentInspector ?? new FileContentSnapshotInspector();
    }

    public CtrlRamInspectionDisplay ProjectCtrlRamInspectionDisplay(
        string icId,
        string numberToken,
        FirmwareConfigMetadataSnapshot? baseFirmware)
    {
        return ProjectCtrlRamInspectionDisplay(
            this,
            icId,
            numberToken,
            baseFirmware);
    }

    /// <summary>Reads every distinct selected path once and returns named immutable projections.</summary>
    internal static IReadOnlyList<FirmwareInspectionSnapshotResult> InspectFirmwareBatch(
        BuiltInFirmwareInspection inspection,
        string icId,
        IReadOnlyList<FirmwareInspectionSnapshotInput> inputs)
    {
        return InspectFirmwareBatch(
            inspection,
            icId,
            inputs,
            TryReadFirmwareImage);
    }

    internal static IReadOnlyList<FirmwareInspectionSnapshotResult> InspectFirmwareBatch(
        BuiltInFirmwareInspection inspection,
        string icId,
        IReadOnlyList<FirmwareInspectionSnapshotInput> inputs,
        Func<string, byte[]?> readFirmwareImage,
        FirmwareInspectionDispatch dispatch = FirmwareInspectionDispatch.TypedApplicable,
        AbMergeInspectionBatch? capturedAbBatch = null)
    {
        ValidateInspectionInputs(icId, inputs);
        ArgumentNullException.ThrowIfNull(readFirmwareImage);

        var images = new Dictionary<string, byte[]?>(StringComparer.Ordinal);
        byte[]? ReadOnce(string path)
        {
            if (!images.TryGetValue(path, out byte[]? image))
            {
                image = readFirmwareImage(path);
                images.Add(path, image);
            }

            return image;
        }

        bool inspectAll = dispatch == FirmwareInspectionDispatch.AllStrategiesBaseline;
        FirmwareInspectionStatusBatch standardMergeInputBatch = inspectAll ||
            inputs.Any(static input => input.StandardMergeAddressSpaceId is not null)
                ? inspection._standardMergeAuthoring.InspectInputSlots(icId, inputs, ReadOnce)
                : FirmwareInspectionStatusBatch.Empty;
        FirmwareInspectionStatusBatch ctrlRamInputBatch = inspectAll ||
            inputs.Any(static input => input.CtrlRamReplaceAddressSpaceId is not null)
                ? inspection._ctrlRamAuthoring.InspectInputSlots(icId, inputs, ReadOnce)
                : FirmwareInspectionStatusBatch.Empty;
        AbMergeInspectionBatch abMergeInputBatch = capturedAbBatch ??
            (inputs.Any(static input => input.AbMergeAddressSpaceId is not null)
                ? throw new InvalidOperationException("AB assembly requires the explicitly captured asynchronous inspection batch.")
                : AbMergeInspectionBatch.Empty);
        List<FirmwareInspectionSnapshotResult> results = [];
        foreach (FirmwareInspectionSnapshotInput input in inputs)
        {
            byte[]? primaryImage = ReadOnce(input.Path);
            _ = standardMergeInputBatch.Statuses.TryGetValue(
                input.InspectionId, out AuthoringInputSlotStatus? standardMergeStatus);
            FirmwareMetadataPlanAuthority metadataAuthority = primaryImage is null
                ? FirmwareMetadataPlanAuthority.NotApplicable
                : inspection._metadataPlanAuthority.Resolve(
                    icId,
                    input,
                    primaryImage.LongLength,
                    standardMergeInputBatch,
                    ctrlRamInputBatch);
            FirmwareInspectionSnapshot snapshot = InspectFirmware(
                inspection,
                icId,
                input.Path,
                input.TpPath,
                input.CtrlRamRequest,
                ReadOnce,
                input.ExactCapability,
                input.StandardMergeAddressSpaceId,
                metadataAuthority,
                input.CtrlRamReplaceAddressSpaceId == CompositionAddressSpaceIds.ReferenceBase
                    ? ctrlRamInputBatch.CtrlRamBaseInspection : null,
                input.StandardMergeAddressSpaceId is not null
                    ? standardMergeStatus?.TpSvnObservations ?? [] : null);
            if (!string.IsNullOrWhiteSpace(input.AbMergeAddressSpaceId))
            {
                AuthoringInputSlotStatus status = abMergeInputBatch.Statuses[input.InspectionId];
                AbMergeInputFacts abFacts = abMergeInputBatch.Facts[input.InspectionId];
                byte? commonEventBuffer = null;
                if ((input.AbMergeAddressSpaceId is CompositionAddressSpaceIds.TpAInput or
                    CompositionAddressSpaceIds.TpBInput) &&
                    abFacts.EventBufferFormat is null &&
                    primaryImage is not null &&
                    snapshot.FirmwareConfig is { IsFirmwareVersionBarValid: true } config &&
                    snapshot.FileStamp is { } imageStamp &&
                    status.FileStamp == imageStamp &&
                    status.AcceptedBytes is { } accepted &&
                    accepted.Span.SequenceEqual(primaryImage) &&
                    !status.BlocksBuild &&
                    abMergeInputBatch.Catalog is { } catalog &&
                    status.ResolutionToken == catalog.ResolutionToken &&
                    !abMergeInputBatch.Issues.Any(static issue =>
                        issue.Code == AuthoringSessionIssueCodes.StaleInspection))
                {
                    commonEventBuffer = inspection._artifactClassification.ReadCommonEventBufferFormatForTp(
                        icId, status.ResolutionToken, primaryImage, config.FirmwareConfigBackupStart);
                }
                snapshot = snapshot with
                {
                    AbMergeFacts = abFacts,
                    LdcVersion = input.AbMergeAddressSpaceId == CompositionAddressSpaceIds.LdcInput
                        ? abMergeInputBatch.LdcVersion : null,
                    AbCommonEventBufferFormatVersion = commonEventBuffer,
                    InputSlotStatus = status,
                    InputSlotCatalog = abMergeInputBatch.Catalog,
                    AuthoringCompilationIssues = abMergeInputBatch.Issues,
                };
            }

            if (input.StandardMergeAddressSpaceId is not null)
            {
                snapshot = snapshot with
                {
                    InputSlotStatus = standardMergeStatus,
                    LdcVersion = input.StandardMergeAddressSpaceId == CompositionAddressSpaceIds.LdcInput
                        ? standardMergeInputBatch.LdcVersion : null,
                    InputSlotCatalog = standardMergeInputBatch.Catalog,
                    AuthoringCompilationIssues = standardMergeInputBatch.Issues,
                };
            }

            if (input.CtrlRamReplaceAddressSpaceId is not null)
            {
                _ = ctrlRamInputBatch.Statuses.TryGetValue(
                    input.InspectionId,
                    out AuthoringInputSlotStatus? ctrlRamStatus);
                snapshot = snapshot with
                {
                    InputSlotStatus = ctrlRamStatus,
                    InputSlotCatalog = ctrlRamInputBatch.Catalog,
                    AuthoringCompilationIssues = input.CtrlRamReplaceAddressSpaceId == CompositionAddressSpaceIds.ReferenceBase ? ctrlRamInputBatch.Issues : [],
                    AuthoringCompilationFindings = Array.AsReadOnly<CompiledInputArtifactInspectionFinding>([.. ctrlRamInputBatch.Findings.Where(finding =>
                        finding.Identity.AddressSpaceId == input.CtrlRamReplaceAddressSpaceId)]),
                    CtrlRamBaseInspection = input.CtrlRamReplaceAddressSpaceId == CompositionAddressSpaceIds.ReferenceBase
                        ? ctrlRamInputBatch.CtrlRamBaseInspection : null,
                    CtrlRamBaseDiscoveryReadiness =
                        ctrlRamInputBatch.CtrlRamBaseDiscovery is { } discovery &&
                        StringComparer.Ordinal.Equals(discovery.InspectionId, input.InspectionId)
                            ? discovery.Readiness
                            : CtrlRamBaseDiscoveryReadiness.NotApplicable,
                };
            }

            results.Add(new FirmwareInspectionSnapshotResult(input.InspectionId, snapshot));
        }

        return results;
    }

    private static void ValidateInspectionInputs(
        string icId,
        IReadOnlyList<FirmwareInspectionSnapshotInput> inputs)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        ArgumentNullException.ThrowIfNull(inputs);
        var inspectionIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (FirmwareInspectionSnapshotInput? input in inputs)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentException.ThrowIfNullOrWhiteSpace(input.InspectionId);
            ArgumentException.ThrowIfNullOrWhiteSpace(input.Path);
            if (!inspectionIds.Add(input.InspectionId))
            {
                throw new ArgumentException(
                    $"Duplicate firmware inspection id '{input.InspectionId}'.",
                    nameof(inputs));
            }
        }
    }

    internal static FirmwareInspectionSnapshot InspectFirmware(
        BuiltInFirmwareInspection inspection,
        string icId,
        string path,
        string? tpPath,
        CtrlRamInspectionRequest? ctrlRamRequest,
        Func<string, byte[]?> readFirmwareImage,
        ResolvedCapability? exactCapability = null,
        string? standardMergeAddressSpaceId = null,
        FirmwareMetadataPlanAuthority? metadataAuthority = null,
        CtrlRamBaseInspection? baseInspection = null,
        IReadOnlyList<AuthoringTpSvnObservation>? tpSvnObservations = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(readFirmwareImage);

        Match fileNameMatch = FirmwareIcHintMarker().Match(Path.GetFileNameWithoutExtension(path));
        string? detectedIcId = fileNameMatch.Success
            ? $"NT{fileNameMatch.Groups["ic"].Value}"
            : null;
        FirmwareIcHintSource detectedIcHintSource = fileNameMatch.Success
            ? FirmwareIcHintSource.FileName
            : FirmwareIcHintSource.Unknown;
        byte[]? image = readFirmwareImage(path);
        if (image is null)
        {
            return new FirmwareInspectionSnapshot(detectedIcId, null, null, null, null, null)
            {
                DetectedIcHintSource = detectedIcHintSource,
            };
        }

        metadataAuthority ??= inspection._metadataPlanAuthority.Resolve(
            icId,
            new FirmwareInspectionSnapshotInput(
                "direct",
                path,
                tpPath,
                CtrlRamRequest: ctrlRamRequest,
                StandardMergeAddressSpaceId: standardMergeAddressSpaceId,
                ExactCapability: exactCapability),
            image.LongLength,
            FirmwareInspectionStatusBatch.Empty,
            FirmwareInspectionStatusBatch.Empty);

        byte[]? tpImage = string.IsNullOrWhiteSpace(tpPath)
            ? null
            : string.Equals(path, tpPath, StringComparison.Ordinal)
                ? image
                : readFirmwareImage(tpPath);
        bool isAbReference = baseInspection?.Kind == CtrlRamBaseKind.AbFlash;
        FirmwareConfigMetadata? firmwareConfig =
            !isAbReference && TryReadFirmwareConfigMetadataFromImage(
                inspection._firmwareSource,
                inspection._projection,
                icId,
                image,
                out FirmwareConfigMetadata metadata)
                    ? metadata
                    : null;
        CompiledFirmwareArtifactClassification? artifactClassification =
            isAbReference ? null : inspection._artifactClassification.Resolve(icId, exactCapability, image);
        BaseFirmwareArtifactKind artifactKind = artifactClassification?.Kind switch
        {
            CompiledFirmwareArtifactKind.TpFirmware => BaseFirmwareArtifactKind.TpFirmware,
            CompiledFirmwareArtifactKind.FlashCode => BaseFirmwareArtifactKind.FlashCode,
            CompiledFirmwareArtifactKind.Unknown or null => BaseFirmwareArtifactKind.Unknown,
            _ => throw new InvalidOperationException("Unknown compiled firmware artifact kind."),
        };
        bool shouldProjectDpMetadata = !isAbReference && artifactClassification?.IsDpMetadataApplicable != false;
        LegacyCombinerPostbuildProfile? postbuildProfile = TryResolvePostbuildProfileForDisplay(
            inspection._projection,
            icId,
            firmwareConfig,
            out LegacyCombinerPostbuildProfile? resolvedProfile)
                ? resolvedProfile
                : null;
        CtrlRamInspectionDisplay? ctrlRamDisplay = ctrlRamRequest is { } request
            ? isAbReference
                ? ProjectCtrlRamInspectionDisplay(inspection, icId, request.NumberToken,
                    baseInspection!.Banks.FirstOrDefault(static bank => bank.FirmwareConfig is not null)?.FirmwareConfig)
                : BuiltInCtrlRamAuthoringAdapter.CreateDisplay(
                icId,
                request.NumberToken,
                postbuildProfile,
                firmwareConfig?.CommonFwVersion,
                hasReadableBase: true)
            : null;
        (DpVersionMetadata? Version,
            CmiDpCodeMetadata? Cmi,
            FirmwareMetadataPrerequisite? Prerequisite)
            dpMetadata = shouldProjectDpMetadata
                ? ReadDpMetadata(
                    image,
                    string.Equals(path, tpPath, StringComparison.Ordinal) ? null : tpImage,
                    standardMergeAddressSpaceId,
                    !string.IsNullOrWhiteSpace(tpPath) &&
                        !string.Equals(path, tpPath, StringComparison.Ordinal),
                    metadataAuthority)
                : (null, null, null);
        if (detectedIcId is null && DetectFirmwareIcHintFromHeader(image) is { } headerHint)
        {
            detectedIcId = headerHint;
            detectedIcHintSource = FirmwareIcHintSource.PrintableHeader;
        }

        FileStamp imageStamp = FileStamp.FromBytes(image);
        bool isCurrentStandardBase = baseInspection is not null &&
            baseInspection.Kind is CtrlRamBaseKind.StandardTp or CtrlRamBaseKind.StandardFlash &&
            baseInspection.ReferenceStamp == imageStamp &&
            inspection._artifactClassification.IsCurrent(baseInspection.ResolutionToken) &&
            baseInspection.Issues.All(static issue => issue.Code != AuthoringSessionIssueCodes.StaleInspection);
        byte? standardEventBufferFormat = baseInspection is not null
            ? isCurrentStandardBase
                ? baseInspection.StandardEventBufferFormatVersion
                : null
            : StringComparer.Ordinal.Equals(standardMergeAddressSpaceId, CompositionAddressSpaceIds.TpInput) &&
              metadataAuthority.IsApplicable && metadataAuthority.Plan is { } standardPlan &&
              firmwareConfig is { IsFirmwareVersionBarValid: true } config
                ? FirmwareConfigGeneralParametersProjector.ReadGeneralParameters(
                    standardPlan, image, config.StructureStart)?.EventBufferFormatVersion
                : null;
        // TP-SVN-MODEL-1113-01: transport only; the Standard Base stamp comes from its same-capture
        // classification, and the Standard TP stamp from the exact plan. Neither depends on FWConfig validity.
        TpSvnObservation? standardTpSvn = baseInspection is not null
            ? isCurrentStandardBase ? baseInspection.StandardTpSvn : null
            : tpSvnObservations is not null ? tpSvnObservations.SingleOrDefault()?.Observation
            : StringComparer.Ordinal.Equals(standardMergeAddressSpaceId, CompositionAddressSpaceIds.TpInput) &&
              metadataAuthority.IsApplicable && metadataAuthority.Plan is { } svnPlan
                ? TpSvnMetadataProjector.Read(svnPlan, CompositionAddressSpaceIds.TpInput, image)
                : null;

        return new FirmwareInspectionSnapshot(
            detectedIcId,
            ReadFirmwareConfigMetadata(firmwareConfig, postbuildProfile),
            dpMetadata.Version,
            dpMetadata.Cmi,
            ReadFirmwareContextSuggestion(inspection._projection, icId, firmwareConfig),
            ctrlRamDisplay,
            artifactKind)
        {
            DetectedIcHintSource = detectedIcHintSource,
            ArtifactClassification = artifactClassification,
            FileStamp = imageStamp,
            Capture = new FirmwareInspectionCapture(imageStamp, image),
            StandardEventBufferFormatVersion = standardEventBufferFormat,
            StandardTpSvn = standardTpSvn,
            DpMetadataPrerequisite = dpMetadata.Prerequisite,
        };
    }

    /// <summary>Reprojects CtrlRAM display state from an existing immutable firmware inspection.</summary>
    internal static CtrlRamInspectionDisplay ProjectCtrlRamInspectionDisplay(
        BuiltInFirmwareInspection inspection,
        string icId,
        string number,
        FirmwareConfigMetadataSnapshot? firmwareConfig)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        ArgumentException.ThrowIfNullOrWhiteSpace(number);

        LegacyCombinerPostbuildProfile? postbuildProfile = TryResolvePostbuildProfileForDisplay(
            inspection._projection,
            icId,
            firmwareConfig?.CommonFwVersion,
            out LegacyCombinerPostbuildProfile? resolvedProfile)
                ? resolvedProfile
                : null;
        return BuiltInCtrlRamAuthoringAdapter.CreateDisplay(
            icId,
            number,
            postbuildProfile,
            firmwareConfig?.CommonFwVersion,
            hasReadableBase: true);
    }

    internal static FirmwareConfigMetadataSnapshot? ReadFirmwareConfigMetadata(
        IBuiltInFirmwareSource firmwareSource,
        ICompositionCapabilityExperience projection,
        string icId,
        ReadOnlySpan<byte> image)
    {
        if (!TryReadFirmwareConfigMetadataFromImage(
                firmwareSource,
                projection,
                icId,
                image,
                out FirmwareConfigMetadata firmwareConfig))
        {
            return null;
        }

        LegacyCombinerPostbuildProfile? postbuildProfile = TryResolvePostbuildProfileForDisplay(
            projection,
            icId,
            firmwareConfig,
            out LegacyCombinerPostbuildProfile? resolvedProfile)
                ? resolvedProfile
                : null;
        return ReadFirmwareConfigMetadata(firmwareConfig, postbuildProfile);
    }

    private static FirmwareConfigMetadataSnapshot? ReadFirmwareConfigMetadata(
        FirmwareConfigMetadata? metadata,
        LegacyCombinerPostbuildProfile? postbuildProfile)
    {
        return metadata is { } firmwareConfig
            ? new FirmwareConfigMetadataSnapshot(
                firmwareConfig.StructureStart,
                firmwareConfig.CommonFwVersion,
                firmwareConfig.FirmwareVersion,
                firmwareConfig.FirmwareVersionBar,
                firmwareConfig.IsFirmwareVersionBarValid,
                firmwareConfig.FirmwareSubVersion,
                firmwareConfig.ChipNumber,
                firmwareConfig.ProjectId,
                postbuildProfile?.DisplayCategory,
                firmwareConfig.Hardware)
            : null;
    }

    private static FirmwareContextSuggestion? ReadFirmwareContextSuggestion(
        ICompositionCapabilityExperience projection,
        string icId,
        FirmwareConfigMetadata? metadata)
    {
        return metadata is { ChipNumber: not 0 } firmwareConfig &&
            TryResolveNumberTokenForFirmwareConfig(
                projection,
                icId,
                firmwareConfig,
                out string? numberToken)
                ? new FirmwareContextSuggestion(
                    icId,
                    numberToken!,
                    firmwareConfig.ChipNumber,
                    firmwareConfig.CommonFwVersion,
                    firmwareConfig.ProjectId)
                : null;
    }

    private static bool TryReadFirmwareConfigMetadataFromImage(
        IBuiltInFirmwareSource firmwareSource,
        ICompositionCapabilityExperience projection,
        string icId,
        ReadOnlySpan<byte> image,
        out FirmwareConfigMetadata metadata)
    {
        metadata = default;
        return projection.IsKnownIcId(icId) &&
            FirmwareConfigMetadataReader.TryReadBackup(image, ResolveCtrlRamBaseNvtEndFlag(firmwareSource, icId), out metadata, out _);
    }

    private static bool TryResolvePostbuildProfileForDisplay(
        ICompositionCapabilityExperience projection,
        string icId,
        FirmwareConfigMetadata? metadata,
        out LegacyCombinerPostbuildProfile? postbuildProfile)
    {
        return TryResolvePostbuildProfileForDisplay(
            projection,
            icId,
            metadata?.CommonFwVersion,
            out postbuildProfile);
    }

    private static bool TryResolvePostbuildProfileForDisplay(
        ICompositionCapabilityExperience projection,
        string icId,
        string? commonFwVersion,
        out LegacyCombinerPostbuildProfile? postbuildProfile)
    {
        if (!projection.IsKnownIcId(icId))
        {
            postbuildProfile = null;
            return false;
        }

        IReadOnlyList<LegacyCombinerPostbuildProfile> profiles =
            BuiltInPostbuildProfileCatalog.GetProfiles(
                IcIdentifier.Normalize(icId));
        postbuildProfile = null;
        if (profiles.Count == 0)
        {
            return false;
        }

        if (profiles.Count == 1)
        {
            postbuildProfile = profiles[0];
            return true;
        }

        return !string.IsNullOrWhiteSpace(commonFwVersion) &&
            BuiltInPostbuildProfileCatalog.TrySelectProfileForCommonFwVersion(
                IcIdentifier.Normalize(icId),
                commonFwVersion,
                out postbuildProfile,
                out _);
    }

    private static string? DetectFirmwareIcHintFromHeader(ReadOnlySpan<byte> image)
    {
        int length = Math.Min(image.Length, FirmwareIcHintHeaderProbeLength);
        ReadOnlySpan<byte> probe = image[..length];
        for (int index = 0; index <= probe.Length - 5; index++)
        {
            if (probe[index] != (byte)'5' ||
                probe[index + 1] != (byte)'1' ||
                probe[index + 2] != (byte)'9' ||
                !IsAsciiDigit(probe[index + 3]) ||
                !IsAsciiDigit(probe[index + 4]))
            {
                continue;
            }

            if (index > 0 && IsAsciiDigit(probe[index - 1]))
            {
                continue;
            }

            int endExclusive = index + 5;
            if (endExclusive < probe.Length && IsAsciiDigit(probe[endExclusive]))
            {
                continue;
            }

            return $"NT519{(char)probe[index + 3]}{(char)probe[index + 4]}";
        }

        return null;
    }

    private static bool IsAsciiDigit(byte value)
    {
        return value is >= (byte)'0' and <= (byte)'9';
    }

    [GeneratedRegex(@"(?<!\d)(?:NT)?(?<ic>519\d{2})(?:TT)?(?!\d)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FirmwareIcHintMarker();
}

internal enum FirmwareInspectionDispatch
{
    TypedApplicable,
    AllStrategiesBaseline,
}
