// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Security.Cryptography;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Synthetic CtrlRAM bases retain source identity while replacing only the declared payload.</summary>
public sealed class CtrlRamVendorFooterBaseTests
{
    private static readonly DateTimeOffset RunTime = new(2026, 12, 15, 12, 34, 56, TimeSpan.Zero);

    /// <summary>Base-only discovery exposes the declared footer method and payload before a replacement is selected.</summary>
    [Theory]
    [InlineData((byte)0, "checksum32")]
    [InlineData((byte)1, "crc32")]
    [InlineData((byte)2, "md5")]
    [InlineData((byte)3, "sha1")]
    [InlineData((byte)4, "sha256")]
    public void BaseDiscoveryPublishesDeclaredFooter(byte code, string algorithm)
    {
        byte[] payload = Nt51925MapClassificationTests.CreateReference(2, 0x40000, fullFlash: true);
        byte[] reference = [.. payload, .. VendorFooterBuilder.Build(payload, code, algorithm, RunTime.DateTime).Bytes];

        FirmwareInspectionStatusBatch result = ((CtrlRamAuthoringExperience)BootstrapTestHost.Canonical.CtrlRamAuthoring)
            .InspectInputSlots("NT51925",
                [new FirmwareInspectionSnapshotInput("base", "base.bin", CtrlRamRequest: new("single"),
                    AddressSpaceId: CompositionAddressSpaceIds.ReferenceBase)], _ => reference);

        Assert.Empty(result.Issues);
        CtrlRamBaseInspection inspection = Assert.IsType<CtrlRamBaseInspection>(result.CtrlRamBaseInspection);
        Assert.Equal(CtrlRamBaseKind.StandardFlash, inspection.Kind);
        Assert.Equal(FileStamp.FromBytes(reference), inspection.ReferenceStamp);
        Assert.Equal((new ByteRange(0, payload.Length), new VendorFooterIntent("inx", "inx-footer", algorithm)),
            inspection.VendorFooter);
        VendorFooterReadResult read = VendorFooterReader.Read(
            reference, [payload.Length], new Dictionary<byte, string> { [code] = algorithm });
        VendorFooterParseResult fields = Assert.IsType<VendorFooterParseResult>(inspection.VendorFooterFields);
        Assert.Equal(code == 0 ? VendorFooterParseState.Supported : VendorFooterParseState.NotSupported, fields.State);
        Assert.Equal(code, fields.MethodCode);
        Assert.Equal(new DateOnly(2026, 12, 15), fields.Date);
        Assert.Equal(new TimeOnly(12, 34, 56), fields.Time);
        Assert.Equal(code == 0 ? null : "input.vendor-footer.method-not-supported", fields.ReasonCode);
        Assert.Equal(["Date", "Time", "Method", "Value", "Zero"], fields.Fields.Select(static field => field.Name));
        Assert.Equal(reference.AsSpan(payload.Length).ToArray(),
            fields.Fields.SelectMany(static field => field.RawBytes.ToArray()).ToArray());
        ReadOnlyMemory<byte> value = Assert.Single(fields.Fields, static field => field.Name == "Value").RawBytes;
        Assert.True(read.Value!.Value.Span.SequenceEqual(value.Span));
    }

    /// <summary>Editing the firmware version re-inspects only the payload of an accepted footer-bearing Base.</summary>
    [Fact]
    public void FooterBaseRemainsBuildableAfterFirmwareVersionTransition()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] payload = Nt51925MapClassificationTests.CreateReference(2, 0x40000, fullFlash: true);
        byte[] reference = [.. payload, .. VendorFooterBuilder.Build(payload, 4, "sha256", RunTime.DateTime).Bytes];
        AuthoringSessionState session = new(ExperienceIds.CtrlRamReplace);
        CtrlRamAuthoringSessionPreparation prepared = PrepareResult(workspace, reference, session);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot before = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        Dictionary<string, string> paths = before.Slots.ToDictionary(
            static slot => slot.DefinitionId == CompositionAddressSpaceIds.ReferenceBase
                ? CompositionSlotIds.ReplaceBase
                : slot.DefinitionId,
            static slot => slot.SelectedPath!, StringComparer.Ordinal);
        CtrlRamFirmwareVersionDraftState draft = new(0x27, 0x04);

        CtrlRamAuthoringTransitionResult result = BootstrapTestHost.Canonical.CtrlRamAuthoring
            .TransitionFirmwareVersionCompilation(session, "NT51925", "single", paths, draft);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Issues));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(result.Session);
        Assert.True(accepted.HasCurrentInputInspection);
        Assert.Equal(draft, accepted.DraftState);
        Assert.NotEqual(before.AuthoringRevision, accepted.AuthoringRevision);
        AuthoringInputSlotStatus status = Assert.Single(accepted.InputSlotStatuses,
            static status => status.AddressSpaceId == CompositionAddressSpaceIds.ReferenceBase);
        Assert.False(status.BlocksBuild);
        Assert.Equal(FileStamp.FromBytes(reference), status.FileStamp);
        Assert.Equal(new ByteRange(payload.Length, VendorFooterBuilder.Length), status.Inspection!.IgnoredTrailingRange);
        Assert.Equal(new VendorFooterIntent("inx", "inx-footer", "sha256"), status.Inspection.ReferenceFooter);
    }

    /// <summary>A nonstandard source-envelope footer is verified and replaced after payload changes.</summary>
    [Fact]
    public async Task SourceEnvelopeFooterIsVerifiedAndRecomputedAfterReplace()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] payload = new byte[0x60000];
        AbMergeFormatRuntimeTests.CreateTp(0x97, 1).CopyTo(payload, 0);
        payload[0x36000 + FirmwareConfigLayout.CommonFwMajorVersionOffset] = 2;
        payload[0] = 0x71;
        byte[] reference = [.. payload, .. VendorFooterBuilder.Build(payload, 4, "sha256", RunTime.AddDays(-1).DateTime).Bytes];
        CtrlRamAuthoringSessionPreparation prepared = PrepareResult(workspace, reference, icId: "NT51950");
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        byte[] expectedPayload = [.. payload];
        expectedPayload[0x2B210] = 0x5A;
        byte[] expected = [.. expectedPayload, 0x20, 0x26, 0x12, 0x15, 0x12, 0x34, 0x56, 4,
            .. SHA256.HashData(expectedPayload).AsSpan(0, 4), 0, 0, 0, 0];

        CompositionRunResult result = await ExecuteAsync(accepted);
        reference[payload.Length + 8] ^= 0x80;
        CtrlRamAuthoringSessionPreparation corrupted = PrepareResult(workspace, reference, icId: "NT51950");
        CtrlRamAuthoringSessionPreparation withoutFooter = PrepareResult(workspace, payload, icId: "NT51950");

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        Assert.Equal(expected, result.OutputBytes.ToArray());
        Assert.Equal(payload, result.InspectionSnapshot!.ReferenceBytes.ToArray());
        Assert.Equal(expectedPayload, result.InspectionSnapshot.OutputBytes.ToArray());
        Assert.False(corrupted.Succeeded);
        Assert.Null(corrupted.AcceptedSession);
        Assert.Equal(VendorFooterReader.ValueMismatchIssueCode, Assert.Single(corrupted.Issues).Code);
        Assert.True(withoutFooter.Succeeded, CompositionExecutionTestSupport.FormatIssues(withoutFooter.Issues));
    }

    /// <summary>A declared base footer is verified, excluded from Replace and recomputed over the complete output.</summary>
    [Fact]
    public async Task DeclaredFooterBaseRecomputesFooterAfterReplace()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] payload = Nt51925MapClassificationTests.CreateReference(2, 0x40000, fullFlash: true);
        byte[] reference = [.. payload, .. VendorFooterBuilder.Build(payload, 4, "sha256", RunTime.AddDays(-1).DateTime).Bytes];
        byte[] original = [.. reference];
        ActiveSessionSnapshot accepted = Prepare(workspace, reference);
        CompositionOutputBundleProposal proposal = (await BootstrapTestHost.Services.CompositionOutputNaming.PrepareBundleProposalAsync(
            accepted, TestContext.Current.CancellationToken)).Proposal!;
        CompositionOutputInputSummary confirmed = Assert.Single(proposal.Confirmation!.Inputs,
            static input => input.BindingId == CompositionAddressSpaceIds.ReferenceBase);
        Assert.Equal(original.LongLength, confirmed.SizeBytes);
        Assert.Equal(TestSha256.Compute(original), confirmed.Sha256);
        Assert.Equal(FileStamp.FromBytes(payload), confirmed.Inspection!.PayloadStamp);
        Assert.Equal(original, Assert.Single(proposal.Admission.Sources,
            static input => input.Summary.BindingId == CompositionAddressSpaceIds.ReferenceBase).Bytes.ToArray());
        byte[] expectedPayload = ExpectedPayload(payload);
        byte[] expected = [.. expectedPayload, 0x20, 0x26, 0x12, 0x15, 0x12, 0x34, 0x56, 4,
            .. SHA256.HashData(expectedPayload).AsSpan(0, 4), 0, 0, 0, 0];

        CompositionRunResult result = await ExecuteAsync(accepted);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        Assert.Equal(expected, result.OutputBytes.ToArray());
        Assert.Equal(payload, result.InspectionSnapshot!.ReferenceBytes.ToArray());
        Assert.Equal(expectedPayload, result.InspectionSnapshot.OutputBytes.ToArray());
        InputArtifactSummary reported = Assert.Single(result.Report.Inputs,
            static input => input.AddressSpaceId == CompositionAddressSpaceIds.ReferenceBase);
        Assert.Equal(confirmed.BindingId, reported.ArtifactId);
        Assert.Equal(confirmed.SizeBytes, reported.Size);
        Assert.Equal(confirmed.Sha256, reported.Sha256);
        Assert.Equal(FileStamp.FromBytes(reference), accepted.InputSlotStatuses.Single(
            static status => status.AddressSpaceId == CompositionAddressSpaceIds.ReferenceBase).FileStamp);
        Assert.Equal(reference.LongLength, CompiledInputArtifactInspectionService.ResolveMaximumContentReadBytes(
            accepted.ExactCapability!.CompiledComposition, CompositionAddressSpaceIds.ReferenceBase));
        Assert.Equal(original, reference);
        Assert.Equal(new ByteRange(payload.Length, 16), result.Report.Mutations[^1].TargetRange);
        Assert.EndsWith("_INX.bin", result.OutputFileName, StringComparison.Ordinal);
    }

    /// <summary>Explicit off omits the Base footer while retaining the complete replaced payload.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("checksum32")]
    public async Task DisabledFooterKeepsFullPayloadWithoutFooterMutation(string? explicitMethod)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] payload = Nt51925MapClassificationTests.CreateReference(2, 0x40000, fullFlash: true);
        byte[] reference = [.. payload, .. VendorFooterBuilder.Build(payload, 4, "sha256", RunTime.DateTime).Bytes];
        ActiveSessionSnapshot accepted = Prepare(workspace, reference);

        CompositionRunResult result = await ExecuteAsync(accepted, disableFooter: true,
            footerIntent: explicitMethod is null ? null : new VendorFooterIntent("inx", "inx-footer", explicitMethod));

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        Assert.Equal(ExpectedPayload(payload), result.OutputBytes.ToArray());
        Assert.DoesNotContain(result.Report.Mutations, static mutation => mutation.Kind == CompositionOperationKind.AppendVendorFooter);
        Assert.DoesNotContain("_INX", result.OutputFileName, StringComparison.Ordinal);
    }

    /// <summary>The host seeds vendor options from the accepted Base inspection, including naming.</summary>
    [Fact]
    public async Task VendorSessionReceivesAcceptedBaseFooter()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] payload = Nt51925MapClassificationTests.CreateReference(2, 0x40000, fullFlash: true);
        byte[] reference = [.. payload, .. VendorFooterBuilder.Build(payload, 4, "sha256", RunTime.DateTime).Bytes];
        ActiveSessionSnapshot accepted = Prepare(workspace, reference);

        IVendorOptionsSession options = BootstrapTestHost.Services.CreateVendorOptionsSession(accepted);

        Assert.Equal(new VendorFooterIntent("inx", "inx-footer", "sha256"), options.BaseFooter);
        Assert.False(options.DisableFooter);
        Assert.Equal("out_INX.bin", options.ResolveOutputFileName("out.bin"));
        Assert.Equal((await ExecuteAsync(accepted)).OutputBytes.Length, options.OutputLength);
        options.DisableFooter = true;
        Assert.Equal("out.bin", options.ResolveOutputFileName("out.bin"));
        Assert.Equal((await ExecuteAsync(accepted, disableFooter: true)).OutputBytes.Length, options.OutputLength);
    }

    /// <summary>A base with no footer retains the existing complete Replace output without an appended footer.</summary>
    [Fact]
    public async Task BaseWithoutFooterKeepsExistingBytes()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] reference = Nt51925MapClassificationTests.CreateReference(2, 0x40000, fullFlash: true);
        ActiveSessionSnapshot accepted = Prepare(workspace, reference);

        CompositionRunResult result = await ExecuteAsync(accepted);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        Assert.Equal(ExpectedPayload(reference), result.OutputBytes.ToArray());
        Assert.Equal(reference, result.InspectionSnapshot!.ReferenceBytes.ToArray());
        Assert.Null(Assert.Single(accepted.InputSlotStatuses,
            static status => status.AddressSpaceId == CompositionAddressSpaceIds.ReferenceBase).Inspection!.ReferenceFooter);
        Assert.DoesNotContain(result.Report.Mutations, static mutation => mutation.Kind == CompositionOperationKind.AppendVendorFooter);
    }

    /// <summary>A declared footer with a mismatched value never grants a Replace session.</summary>
    [Fact]
    public void InvalidFooterBaseIsRefused()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] payload = Nt51925MapClassificationTests.CreateReference(2, 0x40000, fullFlash: true);
        byte[] reference = [.. payload, .. VendorFooterBuilder.Build(payload, 4, "sha256", RunTime.DateTime).Bytes];
        reference[payload.Length + 8] ^= 0x80;

        CtrlRamAuthoringSessionPreparation result = PrepareResult(workspace, reference);

        Assert.False(result.Succeeded);
        Assert.Null(result.AcceptedSession);
        Assert.Equal(VendorFooterReader.ValueMismatchIssueCode, Assert.Single(result.Issues).Code);
    }

    private static ActiveSessionSnapshot Prepare(TempWorkspace workspace, byte[] reference)
    {
        CtrlRamAuthoringSessionPreparation result = PrepareResult(workspace, reference);
        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Issues));
        return Assert.IsType<ActiveSessionSnapshot>(result.AcceptedSession);
    }

    private static CtrlRamAuthoringSessionPreparation PrepareResult(TempWorkspace workspace, byte[] reference,
        AuthoringSessionState? session = null, string icId = "NT51925")
    {
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = reference,
            ["replace-ctrlram-vn"] = [0x5A, .. new byte[0x11F]],
        };
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = workspace.Write("base.bin", reference),
            ["replace-ctrlram-vn"] = workspace.Write("vn.bin", inputs["replace-ctrlram-vn"]),
        };
        return BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            session ?? new AuthoringSessionState(ExperienceIds.CtrlRamReplace), icId, "single", paths, inputs);
    }

    private static byte[] ExpectedPayload(byte[] reference)
    {
        byte[] expected = [.. reference];
        expected[0x2D000] = 0x5A;
        return expected;
    }

    private static ValueTask<CompositionRunResult> ExecuteAsync(ActiveSessionSnapshot accepted, bool disableFooter = false,
        VendorFooterIntent? footerIntent = null)
    {
        CanonicalTestContext canonical = BootstrapTestHost.Canonical;
        WorkbenchCtrlRamPhysicalInputTests.InspectingProcessor processor = new(
            static request => ExternalProcessorResult.Success(request.InputBytes, [], []));
        CompositionExecutionExperience execution = new(canonical.Catalog, new ProtectedCompositionDestinationProvider(),
            () => new CompositionExternalProcessorLease(1, processor), static generation => generation == 1,
            new FakeClock([RunTime, RunTime, RunTime.AddSeconds(1)]), canonical.AbMergeAuthoring,
            new FileContentSnapshotInspector(), new Lazy<ICanonicalDynamicCompilationAdapter>(
                static () => CompositionHostServices.CreateBuiltInFirmwareSource().CreateDynamicCompiler().Require()));
        return CtrlRamReplaceTestSupport.ExecuteAcceptedWithProcessorAsync(canonical, accepted, false, null, processor,
            TestContext.Current.CancellationToken, execution: execution, disableFooter: disableFooter, footerIntent: footerIntent);
    }
}
