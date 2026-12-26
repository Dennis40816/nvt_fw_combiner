using System.Buffers.Binary;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Real adapter and official catalog closure for captured AB authoring.</summary>
public sealed class AbCtrlRamAuthoringTests
{
    /// <summary>The captured NT51950 AB output reaches the existing Single CtrlRAM authoring route.</summary>
    [Fact]
    public async Task Nt51950AbSingleAuthoringUsesItsExistingProfiles()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Real Combiner evidence requires Windows.");
        }
        string expectedDirectory = Path.Combine(CanonicalGoldenTestData.Root, "NT51950", "ab-merge",
            "boe-d82t80", "topology-unscoped", "nt51950-ab-boe-d82t80", "expected");
        byte[] reference = File.ReadAllBytes(Directory.GetFiles(expectedDirectory, "*.bin").Single());
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = Inputs();
        bytes[CompositionSlotIds.ReplaceBase] = reference;
        paths["replace-ctrlram-normal"] = Path.Combine(Path.GetTempPath(), "captured-950-normal.bin");
        bytes["replace-ctrlram-normal"] = reference.AsSpan(0x25610, 0x5C00).ToArray();
        bytes["replace-ctrlram-normal"][0] ^= 0x5A;
        using var workspace = TempWorkspace.Create("ab-950-single-build");
        paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
        CtrlRamAuthoringSessionPreparation result = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            new(ExperienceIds.CtrlRamReplace), "NT51950", "single", paths, bytes,
            new AbCtrlRamDraftState(AbCtrlRamBankSelection.B));
        Assert.True(result.Succeeded, string.Join("; ", result.Issues.Select(static issue => issue.Message)));
        IcReferenceBankCompilationContext context = Assert.IsType<IcReferenceBankCompilationContext>(
            result.AcceptedSession!.ExactCapability!.CompiledComposition.V2Details.Provenance.PhysicalContext.BankReference);
        Assert.Equal("b-bank", Assert.Single(context.Banks).BankId);
        Assert.Equal("nt51950-ctrlram-replace-fw200-single", context.Banks[0].LocalComposition.V2Details.ProfileId);
        CompositionRunResult built = await CtrlRamReplaceTestSupport.ExecuteAcceptedWithProcessorAsync(
            BootstrapTestHost.Canonical, result.AcceptedSession, true, workspace.PathFor("result.bin"),
            ExternalProcessorEnvironmentTestSupport.AcquireCurrent().Processor, TestContext.Current.CancellationToken);
        Assert.Equal(CompositionExecutionStatus.Succeeded, built.Status);
        GoldenAssert.AssertEqualsGolden(reference[..0x40000], built.OutputBytes[..0x40000].ToArray());
        GoldenAssert.AssertValueEqualsGolden(bytes["replace-ctrlram-normal"][0], built.OutputBytes.Span[0x40000 + 0x25610]);
        GoldenAssert.AssertEqualsGolden(reference.AsSpan(0x4A100, 4).ToArray(), built.OutputBytes.Slice(0x4A100, 4).ToArray());
        GoldenAssert.AssertEqualsGolden(reference.AsSpan(0x4A110, 4).ToArray(), built.OutputBytes.Slice(0x4A110, 4).ToArray());
        await AssertMatchesLocalControlsAsync("NT51950", "single", AbCtrlRamBankSelection.B,
            reference, bytes, built.OutputBytes, 0x40000, 0x40000);
    }

    /// <summary>Single-bank selection changes only that bank; Both uses the same shared source.</summary>
    [Theory]
    [InlineData(AbCtrlRamBankSelection.A)]
    [InlineData(AbCtrlRamBankSelection.Both)]
    public async Task Nt51950AbSingleAAndBothRespectSelection(AbCtrlRamBankSelection selection)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Real Combiner evidence requires Windows.");
        }
        string expectedDirectory = Path.Combine(CanonicalGoldenTestData.Root, "NT51950", "ab-merge",
            "boe-d82t80", "topology-unscoped", "nt51950-ab-boe-d82t80", "expected");
        byte[] reference = File.ReadAllBytes(Directory.GetFiles(expectedDirectory, "*.bin").Single());
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = Inputs();
        bytes[CompositionSlotIds.ReplaceBase] = reference;
        paths["replace-ctrlram-normal"] = Path.Combine(Path.GetTempPath(), "captured-950-normal.bin");
        bytes["replace-ctrlram-normal"] = reference.AsSpan(0x25610, 0x5C00).ToArray();
        bytes["replace-ctrlram-normal"][0] ^= 0x5A;
        using var workspace = TempWorkspace.Create("ab-950-selection-build");
        paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
        CtrlRamAuthoringSessionPreparation prepared = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            new(ExperienceIds.CtrlRamReplace), "NT51950", "single", paths, bytes,
            new AbCtrlRamDraftState(selection));
        Assert.True(prepared.Succeeded, string.Join("; ", prepared.Issues.Select(static issue => issue.Message)));
        CompositionRunResult built = await CtrlRamReplaceTestSupport.ExecuteAcceptedWithProcessorAsync(
            BootstrapTestHost.Canonical, prepared.AcceptedSession!, true, workspace.PathFor("result.bin"),
            ExternalProcessorEnvironmentTestSupport.AcquireCurrent().Processor, TestContext.Current.CancellationToken);
        Assert.Equal(CompositionExecutionStatus.Succeeded, built.Status);
        GoldenAssert.AssertValueEqualsGolden(bytes["replace-ctrlram-normal"][0], built.OutputBytes.Span[0x25610]);
        if (selection == AbCtrlRamBankSelection.A)
        {
            GoldenAssert.AssertEqualsGolden(reference[0x40000..], built.OutputBytes[0x40000..].ToArray());
        }
        else
        {
            GoldenAssert.AssertValueEqualsGolden(bytes["replace-ctrlram-normal"][0], built.OutputBytes.Span[0x40000 + 0x25610]);
        }
        await AssertMatchesLocalControlsAsync("NT51950", "single", selection,
            reference, bytes, built.OutputBytes, 0x40000, 0x40000);
    }

    /// <summary>The remaining exact Partial-family routes build B via their existing local profile.</summary>
    [Theory]
    [InlineData("NT51950", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", 0x40000, 0x80000)]
    [InlineData("NT51951", "single", "nt51951-fw200-single-auto-prj-695-20260718", 0x80000, 0x80000)]
    [InlineData("NT51951", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", 0x80000, 0x80000)]
    public async Task PartialFamilyBOnlyBuildPreservesAAndInactiveBankTail(
        string member, string number, string sourceCase, int localLength, int bankLength)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Real Combiner evidence requires Windows.");
        }
        JsonElement golden = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", sourceCase);
        JsonElement artifact = golden.GetProperty("artifacts").EnumerateArray().Single(static item =>
            item.GetProperty("artifactId").GetString() == "expected-output");
        byte[] source = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(artifact));
        byte[] bank = new byte[bankLength];
        source.AsSpan(0, localLength).CopyTo(bank);
        if (localLength < bankLength)
        {
            bank.AsSpan(localLength).Fill(0x5A);
        }
        byte[] reference = [.. bank, .. bank];
        foreach (int field in new[] { 0xA100, 0xA110, 0xA120 })
        {
            uint address = BinaryPrimitives.ReadUInt32LittleEndian(reference.AsSpan(bankLength + field, 4));
            BinaryPrimitives.WriteUInt32LittleEndian(reference.AsSpan(bankLength + field, 4),
                checked(address + (uint)bankLength));
        }
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = Inputs();
        bytes[CompositionSlotIds.ReplaceBase] = reference;
        if (number == "cascade")
        {
            _ = paths.Remove("replace-ctrlram-nf");
            _ = bytes.Remove("replace-ctrlram-nf");
        }
        paths["replace-ctrlram-normal"] = Path.Combine(Path.GetTempPath(), "captured-partial-normal.bin");
        bytes["replace-ctrlram-normal"] = source.AsSpan(0x25610, 0x5C00).ToArray();
        bytes["replace-ctrlram-normal"][0] ^= 0x5A;
        using var workspace = TempWorkspace.Create("ab-partial-build");
        paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
        CtrlRamAuthoringSessionPreparation prepared = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            new(ExperienceIds.CtrlRamReplace), member, number, paths, bytes,
            new AbCtrlRamDraftState(AbCtrlRamBankSelection.B));
        Assert.True(prepared.Succeeded, string.Join("; ", prepared.Issues.Select(static issue => issue.Message)));
        CompositionRunResult built = await CtrlRamReplaceTestSupport.ExecuteAcceptedWithProcessorAsync(
            BootstrapTestHost.Canonical, prepared.AcceptedSession!, true, workspace.PathFor("result.bin"),
            ExternalProcessorEnvironmentTestSupport.AcquireCurrent().Processor, TestContext.Current.CancellationToken);
        Assert.Equal(CompositionExecutionStatus.Succeeded, built.Status);
        GoldenAssert.AssertEqualsGolden(reference[..bankLength], built.OutputBytes[..bankLength].ToArray());
        GoldenAssert.AssertValueEqualsGolden(bytes["replace-ctrlram-normal"][0], built.OutputBytes.Span[bankLength + 0x25610]);
        if (localLength < bankLength)
        {
            GoldenAssert.AssertEqualsGolden(reference.AsSpan(bankLength + localLength, bankLength - localLength).ToArray(),
                built.OutputBytes.Slice(bankLength + localLength, bankLength - localLength).ToArray());
        }
        await AssertMatchesLocalControlsAsync(member, number, AbCtrlRamBankSelection.B,
            reference, bytes, built.OutputBytes, localLength, bankLength);
    }

    /// <summary>A three-IC AB Reference reaches the accepted bank planner for each Perfect-family member.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    public void CascadeAuthoringAcceptsThreeIcReference(string member)
    {
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = Inputs();
        bytes[CompositionSlotIds.ReplaceBase] = AbCtrlRamReferencePlanTests.CascadeReference();
        _ = paths.Remove("replace-ctrlram-nf");
        _ = bytes.Remove("replace-ctrlram-nf");
        paths["replace-ctrlram-normal"] = Path.Combine(Path.GetTempPath(), "captured-cascade-normal.bin");
        bytes["replace-ctrlram-normal"] = bytes[CompositionSlotIds.ReplaceBase].AsSpan(0x21B90, 0x4A00).ToArray();
        var state = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        CtrlRamAuthoringSessionPreparation result = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            state, member, "cascade_2to8", paths, bytes, new AbCtrlRamDraftState(AbCtrlRamBankSelection.B));
        Assert.True(result.Succeeded, string.Join("; ", result.Issues.Select(static issue => issue.Message)));
        IcReferenceBankCompilationContext context = Assert.IsType<IcReferenceBankCompilationContext>(
            result.AcceptedSession!.ExactCapability!.CompiledComposition.V2Details.Provenance.PhysicalContext.BankReference);
        Assert.Equal("b-bank", Assert.Single(context.Banks).BankId);
    }

    /// <summary>The real Cascade tool updates only B and retains B-bank header addresses.</summary>
    [Fact]
    public async Task CascadeBOnlyBuildKeepsAAndRestoresBHeaders()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Real Combiner evidence requires Windows.");
        }
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = Inputs();
        byte[] original = AbCtrlRamReferencePlanTests.CascadeReference();
        original[0x40000 + 0x21B91] ^= 0x33;
        bytes[CompositionSlotIds.ReplaceBase] = original;
        _ = paths.Remove("replace-ctrlram-nf");
        _ = bytes.Remove("replace-ctrlram-nf");
        paths["replace-ctrlram-normal"] = Path.Combine(Path.GetTempPath(), "captured-cascade-normal.bin");
        bytes["replace-ctrlram-normal"] = original.AsSpan(0x21B90, 0x4A00).ToArray();
        bytes["replace-ctrlram-normal"][0] ^= 0x5A;
        using var workspace = TempWorkspace.Create("ab-cascade-build");
        paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
        CtrlRamAuthoringSessionPreparation prepared = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            new(ExperienceIds.CtrlRamReplace), "NT51932", "cascade_2to8", paths, bytes,
            new AbCtrlRamDraftState(AbCtrlRamBankSelection.B));
        Assert.True(prepared.Succeeded, string.Join("; ", prepared.Issues.Select(static issue => issue.Message)));
        CompositionRunResult result = await CtrlRamReplaceTestSupport.ExecuteAcceptedWithProcessorAsync(
            BootstrapTestHost.Canonical, prepared.AcceptedSession!, true, workspace.PathFor("result.bin"),
            ExternalProcessorEnvironmentTestSupport.AcquireCurrent().Processor, TestContext.Current.CancellationToken);
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        GoldenAssert.AssertEqualsGolden(original[..0x40000], result.OutputBytes[..0x40000].ToArray());
        GoldenAssert.AssertValueEqualsGolden(bytes["replace-ctrlram-normal"][0], result.OutputBytes.Span[0x40000 + 0x21B90]);
        GoldenAssert.AssertValueEqualsGolden(bytes["replace-ctrlram-normal"][1], result.OutputBytes.Span[0x40000 + 0x21B91]);
        GoldenAssert.AssertEqualsGolden(original.AsSpan(0x40000 + 0x2D100, 0x1400).ToArray(),
            result.OutputBytes.Slice(0x40000 + 0x2D100, 0x1400).ToArray());
        foreach (int offset in new[] { 0x7164, 0x7168, 0x716C })
        {
            GoldenAssert.AssertEqualsGolden(original.AsSpan(0x40000 + offset, 4).ToArray(),
                result.OutputBytes.Slice(0x40000 + offset, 4).ToArray());
        }
        IcReferenceBankCompilationContext context = Assert.IsType<IcReferenceBankCompilationContext>(
            prepared.AcceptedSession!.ExactCapability!.CompiledComposition.V2Details.Provenance.PhysicalContext.BankReference);
        CompiledReferenceBank bank = Assert.Single(context.Banks);
        ExternalProcessorInvocation invocation = bank.LocalComposition.Plan.OrderedOperations
            .Single(static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor).ExternalProcessorInvocation!;
        byte[] control = original.AsSpan(0x40000, 0x40000).ToArray();
        foreach (int offset in new[] { 0x7164, 0x7168, 0x716C })
        {
            uint address = BinaryPrimitives.ReadUInt32LittleEndian(control.AsSpan(offset, 4));
            BinaryPrimitives.WriteUInt32LittleEndian(control.AsSpan(offset, 4), address - 0x40000);
        }
        bytes["replace-ctrlram-normal"].AsSpan().CopyTo(control.AsSpan(0x21B90));
        ExternalProcessorResult processed = await ExternalProcessorEnvironmentTestSupport.AcquireCurrent().Processor!.TransformAsync(
            new ExternalProcessorRequest("cascade-local-control", invocation.ProcessorId, invocation.ToolBindingId,
                control, invocation.AllowedWriteRanges, IcNumberSelection.FromToken("cascade_2to8"),
                resolvedIcCount: 3, protocolPlan: invocation.ProtocolPlan), TestContext.Current.CancellationToken);
        Assert.True(processed.Succeeded, string.Join("; ", processed.Issues.Select(static issue => issue.Message)));
        byte[] expectedB = processed.OutputBytes.ToArray();
        foreach (int offset in new[] { 0x7164, 0x7168, 0x716C })
        {
            uint address = BinaryPrimitives.ReadUInt32LittleEndian(expectedB.AsSpan(offset, 4));
            BinaryPrimitives.WriteUInt32LittleEndian(expectedB.AsSpan(offset, 4), address + 0x40000);
        }
        byte[] expected = [.. original.AsSpan(0, 0x40000).ToArray(), .. expectedB];
        GoldenAssert.AssertEqualsGolden(expected, result.OutputBytes.ToArray());
    }

    /// <summary>NT51932 Single copies the exact 4 KiB FWConfig page into B Backup and preserves its adjacent bytes.</summary>
    [Fact]
    public async Task Single32BOnlyBuildCopiesBoundedBackupPage()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Real Combiner evidence requires Windows.");
        }
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = Inputs();
        byte[] original = bytes[CompositionSlotIds.ReplaceBase];
        using var workspace = TempWorkspace.Create("ab-single-32-backup");
        paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
        CtrlRamAuthoringSessionPreparation prepared = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            new(ExperienceIds.CtrlRamReplace), "NT51932", "single", paths, bytes,
            new AbCtrlRamDraftState(AbCtrlRamBankSelection.B));
        Assert.True(prepared.Succeeded, string.Join("; ", prepared.Issues.Select(static issue => issue.Message)));
        CompositionRunResult result = await CtrlRamReplaceTestSupport.ExecuteAcceptedWithProcessorAsync(
            BootstrapTestHost.Canonical, prepared.AcceptedSession!, true, workspace.PathFor("result.bin"),
            ExternalProcessorEnvironmentTestSupport.AcquireCurrent().Processor, TestContext.Current.CancellationToken);
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        GoldenAssert.AssertEqualsGolden(original[..0x40000], result.OutputBytes[..0x40000].ToArray());
        byte[] expectedBackup = original.AsSpan(0x40000 + 0x1F200, 0x1000).ToArray();
        expectedBackup[0xA00] = bytes["replace-ctrlram-nf"][0];
        "\0NVT"u8.CopyTo(expectedBackup.AsSpan(0xFFC));
        GoldenAssert.AssertEqualsGolden(expectedBackup, result.OutputBytes.Slice(0x40000 + 0x2E000, 0x1000).ToArray());
        GoldenAssert.AssertValueEqualsGolden(original[0x40000 + 0x2DFFF], result.OutputBytes.Span[0x40000 + 0x2DFFF]);
        GoldenAssert.AssertValueEqualsGolden(original[0x40000 + 0x2F000], result.OutputBytes.Span[0x40000 + 0x2F000]);
    }

    /// <summary>Pre-input disclosure uses only the exact AB route and never inherits Standard evidence.</summary>
    [Theory]
    [InlineData("NT51919", "single", true)]
    [InlineData("NT51919", "cascade_2to8", true)]
    [InlineData("NT51929", "single", true)]
    [InlineData("NT51929", "cascade_2to8", true)]
    [InlineData("NT51932", "single", true)]
    [InlineData("NT51932", "cascade_2to8", true)]
    [InlineData("NT51929", "2", false)]
    [InlineData("NT51950", "single", true)]
    [InlineData("NT51950", "cascade", true)]
    [InlineData("NT51950", "cascade_2to8", false)]
    [InlineData("NT51951", "single", true)]
    [InlineData("NT51951", "cascade", true)]
    [InlineData("", "single", false)]
    public void AbReferenceReadinessUsesExactRoute(string icId, string number, bool available)
    {
        CapabilityWorkflowReadiness readiness = BootstrapTestHost.Canonical.CtrlRamAuthoring.GetAbReferenceReadiness(icId, number);
        Assert.Equal(available, readiness.IsAvailable);
        Assert.Equal(available, readiness.HasExactRoute);
        Assert.False(readiness.HasReviewedEvidence);
        Assert.Equal(available, readiness.IsEvidencePending);
        Assert.Equal(available ? CapabilityEvidenceStatus.ContractOnly : CapabilityEvidenceStatus.Missing, readiness.EvidenceStatus);
    }

    /// <summary>Explicit AB inspection retains the declared shared input slots before bank admission.</summary>
    [Fact]
    public async Task AbInspectionRetainsSharedDiscoverySlots()
    {
        using var workspace = TempWorkspace.Create("ab-discovery");
        (_, Dictionary<string, byte[]> bytes) = Inputs();
        string reference = workspace.Write("reference.bin", bytes[CompositionSlotIds.ReplaceBase]);
        string nf = workspace.Write("nf.bin", bytes["replace-ctrlram-nf"]);
        FirmwareInspectionBatchResult result = await BootstrapTestHost.Services.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
            "NT51929", FirmwareInspectionWorkflow.CtrlRamReplace,
            [
                new FirmwareInspectionSnapshotInput("base", reference,
                    CtrlRamRequest: new CtrlRamInspectionRequest("single", new AbCtrlRamDraftState()),
                    AddressSpaceId: CompositionAddressSpaceIds.ReferenceBase),
                new FirmwareInspectionSnapshotInput("nf", nf, AddressSpaceId: "replace-ctrlram-nf"),
            ], TestContext.Current.CancellationToken);
        CtrlRamInspectionDisplay display = Assert.IsType<CtrlRamInspectionDisplay>(result.InspectionsById["base"].CtrlRamDisplay);
        CtrlRamInspectionDisplay declared = BootstrapTestHost.Canonical.CtrlRamAuthoring.GetDiscoveryDisplay("NT51929", "single");
        Assert.NotEmpty(declared.InputSlots);
        Assert.Equal(declared.InputSlots.Select(static slot => (slot.SlotId, slot.Title, slot.Description)),
            display.InputSlots.Select(static slot => (slot.SlotId, slot.Title, slot.Description)));
        Assert.Equal(declared.Regions, display.Regions);
    }

    /// <summary>Each explicit selection reaches the official candidate through the normal session owner.</summary>
    [Theory]
    [InlineData(AbCtrlRamBankSelection.A)]
    [InlineData(AbCtrlRamBankSelection.B)]
    [InlineData(AbCtrlRamBankSelection.Both)]
    public void PrepareCapturesCompleteDraft(AbCtrlRamBankSelection selection)
    {
        var draft = new AbCtrlRamDraftState(selection, new(0x21, 0x32), new(0x29, 0x41));
        var state = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = Inputs();
        CtrlRamAuthoringSessionPreparation result = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(state, "NT51929", "single", paths, bytes, draft);
        Assert.True(result.Succeeded, string.Join("; ", result.Issues.Select(static issue => issue.Message)));
        ActiveSessionSnapshot accepted = result.AcceptedSession!;
        Assert.Equal(draft, accepted.DraftState);
        ResolvedCapability capability = accepted.GetAcceptedCapability(AuthoringDerivedResultKind.Inspection)!;
        Assert.Equal(draft, capability.CtrlRamExecutionPlan!.Draft);
        Assert.Equal(CapabilityPublicationStatus.Candidate, capability.Publication.Value);
        IcReferenceBankCompilationContext context = Assert.IsType<IcReferenceBankCompilationContext>(
            capability.CompiledComposition.V2Details.Provenance.PhysicalContext.BankReference);
        Assert.Equal(selection == AbCtrlRamBankSelection.Both ? 2 : 1, context.Banks.Count);
        Assert.Equal(selection == AbCtrlRamBankSelection.B ? "b-bank" : "a-bank", context.Banks[0].BankId);
        IReadOnlyList<CompiledReferenceBankObservation> observations = accepted.InputSlotStatuses.Single(
            static status => status.AddressSpaceId == CompositionAddressSpaceIds.ReferenceBase).Observation.ReferenceBanks;
        Assert.Equal(context.Banks.Select(static bank => bank.BankId), observations.Select(static bank => bank.BankId));
        Assert.All(observations, static bank => Assert.True(bank.Version.IsKnown));
    }

    /// <summary>Independent nullable edits survive the accepted-session Preview/Build path and real tool.</summary>
    [Theory]
    [InlineData(AbCtrlRamBankSelection.A, true, false)]
    [InlineData(AbCtrlRamBankSelection.B, false, true)]
    [InlineData(AbCtrlRamBankSelection.Both, true, false)]
    [InlineData(AbCtrlRamBankSelection.Both, false, true)]
    [InlineData(AbCtrlRamBankSelection.Both, false, false)]
    public async Task AcceptedSessionBuildUsesBankDraft(AbCtrlRamBankSelection banks, bool editA, bool editB)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Real Combiner evidence requires Windows.");
        }
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = Inputs();
        byte[] original = bytes[CompositionSlotIds.ReplaceBase];
        var state = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        var draft = new AbCtrlRamDraftState(banks, editA ? new(0x21, 0x32) : null, editB ? new(0x29, 0x41) : null);
        using var workspace = TempWorkspace.Create("ab-authoring-build");
        paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
        CtrlRamAuthoringSessionPreparation prepared = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            state, "NT51929", "single", paths, bytes, draft);
        Assert.True(prepared.Succeeded, string.Join("; ", prepared.Issues.Select(static issue => issue.Message)));
        CompositionRunResult output = await CtrlRamReplaceTestSupport.ExecuteAcceptedWithProcessorAsync(
            BootstrapTestHost.Canonical, prepared.AcceptedSession!, true, workspace.PathFor("result.bin"),
            ExternalProcessorEnvironmentTestSupport.AcquireCurrent().Processor, TestContext.Current.CancellationToken);
        Assert.Equal(CompositionExecutionStatus.Succeeded, output.Status);
        GoldenAssert.AssertEqualsGolden(output.OutputBytes.ToArray(), File.ReadAllBytes(workspace.PathFor("result.bin")));
        if (banks == AbCtrlRamBankSelection.B)
        {
            GoldenAssert.AssertEqualsGolden(original[..0x40000], output.OutputBytes[..0x40000].ToArray());
        }
        if (banks == AbCtrlRamBankSelection.A)
        {
            GoldenAssert.AssertEqualsGolden(original[0x40000..], output.OutputBytes[0x40000..].ToArray());
        }
        foreach (int start in new[] { 0, 0x40000 })
        {
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(original.AsSpan(start, 0x40000), out FirmwareConfigMetadata before));
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(output.OutputBytes.Span.Slice(start, 0x40000), out FirmwareConfigMetadata after));
            bool edited = start == 0 ? editA : editB;
            Assert.Equal(edited ? start == 0 ? 0x21 : 0x29 : before.FirmwareVersion, after.FirmwareVersion);
            Assert.Equal(edited ? start == 0 ? 0x32 : 0x41 : before.FirmwareSubVersion, after.FirmwareSubVersion);
        }
    }

    /// <summary>Unsupported selection and malformed Reference return errors rather than Standard fallback.</summary>
    [Theory]
    [InlineData("NT51950", "single", false)]
    [InlineData("NT51929", "2", false)]
    [InlineData("NT51929", "single", true)]
    public void InvalidAbCannotCreateAcceptance(string ic, string number, bool corrupt)
    {
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = Inputs();
        if (corrupt)
        {
            bytes[CompositionSlotIds.ReplaceBase][0x47164] ^= 1;
        }
        var state = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        CtrlRamAuthoringSessionPreparation result = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            state, ic, number, paths, bytes, new AbCtrlRamDraftState());
        Assert.False(result.Succeeded);
        Assert.Null(result.AcceptedSession);
        Assert.NotEmpty(result.Issues);
        Assert.Null(state.CurrentSnapshot);
    }

    /// <summary>New bank drafts invalidate old leases and remain independent between page sessions.</summary>
    [Fact]
    public void TransitionsCompareFullDraftAndKeepSessionsIndependent()
    {
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = Inputs();
        var first = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        var second = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        ICtrlRamAuthoring owner = BootstrapTestHost.Canonical.CtrlRamAuthoring;
        ActiveSessionSnapshot before = owner.PrepareSession(first, "NT51929", "single", paths, bytes, new AbCtrlRamDraftState()).AcceptedSession!;
        ActiveSessionSnapshot isolated = owner.PrepareSession(second, "NT51929", "single", paths, bytes, new AbCtrlRamDraftState()).AcceptedSession!;
        CtrlRamAuthoringTransitionResult unchanged = owner.TransitionFirmwareVersionCompilation(
            first, "NT51929", "single", paths, new AbCtrlRamDraftState());
        Assert.True(unchanged.Succeeded, CompositionExecutionTestSupport.FormatIssues(unchanged.Issues));
        Assert.Same(before, unchanged.Session);
        var desired = new AbCtrlRamDraftState(AbCtrlRamBankSelection.B, bVersion: new(0x29, 0x41));
        CtrlRamAuthoringTransitionResult changed = owner.TransitionFirmwareVersionCompilation(first, "NT51929", "single", paths, desired);
        Assert.True(changed.Succeeded, string.Join("; ", changed.Issues.Select(static issue => issue.Message)));
        Assert.Equal(desired, changed.Session!.DraftState);
        CtrlRamAuthoringTransitionResult repeated = owner.TransitionFirmwareVersionCompilation(
            first, "NT51929", "single", paths, new AbCtrlRamDraftState(AbCtrlRamBankSelection.B, bVersion: new(0x29, 0x41)));
        Assert.True(repeated.Succeeded, CompositionExecutionTestSupport.FormatIssues(repeated.Issues));
        Assert.Same(changed.Session, repeated.Session);
        Assert.NotEqual(before.AuthoringRevision, changed.Session.AuthoringRevision);
        Assert.False(owner.IsFirmwareVersionConfirmationLeaseCurrent(changed.Session, before));
        Assert.Same(isolated, second.CurrentSnapshot);
        ResolvedCapability old = before.GetAcceptedCapability(AuthoringDerivedResultKind.Inspection)!;
        Assert.False(owner.AdoptInspectedBatch(first, AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(old),
            before.InputSlotStatuses).Succeeded);
        Assert.Same(changed.Session, first.CurrentSnapshot);
    }

    /// <summary>A bank version edit never changes which external processors an AB route runs.</summary>
    [Theory]
    [InlineData("NT51929", AbCtrlRamBankSelection.A)]
    [InlineData("NT51929", AbCtrlRamBankSelection.B)]
    [InlineData("NT51929", AbCtrlRamBankSelection.Both)]
    [InlineData("NT51950", AbCtrlRamBankSelection.A)]
    [InlineData("NT51950", AbCtrlRamBankSelection.B)]
    [InlineData("NT51950", AbCtrlRamBankSelection.Both)]
    public void BankVersionEditKeepsTheExternalProcessorList(string ic, AbCtrlRamBankSelection selection)
    {
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = Inputs();
        if (ic == "NT51950")
        {
            byte[] reference = File.ReadAllBytes(Directory.GetFiles(Path.Combine(CanonicalGoldenTestData.Root,
                "NT51950", "ab-merge", "boe-d82t80", "topology-unscoped", "nt51950-ab-boe-d82t80", "expected"),
                "*.bin").Single());
            bytes[CompositionSlotIds.ReplaceBase] = reference;
            paths["replace-ctrlram-normal"] = Path.Combine(Path.GetTempPath(), "captured-950-normal.bin");
            bytes["replace-ctrlram-normal"] = reference.AsSpan(0x25610, 0x5C00).ToArray();
        }
        var state = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        ICtrlRamAuthoring owner = BootstrapTestHost.Canonical.CtrlRamAuthoring;
        CtrlRamAuthoringSessionPreparation prepared =
            owner.PrepareSession(state, ic, "single", paths, bytes, new AbCtrlRamDraftState(selection));
        Assert.True(prepared.Succeeded, string.Join("; ", prepared.Issues.Select(static issue => issue.Message)));
        var desired = new AbCtrlRamDraftState(selection,
            aVersion: selection == AbCtrlRamBankSelection.B ? null : new(0x27, 0x04),
            bVersion: selection == AbCtrlRamBankSelection.A ? null : new(0x29, 0x41));

        CtrlRamAuthoringTransitionResult edited =
            owner.TransitionFirmwareVersionCompilation(state, ic, "single", paths, desired);

        Assert.True(edited.Succeeded, string.Join("; ", edited.Issues.Select(static issue => issue.Message)));
        Assert.NotEqual(prepared.AcceptedSession!.CompilationFingerprint, edited.Session!.CompilationFingerprint);
        (string, string)[] before = CtrlRamReplaceTestSupport.ProcessorList(prepared.AcceptedSession);
        Assert.NotEmpty(before);
        Assert.Equal(before, CtrlRamReplaceTestSupport.ProcessorList(edited.Session));
    }

    /// <summary>Single Reference callers retain their old null and version-draft behavior.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StandardDraftRemainsCompatible(bool edit)
    {
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = Inputs();
        bytes[CompositionSlotIds.ReplaceBase] = bytes[CompositionSlotIds.ReplaceBase][..0x40000];
        CtrlRamFirmwareVersionDraftState? draft = edit ? new(0x21, 0x32) : null;
        CtrlRamAuthoringSessionPreparation result = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            new(ExperienceIds.CtrlRamReplace), "NT51929", "single", paths, bytes, draft);
        Assert.True(result.Succeeded, string.Join("; ", result.Issues.Select(static issue => issue.Message)));
        Assert.Equal(draft, result.AcceptedSession!.DraftState);
        IcPhysicalMapCompilationContext context = Assert.IsType<IcPhysicalMapCompilationContext>(
            result.AcceptedSession.ExactCapability!.CompiledComposition.V2Details.Provenance.Context);
        Assert.Equal(ExperienceIds.CtrlRamReplace, context.ModeId);
        Assert.Null(context.BankReference);
    }

    /// <summary>Inspection rejects later Reference changes before observing any bank version.</summary>
    [Fact]
    public void ChangedCapturedReferenceBlocksInspection()
    {
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = Inputs();
        CtrlRamAuthoringSessionPreparation result = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            new(ExperienceIds.CtrlRamReplace), "NT51929", "single", paths, bytes, new AbCtrlRamDraftState());
        byte[] changed = bytes[CompositionSlotIds.ReplaceBase];
        changed[0x61000] ^= 1;
        CompiledInputArtifactInspectionResult inspection = CompiledInputArtifactInspectionService.Inspect(
            result.AcceptedSession!.ExactCapability!.CompiledComposition, CompositionAddressSpaceIds.ReferenceBase, changed);
        Assert.True(inspection.BlocksBuild);
        Assert.Equal("input.bank-reference.identity-mismatch", inspection.IssueCode);
        Assert.Equal(CompiledInputArtifactInspectionNextAction.SelectCompatibleInput, inspection.NextAction);
        // The refusal is the primary finding: its occurrence is the one that carries the inspection.
        AuthoringInputSlotStatus slot = AuthoringInputSlotInspectionService.InspectBatch(
            result.AcceptedSession.ExactCapability, new AuthoringRevision(1), new Dictionary<string, ReadOnlyMemory<byte>?>
            {
                [CompositionAddressSpaceIds.ReferenceBase] = changed,
            })[CompositionAddressSpaceIds.ReferenceBase];
        CompositionIssueSnapshotIdentity identity = new(slot.WorkflowId, slot.RouteId, slot.AuthoringRevision,
            slot.ResolutionToken, CompositionIssueStage.Authoring);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(
            identity, new(identity, new CapabilityActionAvailability([])), [slot]);
        CompositionIssueOccurrence primary = Assert.Single(snapshot.Occurrences, static occurrence =>
            occurrence.Details.OfType<CompositionIssueInputDetail>().Any(static detail => detail.Inspection is not null));
        Assert.Equal("input.bank-reference.identity-mismatch", primary.OccurrenceId.Cause.Code);
        Assert.Equal(CompositionIssueSeverity.Error, primary.Severity);
        Assert.True(slot.BlocksBuild);
        Assert.Null(slot.AcceptedBytes);
    }

    /// <summary>Bank-local placeholder findings identify the correct full Reference range.</summary>
    [Fact]
    public void BReferenceDiagnosticUsesOuterCoordinates()
    {
        (_, Dictionary<string, byte[]> bytes) = Inputs();
        byte[] reference = bytes[CompositionSlotIds.ReplaceBase];
        reference[0x3000] = 1;
        reference[0x3001] = 2;
        reference[0x43000] = reference[0x43001] = 0xFF;
        // Synthetic obligation tests transport only, without changing admitted profile semantics.
        CompiledComposition composition = AbCtrlRamRuntimeWiringTests.PrepareBankCapability(reference, AbCtrlRamBankSelection.Both,
            extraValidation: CompiledValidationRequirements.RejectUniformInputRanges("uniform", CompiledValidationSeverity.Error,
                "test.uniform", "reference-base", [new ByteRange(0x3000, 2)])).CompiledComposition;
        CompiledInputArtifactInspectionResult result = CompiledInputArtifactInspectionService.Inspect(composition, "reference-base", reference);
        Assert.True(result.BlocksBuild);
        Assert.Equal("test.uniform", result.IssueCode);
        Assert.Equal(new ByteRange(0x43000, 2), result.DiagnosticEvidence!.SourceRange);
        Assert.Equal((byte)0xFF, result.DiagnosticEvidence.RepeatedByte);
        Assert.Contains("b-bank", result.AdmissionIssue!.Message, StringComparison.Ordinal);
    }

    /// <summary>Adopting an asynchronously inspected batch retains its complete compiled AB draft.</summary>
    [Fact]
    public void BatchAdoptionRetainsCompiledDraft()
    {
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = Inputs();
        var draft = new AbCtrlRamDraftState(AbCtrlRamBankSelection.B, bVersion: new(0x29, 0x41));
        ActiveSessionSnapshot prepared = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            new(ExperienceIds.CtrlRamReplace), "NT51929", "single", paths, bytes, draft).AcceptedSession!;
        ResolvedCapability capability = prepared.ExactCapability!;
        IReadOnlyDictionary<string, AuthoringInputSlotStatus> statuses = AuthoringInputSlotInspectionService.InspectBatch(
            capability, new AuthoringRevision(1), new Dictionary<string, ReadOnlyMemory<byte>?>
            {
                [CompositionAddressSpaceIds.ReferenceBase] = bytes[CompositionSlotIds.ReplaceBase],
                ["replace-ctrlram-nf"] = bytes["replace-ctrlram-nf"],
            }, new Dictionary<string, string>
            {
                [CompositionAddressSpaceIds.ReferenceBase] = paths[CompositionSlotIds.ReplaceBase],
                ["replace-ctrlram-nf"] = paths["replace-ctrlram-nf"],
            });
        var destination = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        AuthoringSessionTransitionResult result = BootstrapTestHost.Canonical.CtrlRamAuthoring.AdoptInspectedBatch(
            destination, AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(capability), [.. statuses.Values]);
        Assert.True(result.Succeeded);
        Assert.Equal(draft, result.Snapshot!.DraftState);
    }

    /// <summary>Editing only a disabled bank is explicitly rejected without replacing accepted state.</summary>
    [Fact]
    public void UnselectedBankVersionTransitionIsExplicitlyRejected()
    {
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) = Inputs();
        var state = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        ICtrlRamAuthoring owner = BootstrapTestHost.Canonical.CtrlRamAuthoring;
        ActiveSessionSnapshot before = owner.PrepareSession(state, "NT51929", "single", paths, bytes,
            new AbCtrlRamDraftState(AbCtrlRamBankSelection.A)).AcceptedSession!;
        CtrlRamAuthoringTransitionResult result = owner.TransitionFirmwareVersionCompilation(state, "NT51929", "single", paths,
            new AbCtrlRamDraftState(AbCtrlRamBankSelection.A, bVersion: new(0x29, 0x41)));
        Assert.False(result.Succeeded);
        Assert.Equal("authoring.ctrlram.unselected-bank-version", Assert.Single(result.Issues).Code);
        Assert.Same(before, state.CurrentSnapshot);
    }

    private static async Task AssertMatchesLocalControlsAsync(string member, string number,
        AbCtrlRamBankSelection selection, byte[] reference,
        Dictionary<string, byte[]> bytes, ReadOnlyMemory<byte> actual, int localLength, int bankLength)
    {
        byte[] expected = [.. reference];
        foreach (int bankBase in new[] { 0, bankLength })
        {
            if ((bankBase == 0 && selection == AbCtrlRamBankSelection.B) ||
                (bankBase != 0 && selection == AbCtrlRamBankSelection.A))
            {
                continue;
            }
            byte[] localReference = reference.AsSpan(bankBase, localLength).ToArray();
            if (bankBase != 0)
            {
                foreach (int field in new[] { 0xA100, 0xA110, 0xA120 })
                {
                    uint address = BinaryPrimitives.ReadUInt32LittleEndian(localReference.AsSpan(field, sizeof(uint)));
                    Assert.True(address >= bankLength);
                    BinaryPrimitives.WriteUInt32LittleEndian(localReference.AsSpan(field, sizeof(uint)),
                        address - (uint)bankLength);
                }
            }
            var localBytes = bytes.ToDictionary(static entry => entry.Key,
                static entry => entry.Value, StringComparer.Ordinal);
            localBytes[CompositionSlotIds.ReplaceBase] = localReference;
            using var workspace = TempWorkspace.Create("ab-partial-local-control");
            Dictionary<string, string> localPaths = CompositionExecutionTestSupport.WriteInputFiles(workspace, localBytes);
            CtrlRamAuthoringSessionPreparation localPrepared = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), member, number, localPaths, localBytes);
            Assert.True(localPrepared.Succeeded,
                string.Join("; ", localPrepared.Issues.Select(static issue => issue.Message)));
            Assert.Null(localPrepared.AcceptedSession!.ExactCapability!.CompiledComposition.V2Details.Provenance.PhysicalContext.BankReference);
            CompositionRunResult local = await CtrlRamReplaceTestSupport.ExecuteAcceptedWithProcessorAsync(
                BootstrapTestHost.Canonical, localPrepared.AcceptedSession, true,
                workspace.PathFor("local.bin"), ExternalProcessorEnvironmentTestSupport.AcquireCurrent().Processor,
                TestContext.Current.CancellationToken);
            Assert.Equal(CompositionExecutionStatus.Succeeded, local.Status);
            Assert.Equal(localLength, local.OutputBytes.Length);
            local.OutputBytes.Span.CopyTo(expected.AsSpan(bankBase, localLength));
            if (bankBase == 0)
            {
                continue;
            }
            foreach (int field in new[] { 0xA100, 0xA110, 0xA120 })
            {
                uint address = BinaryPrimitives.ReadUInt32LittleEndian(expected.AsSpan(bankBase + field, sizeof(uint)));
                BinaryPrimitives.WriteUInt32LittleEndian(expected.AsSpan(bankBase + field, sizeof(uint)),
                    checked(address + (uint)bankLength));
            }
            uint crc = AbMergeGoldenRegressionTests.CalculateCrc32Mpeg2(expected.AsSpan(bankBase + 0xA100, 0x30));
            BinaryPrimitives.WriteUInt32LittleEndian(expected.AsSpan(bankBase + 0xA130, sizeof(uint)), crc);
            GoldenAssert.AssertValueEqualsGolden(crc, BinaryPrimitives.ReadUInt32LittleEndian(actual.Span.Slice(bankBase + 0xA130, sizeof(uint))));
        }
        GoldenAssert.AssertEqualsGolden(expected, actual.ToArray());
    }

    internal static (Dictionary<string, string> Paths, Dictionary<string, byte[]> Bytes) Inputs()
    {
        // Authoring-only callers use captured bytes. Build callers write matching input files first.
        return (new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = Path.Combine(Path.GetTempPath(), "captured-ab-reference.bin"),
            ["replace-ctrlram-nf"] = Path.Combine(Path.GetTempPath(), "captured-shared-nf.bin"),
        }, new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath("ab-merge", "NT51929", "expected-output", "t05-d06")),
            ["replace-ctrlram-nf"] = [0xA5],
        });
    }
}
