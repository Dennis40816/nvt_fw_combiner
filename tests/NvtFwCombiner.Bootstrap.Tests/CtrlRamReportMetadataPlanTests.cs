using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Tests CtrlRAM report metadata authority with materialized built-in profiles.</summary>
public sealed class CtrlRamReportMetadataPlanTests
{

    /// <summary>A non-map Base fails closed at classification or at exact-route length admission.</summary>
    [Theory]
    [InlineData("nt51950-fw200-single-auto-prj-676-20260717", "NT51950", "tp-input", -1, "input.reference.unrecognized")]
    [InlineData("nt51950-fw200-single-auto-prj-676-20260717", "NT51950", "tp-input", 1, CompositionIssueCodes.InputAddressSpaceLengthMismatch)]
    [InlineData("nt51950-fw200-single-auto-prj-676-20260717", "NT51950", "expected-output", -1, CompositionIssueCodes.InputAddressSpaceLengthMismatch)]
    [InlineData("nt51951-fw200-single-auto-prj-695-20260718", "NT51951", "tp-input", -1, "input.reference.unrecognized")]
    [InlineData("nt51951-fw200-single-auto-prj-695-20260718", "NT51951", "tp-input", 1, CompositionIssueCodes.InputAddressSpaceLengthMismatch)]
    [InlineData("nt51951-fw200-single-auto-prj-695-20260718", "NT51951", "expected-output", -1, CompositionIssueCodes.InputAddressSpaceLengthMismatch)]
    public void NonMapReferenceCapacityFailsClosedAtItsAdmissionStage(
        string caseId,
        string icId,
        string baseArtifactId,
        int lengthDelta,
        string expectedIssueCode)
    {
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace",
            caseId);
        JsonElement baseArtifact = fixtureCase.GetProperty("artifacts").EnumerateArray().Single(
            artifact => artifact.GetProperty("artifactId").GetString() == baseArtifactId);
        JsonElement replacementArtifact = fixtureCase.GetProperty("artifacts").EnumerateArray().Single(
            artifact => artifact.GetProperty("originalFileName").GetString() == "NF_Ctrlram.bin");
        byte[] source = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(baseArtifact));
        byte[] invalid = lengthDelta > 0
            ? [.. source, 0x00]
            : source[..^1];
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ctrlram-invalid-capacity");
        string basePath = workspace.Write("reference.bin", invalid);
        var slotPaths = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = basePath,
            ["replace-ctrlram-nf"] = CanonicalGoldenTestData.ArtifactPath(replacementArtifact),
        };
        Dictionary<string, byte[]> inputBytes = slotPaths.ToDictionary(
            static pair => pair.Key,
            static pair => File.ReadAllBytes(pair.Value),
            StringComparer.Ordinal);
        CtrlRamAuthoringSessionPreparation? preparation = null;

        Exception? exception = Record.Exception(() =>
            preparation = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace),
                icId,
                "single",
                slotPaths,
                inputBytes));

        Assert.Null(exception);
        Assert.NotNull(preparation);
        Assert.Null(preparation.AcceptedSession);
        CompositionIssue issue = Assert.Single(
            preparation.Issues,
            issue => issue.Code == expectedIssueCode &&
                issue.OperationId == CompositionSlotIds.ReplaceBase);
        Assert.Contains(
            expectedIssueCode == CompositionIssueCodes.InputAddressSpaceLengthMismatch
                ? "length"
                : "unambiguous",
            issue.Message,
            StringComparison.OrdinalIgnoreCase);

        var adapter = new BuiltInCtrlRamAuthoringAdapter(
     CompositionHostServices.CreateBuiltInFirmwareSource(),
            BootstrapTestHost.Canonical.Catalog,
            BootstrapTestHost.Canonical.Projection);
        CtrlRamAuthoringCompilation routeAdmission = adapter.Resolve(
            icId,
            "single",
            slotPaths,
            firmwareVersionEdit: null,
            selectedInputBytes: inputBytes);
        Assert.Null(routeAdmission.Capability);
        CompositionIssue lengthIssue = Assert.Single(routeAdmission.Issues);
        Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthMismatch, lengthIssue.Code);
        Assert.Equal(CompositionSlotIds.ReplaceBase, lengthIssue.OperationId);
        Assert.Contains("accepted exact reference lengths", lengthIssue.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// CTRLRAM-OSD-ENVELOPE-1112-01: a Base one byte longer than the full-flash map is recognized by its Standard
    /// prefix and accepted as a Display-OSD envelope with the nonstandard-length warning.
    /// </summary>
    [Theory]
    [InlineData("nt51950-fw200-single-auto-prj-676-20260717", "NT51950")]
    [InlineData("nt51951-fw200-single-auto-prj-695-20260718", "NT51951")]
    public void LongerThanFullFlashBaseIsAcceptedAsAnEnvelope(string caseId, string icId)
    {
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", caseId);
        JsonElement baseArtifact = fixtureCase.GetProperty("artifacts").EnumerateArray().Single(
            static artifact => artifact.GetProperty("artifactId").GetString() == "expected-output");
        JsonElement replacementArtifact = fixtureCase.GetProperty("artifacts").EnumerateArray().Single(
            static artifact => artifact.GetProperty("originalFileName").GetString() == "NF_Ctrlram.bin");
        byte[] source = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(baseArtifact));
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ctrlram-envelope-capacity");
        var slotPaths = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = workspace.Write("reference.bin", [.. source, 0x00]),
            ["replace-ctrlram-nf"] = CanonicalGoldenTestData.ArtifactPath(replacementArtifact),
        };
        Dictionary<string, byte[]> inputBytes = slotPaths.ToDictionary(
            static pair => pair.Key,
            static pair => File.ReadAllBytes(pair.Value),
            StringComparer.Ordinal);

        CtrlRamAuthoringSessionPreparation preparation = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), icId, "single", slotPaths, inputBytes);

        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(preparation.AcceptedSession?.ExactCapability);
        IcPhysicalMapCompilationContext context = Assert.IsType<IcPhysicalMapCompilationContext>(
            capability.CompiledComposition.V2Details.Provenance.Context);
        Assert.Equal(source.LongLength, context.SourceEnvelope!.LayoutTemplateCapacity);
        Assert.Equal(source.LongLength + 1, context.SourceEnvelope.ActualOutputLength);
        Assert.Contains(
            capability.CtrlRamExecutionPlan!.AdvisoryIssues,
            static advisory => advisory.Code == "DP_NONSTANDARD_SIZE_WARNING" &&
                advisory.Severity == CompositionIssueSeverity.Warning);
    }

    /// <summary>
    /// CTRLRAM-OSD-ENVELOPE-CLASSIFY-1112-01: shared firmware inspection shows a nonstandard-length flash as Flash
    /// Code by its prefix at the largest shorter published Standard length, and reports the complete candidate as
    /// not matching that capacity.
    /// </summary>
    [Theory]
    [InlineData("nt51950-fw200-single-auto-prj-676-20260717", "NT51950", 0x40000, 0x60000, 0x40000)]
    [InlineData("nt51951-fw200-cascade2-auto-prj-599-20260731", "NT51950", 0x80000, 0xC0000, 0x80000)]
    [InlineData("nt51951-fw200-single-auto-prj-695-20260718", "NT51951", 0x80000, 0xC0000, 0x80000)]
    public void NonstandardEnvelopeFlashIsFlashCodeByItsLargestShorterPrefix(
        string caseId, string icId, int flashLength, int candidateLength, int expectedPrefixLength)
    {
        byte[] candidate = CreateEnvelopeCandidate(caseId, flashLength, candidateLength);
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-envelope-inspection");

        FirmwareInspectionSnapshot inspection = FirmwareInspectionTestSupport.InspectFirmware(
            icId, workspace.Write("flash.bin", candidate), tpPath: null, ctrlRamRequest: null);

        CompiledFirmwareArtifactClassification classification = Assert.IsType<
            CompiledFirmwareArtifactClassification>(inspection.ArtifactClassification);
        Assert.Equal(BaseFirmwareArtifactKind.FlashCode, inspection.BaseFirmwareArtifactKind);
        Assert.Equal(CompiledFirmwareArtifactKind.FlashCode, classification.Kind);
        CompiledFirmwareArtifactSignal capacity = classification.Signals.Single(
            static signal => signal.Kind == CompiledFirmwareArtifactSignalKind.DeclaredContainerCapacity);
        Assert.Equal(CompiledFirmwareArtifactSignalStatus.NotSatisfied, capacity.Status);
        Assert.Equal(expectedPrefixLength, capacity.RequiredEndExclusive);
        Assert.Equal(ByteRange.FromStartEndExclusive(expectedPrefixLength, candidateLength), capacity.FailedRange);
    }

    /// <summary>
    /// Only the largest shorter published length is tried: when both the 256 KiB and the 512 KiB prefixes of a
    /// 768 KiB NT51950 candidate would classify, the 512 KiB composition decides and no shorter prefix is consulted.
    /// </summary>
    [Fact]
    public void NonstandardEnvelopeFlashUsesOnlyTheLargestShorterPrefix()
    {
        byte[] candidate = CreateEnvelopeCandidate("nt51950-fw200-single-auto-prj-676-20260717", 0x40000, 0xC0000);
        candidate.AsSpan(0x40000, 0x40000).Fill(0xFF);
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-envelope-largest-prefix");

        FirmwareInspectionSnapshot inspection = FirmwareInspectionTestSupport.InspectFirmware(
            "NT51950", workspace.Write("flash.bin", candidate), tpPath: null, ctrlRamRequest: null);

        CompiledFirmwareArtifactClassification classification = Assert.IsType<
            CompiledFirmwareArtifactClassification>(inspection.ArtifactClassification);
        Assert.Equal(CompiledFirmwareArtifactKind.FlashCode, classification.Kind);
        Assert.Equal(0x80000, classification.Signals.Single(
            static signal => signal.Kind == CompiledFirmwareArtifactSignalKind.DeclaredContainerCapacity)
            .RequiredEndExclusive);
    }

    private static byte[] CreateEnvelopeCandidate(string caseId, int flashLength, int candidateLength)
    {
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", caseId);
        JsonElement flashArtifact = fixtureCase.GetProperty("artifacts").EnumerateArray().Single(
            static artifact => artifact.GetProperty("artifactId").GetString() == "expected-output");
        byte[] flash = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(flashArtifact));
        Assert.Equal(flashLength, flash.Length);
        byte[] candidate = new byte[candidateLength];
        flash.CopyTo(candidate, 0);
        for (int offset = flashLength; offset < candidateLength; offset++)
        {
            candidate[offset] = unchecked((byte)offset);
        }

        return candidate;
    }

    /// <summary>
    /// CLASSIFY-EXACT-FALLTHROUGH-1112-01: with the active Standard Merge envelope capability, a nonstandard-length
    /// flash still classifies as Flash Code by its largest shorter published Standard prefix.
    /// </summary>
    [Fact]
    public void NonstandardEnvelopeFlashIsFlashCodeWithTheExactStandardCapability()
    {
        byte[] candidate = CreateEnvelopeCandidate("nt51950-fw200-single-auto-prj-676-20260717", 0x40000, 0x60000);
        Assert.True(
            BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(
                "NT51950", candidate, ["dp-input", "tp-input"],
                out _, out ResolvedCapability? capability, out IReadOnlyList<CompositionIssue> issues),
            string.Join(" | ", issues.Select(static issue => issue.Message)));
        var resolver = new FirmwareArtifactClassificationResolver(
            BootstrapTestHost.Canonical.Catalog, BootstrapTestHost.Services.Compiler);

        CompiledFirmwareArtifactClassification classification = Assert.IsType<CompiledFirmwareArtifactClassification>(
            resolver.Resolve("NT51950", Assert.IsType<ResolvedCapability>(capability), candidate));

        Assert.Equal(CompiledFirmwareArtifactKind.FlashCode, classification.Kind);
        Assert.Equal(0x40000, classification.Signals.Single(
            static signal => signal.Kind == CompiledFirmwareArtifactSignalKind.DeclaredContainerCapacity)
            .RequiredEndExclusive);
    }

    /// <summary>
    /// NVT-END-FLAG-1113-01 (owner decision 30): a 512 KiB NT51950 Standard Base whose Display OSD half contains a
    /// complete NVT marker away from the B bank's end flag (0x76FFC) has no B-bank AB evidence, so it stays a
    /// Standard Base and the session is accepted. The OSD marker is neither counted nor rejected.
    /// </summary>
    [Theory]
    [InlineData(0x50000)]
    [InlineData(0x76000)]
    [InlineData(0x7FFFC)]
    public void Nt51950StandardOsdBaseWithTailNvtMarkerIsStandard(int markerOffset)
    {
        const string caseId = "nt51950-fw200-single-auto-prj-676-20260717";
        byte[] candidate = CreateEnvelopeCandidate(caseId, 0x40000, 0x80000);
        byte[] marker = [0x00, 0x4E, 0x56, 0x54];
        marker.CopyTo(candidate.AsSpan(markerOffset));
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", caseId);
        JsonElement replacementArtifact = fixtureCase.GetProperty("artifacts").EnumerateArray().Single(
            static artifact => artifact.GetProperty("originalFileName").GetString() == "NF_Ctrlram.bin");
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-osd-tail-marker");
        var slotPaths = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = workspace.Write("reference.bin", candidate),
            ["replace-ctrlram-nf"] = CanonicalGoldenTestData.ArtifactPath(replacementArtifact),
        };
        Dictionary<string, byte[]> inputBytes = slotPaths.ToDictionary(
            static pair => pair.Key,
            static pair => File.ReadAllBytes(pair.Value),
            StringComparer.Ordinal);

        CtrlRamAuthoringSessionPreparation preparation = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51950", "single", slotPaths, inputBytes);

        Assert.True(preparation.AcceptedSession is not null,
            string.Join("; ", preparation.Issues.Select(static issue => $"{issue.Code}: {issue.Message}")));
        Assert.DoesNotContain(preparation.Issues, static issue =>
            issue.Code.StartsWith("input.bank-reference.", StringComparison.Ordinal));
    }

    /// <summary>
    /// NVT-END-FLAG-1113-01: a Standard Base whose declared end flag (0x36FFC) no longer holds the marker is
    /// rejected even when a complete marker exists elsewhere in its TP section or its Display OSD half, and for the
    /// same reason as a Base without any marker: the marker elsewhere neither counts nor turns the Base into AB.
    /// </summary>
    [Theory]
    [InlineData(0x20000)]
    [InlineData(0x50000)]
    public void Nt51950StandardBaseWithMarkerOnlyOffTheEndFlagIsRejected(int markerOffset)
    {
        byte[] withoutAnyMarker = CreateEnvelopeCandidate("nt51950-fw200-single-auto-prj-676-20260717", 0x40000, 0x80000);
        withoutAnyMarker[0x36FFC + 1] ^= 0xFF;
        byte[] withMarkerElsewhere = [.. withoutAnyMarker];
        byte[] marker = [0x00, 0x4E, 0x56, 0x54];
        marker.CopyTo(withMarkerElsewhere.AsSpan(markerOffset));

        CtrlRamAuthoringSessionPreparation moved = PrepareNt51950SingleSession(withMarkerElsewhere);
        CtrlRamAuthoringSessionPreparation missing = PrepareNt51950SingleSession(withoutAnyMarker);

        Assert.Null(moved.AcceptedSession);
        Assert.Null(missing.AcceptedSession);
        Assert.NotEmpty(missing.Issues);
        Assert.Equal(
            missing.Issues.Select(static issue => issue.Code).Order(StringComparer.Ordinal),
            moved.Issues.Select(static issue => issue.Code).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(moved.Issues, static issue =>
            issue.Code.StartsWith("input.bank-reference.", StringComparison.Ordinal));
    }

    /// <summary>
    /// NVT-END-FLAG-1113-01 owner-accepted boundary: a complete NVT marker exactly at the B bank's declared end flag
    /// (0x76FFC) of a 512 KiB NT51950 Standard Base is B-bank evidence by rule, so the Base is AB with an invalid B bank
    /// and fails closed with the bank-reference reason.
    /// </summary>
    [Fact]
    public void Nt51950StandardOsdBaseWithAMarkerAtTheBBankEndFlagIsAbWithAnInvalidBBank()
    {
        byte[] candidate = CreateEnvelopeCandidate("nt51950-fw200-single-auto-prj-676-20260717", 0x40000, 0x80000);
        byte[] marker = [0x00, 0x4E, 0x56, 0x54];
        marker.CopyTo(candidate.AsSpan(0x76FFC));

        CtrlRamAuthoringSessionPreparation preparation = PrepareNt51950SingleSession(candidate);

        Assert.Null(preparation.AcceptedSession);
        Assert.Contains(preparation.Issues, static issue =>
            issue.Code.StartsWith("input.bank-reference.", StringComparison.Ordinal));
    }

    private static CtrlRamAuthoringSessionPreparation PrepareNt51950SingleSession(byte[] candidate)
    {
        const string caseId = "nt51950-fw200-single-auto-prj-676-20260717";
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", caseId);
        JsonElement replacementArtifact = fixtureCase.GetProperty("artifacts").EnumerateArray().Single(
            static artifact => artifact.GetProperty("originalFileName").GetString() == "NF_Ctrlram.bin");
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-end-flag-base");
        var slotPaths = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = workspace.Write("reference.bin", candidate),
            ["replace-ctrlram-nf"] = CanonicalGoldenTestData.ArtifactPath(replacementArtifact),
        };
        Dictionary<string, byte[]> inputBytes = slotPaths.ToDictionary(
            static pair => pair.Key,
            static pair => File.ReadAllBytes(pair.Value),
            StringComparer.Ordinal);
        return BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51950", "single", slotPaths, inputBytes);
    }

    /// <summary>The shared firmware-inspection result preserves an exact CtrlRAM compilation failure.</summary>
    [Theory]
    [InlineData(
        "nt51950-fw200-single-auto-prj-676-20260717",
        "NT51950",
        "Base firmware BIN length 0x37001 is unsupported for NT51950 / single DP/CtrlRAM Replace; accepted exact reference lengths are 0x37000 / 0x40000.")]
    [InlineData(
        "nt51951-fw200-single-auto-prj-695-20260718",
        "NT51951",
        "Base firmware BIN length 0x37001 is unsupported for NT51951 / single DP/CtrlRAM Replace; accepted exact reference lengths are 0x37000 / 0x80000.")]
    public void FirmwareInspectionPreservesNonMapReferenceIssue(
        string caseId,
        string icId,
        string expectedMessage)
    {
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace",
            caseId);
        JsonElement baseArtifact = fixtureCase.GetProperty("artifacts").EnumerateArray().Single(
            artifact => artifact.GetProperty("artifactId").GetString() == "tp-input");
        JsonElement replacementArtifact = fixtureCase.GetProperty("artifacts").EnumerateArray().Single(
            artifact => artifact.GetProperty("originalFileName").GetString() == "NF_Ctrlram.bin");
        byte[] validBase = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(baseArtifact));
        byte[] invalidBase = [.. validBase, 0x00];
        byte[] replacement = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(replacementArtifact));
        const string basePath = "invalid-reference.bin";
        const string replacementPath = "nf-ctrlram.bin";
        ReplaceInputSlot nfSlot = BootstrapTestHost.Services.CtrlRamAuthoring
            .GetDiscoveryDisplay(icId, IcNumberSelectionTokens.SingleChip)
            .InputSlots.Single(static slot => slot.SlotId == "replace-ctrlram-nf");

        IReadOnlyList<FirmwareInspectionSnapshotResult> results =
            BuiltInFirmwareInspection.InspectFirmwareBatch(
                BootstrapTestHost.Canonical,
                icId, FirmwareInspectionWorkflow.CtrlRamReplace,
                [
                    new FirmwareInspectionSnapshotInput(
                        CompositionSlotIds.ReplaceBase,
                        basePath,
                        CtrlRamRequest: new CtrlRamInspectionRequest(IcNumberSelectionTokens.SingleChip),
                        AddressSpaceId: CompositionAddressSpaceIds.ReferenceBase),
                    new FirmwareInspectionSnapshotInput(
                        nfSlot.SlotId,
                        replacementPath,
                        AddressSpaceId: nfSlot.AddressSpaceId),
                ],
                path => path == basePath ? invalidBase : replacement);

        FirmwareInspectionSnapshot baseInspection = results.Single(result =>
            result.InspectionId == CompositionSlotIds.ReplaceBase).Inspection;
        CompositionIssue issue = Assert.Single(baseInspection.AuthoringCompilationIssues);
        Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthMismatch, issue.Code);
        Assert.Equal(CompositionSlotIds.ReplaceBase, issue.OperationId);
        Assert.Equal(expectedMessage, issue.Message);
        Assert.Empty(results.Single(result => result.InspectionId == nfSlot.SlotId)
            .Inspection.AuthoringCompilationIssues);
    }

    /// <summary>A valid target-family base alone remains a facts-only discovery input.</summary>
    [Theory]
    [InlineData("nt51950-fw200-single-auto-prj-676-20260717", "NT51950")]
    [InlineData("nt51951-fw200-single-auto-prj-695-20260718", "NT51951")]
    public void FirmwareInspectionKeepsValidBaseOnlyFreeOfCompilationIssues(
        string caseId,
        string icId)
    {
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", caseId);
        JsonElement baseArtifact = fixtureCase.GetProperty("artifacts").EnumerateArray().Single(
            artifact => artifact.GetProperty("artifactId").GetString() == "tp-input");
        string basePath = CanonicalGoldenTestData.ArtifactPath(baseArtifact);

        FirmwareInspectionSnapshot inspection = Assert.Single(
            BuiltInFirmwareInspection.InspectFirmwareBatch(
                BootstrapTestHost.Canonical,
                icId, FirmwareInspectionWorkflow.CtrlRamReplace,
                [new FirmwareInspectionSnapshotInput(
                    CompositionSlotIds.ReplaceBase,
                    basePath,
                    CtrlRamRequest: new CtrlRamInspectionRequest(IcNumberSelectionTokens.SingleChip),
                    AddressSpaceId: CompositionAddressSpaceIds.ReferenceBase)]))
            .Inspection;

        Assert.Empty(inspection.AuthoringCompilationIssues);
        Assert.Null(inspection.InputSlotStatus);
        Assert.NotNull(inspection.CtrlRamDisplay);
    }
}
