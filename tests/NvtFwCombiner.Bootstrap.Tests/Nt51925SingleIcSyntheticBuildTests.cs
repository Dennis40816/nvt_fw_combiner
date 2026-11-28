// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Buffers.Binary;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Single-IC candidate Build coverage: no official output to compare.</summary>
public sealed class Nt51925SingleIcSyntheticBuildTests
{
    /// <summary>Writes the declared Standard image from single-IC FWConfig: no official output to compare.</summary>
    [Theory(DisplayName = "NT51925 single-IC Standard Merge Build: no official output to compare")]
    [InlineData(1, 0x30000, "nt51925-standard-merge-256k")]
    [InlineData(1, 0x40000, "nt51925-standard-merge-256k")]
    [InlineData(2, 0x30000, "nt51925-standard-merge-fw2-256k")]
    [InlineData(2, 0x40000, "nt51925-standard-merge-fw2-256k")]
    public async Task StandardMergeBuildWritesSingleIcNoOfficialOutputToCompareAsync(
        byte major, int sourceCapacity, string expectedMapId)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nt51925-single-standard");
        byte[] tp = CreateReference(GetSingleMap(major, sourceCapacity), major);
        CompiledComposition declared = Nt51925VersionSelectionTests.CompileStandard(tp);
        FirmwareImageMap map = declared.V2Details.Provenance.ResolvedMap.ImageMap;
        ByteRange tpRange = GetRegion(map, "tp-code");
        ByteRange dpRange = GetRegion(map, "dp-code");
        byte[] dp = new byte[checked((int)map.CapacityBytes)];
        Pattern(checked((int)dpRange.Length), 17).CopyTo(dp, checked((int)dpRange.Start));
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.TpInput] = workspace.Write("source-a.bin", tp),
            [CompositionAddressSpaceIds.DpInput] = workspace.Write("source-b.bin", dp),
        };
        AuthoringSessionState session = new(ExperienceIds.StandardMerge);
        CompiledAuthoringSessionPreparation prepared = BootstrapTestHost.Services.StandardMergeAuthoring.PrepareSession(
            session, "NT51925",
            [new(CompositionAddressSpaceIds.TpInput, paths[CompositionAddressSpaceIds.TpInput], tp),
                new(CompositionAddressSpaceIds.DpInput, paths[CompositionAddressSpaceIds.DpInput], dp)]);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
        AssertAcceptedCandidate(accepted, session);
        CompositionPlan plan = accepted.ExactCapability!.CompiledComposition.Plan;
        Assert.Equal(expectedMapId, accepted.ExactCapability.CompiledComposition.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
        Assert.Equal(ImageInitializationKind.Blank, plan.OutputInitialization.Kind);
        Assert.Equal((byte)0, plan.OutputInitialization.FillByte);
        Assert.Equal([new ByteRange(0, 0x30000), new ByteRange(0x3E000, 0x2000)],
            plan.OrderedOperations.SelectMany(static operation => operation.DeclaredWriteRanges));
        Assert.All(plan.OrderedOperations, static operation => Assert.Equal(CompositionOperationKind.CopyRange, operation.Kind));

        CompositionRunResult result = await BootstrapTestHost.Services.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(accepted, paths, build: true, automaticOutputDirectory: workspace.Root),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);

        byte[] actual = AssertCommitted(result, workspace, checked((int)map.CapacityBytes));
        AssertRangeEqual(tp, actual, tpRange);
        AssertRangeEqual(dp, actual, dpRange);
        AssertOutsideRangesEqual(dp, actual, [tpRange, dpRange]);
        Assert.Equal(tp, ReadBytes(paths["tp-input"]));
        Assert.Equal(dp, ReadBytes(paths["dp-input"]));
    }

    /// <summary>Runs the registered single-IC postbuild and commits its exact capacity: no official output to compare.</summary>
    [Theory(DisplayName = "NT51925 single-IC CtrlRAM Replace Build: no official output to compare")]
    [InlineData(1, 0x30000, "nt51925-ctrlram-fw141-single-tp-work-192k")]
    [InlineData(1, 0x40000, "nt51925-ctrlram-fw141-single-full-flash-256k")]
    [InlineData(2, 0x30000, "nt51925-ctrlram-fw200-single-tp-work-192k")]
    [InlineData(2, 0x40000, "nt51925-ctrlram-fw200-single-full-flash-256k")]
    public async Task CtrlRamReplaceBuildWritesSingleIcNoOfficialOutputToCompareAsync(
        byte major, int capacity, string expectedMapId)
    {
        Assert.True(OperatingSystem.IsWindows(), "The registered legacy Combiner requires the Windows host gate.");
        using TempWorkspace workspace = TempWorkspace.Create("nt51925-single-replace");
        FirmwareImageMap map = GetSingleMap(major, capacity);
        byte[] reference = CreateReference(map, major);
        Dictionary<string, byte[]> inputs = CreateReplacementInputs(map, reference);
        Dictionary<string, string> paths = inputs.ToDictionary(
            static pair => pair.Key, pair => workspace.Write(pair.Key + ".bin", pair.Value), StringComparer.Ordinal);
        AuthoringSessionState session = new(ExperienceIds.CtrlRamReplace);
        CtrlRamAuthoringSessionPreparation prepared = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            session, "NT51925", IcNumberSelectionTokens.SingleChip, paths, inputs);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        AssertAcceptedCandidate(accepted, session);
        CompiledComposition composition = accepted.ExactCapability!.CompiledComposition;
        Assert.Equal(ProfileId(major), composition.V2Details.ProfileId);
        Assert.Equal(expectedMapId, composition.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
        ByteRange[] writes = AssertReplacementPlan(composition.Plan, map, major);
        CapabilityActionReadinessSnapshot readiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
            await BootstrapTestHost.Canonical.CtrlRamAuthoring.GetActionReadinessAsync(
                "NT51925", IcNumberSelectionTokens.SingleChip, paths, accepted, TestContext.Current.CancellationToken));
        Assert.True(readiness.Build.IsAvailable, string.Join("; ", readiness.Build.Blockers.Select(static blocker => blocker.Code)));

        CompositionRunResult result = await BootstrapTestHost.Services.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(accepted, paths, build: true,
                automaticOutputDirectory: workspace.Root, actionReadiness: readiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);

        byte[] actual = AssertCommitted(result, workspace, capacity);
        Assert.Equal("nt51925-ctrlram-replace_UNVERIFIED.bin", result.OutputFileName);
        AssertPostbuildEvidence(result, writes, major);
        AssertOutsideRangesEqual(reference, actual, writes);
        AssertReplacementBytes(map, inputs, actual);
        Assert.All(inputs, pair => Assert.Equal(pair.Value, ReadBytes(paths[pair.Key])));
        Assert.True(BuiltInFirmwareInspection.TryReadFirmwareConfigBackupMetadata(
            BootstrapTestHost.Canonical.Projection, "NT51925", actual, out FirmwareConfigMetadata config));
        Assert.Equal(1, config.ChipNumber);
        Assert.Equal(major == 1 ? "1.4.1" : "2.0.0", config.CommonFwVersion);
    }

    private static void AssertAcceptedCandidate(ActiveSessionSnapshot accepted, AuthoringSessionState session)
    {
        Assert.Same(accepted, session.CurrentSnapshot);
        Assert.True(accepted.HasCurrentInputInspection);
        Assert.All(accepted.InputSlotStatuses, static status => Assert.False(status.BlocksBuild));
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(accepted.ExactCapability);
        Assert.True(capability.ExecutionAdmitted);
        Assert.Equal(CapabilityPublicationStatus.Candidate, capability.Publication.Value);
        Assert.Equal(CapabilityEvidenceStatus.ContractOnly, capability.Evidence.Value);
    }

    private static byte[] AssertCommitted(CompositionRunResult result, TempWorkspace workspace, int capacity)
    {
        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.NotNull(result.CommittedOutputId);
        Assert.True(result.Report.Output.Committed);
        Assert.Equal(capacity, result.OutputSize);
        Assert.EndsWith("_UNVERIFIED.bin", result.OutputFileName, StringComparison.Ordinal);
        byte[] actual = ReadBytes(workspace.PathFor(result.OutputFileName));
        Assert.Equal(capacity, actual.Length);
        Assert.Equal(result.OutputBytes.ToArray(), actual);
        return actual;
    }

    private static ByteRange[] AssertReplacementPlan(CompositionPlan plan, FirmwareImageMap map, byte major)
    {
        ByteRange[] replacements = [.. map.Regions.Where(static region => region.Kind == FirmwareRegionKind.CtrlRam)
            .Select(static region => region.Range).OrderBy(static range => range.Start)];
        // Runtime mappings lower to ReplaceRange (V2CompositionPlanCompiler.RuntimeReferenceReplace.cs:84).
        CompositionOperation[] replacementOperations = [.. plan.OrderedOperations
            .Where(static operation => operation.Kind == CompositionOperationKind.ReplaceRange)];
        Assert.Equal(4, replacementOperations.Length);
        Assert.Equal(replacements, replacementOperations.Select(static operation => operation.TargetRange).OrderBy(static range => range.Start));
        Assert.All(replacementOperations, static operation => Assert.Equal(new ByteRange(0, operation.TargetRange.Length), operation.SourceRange));
        CompositionOperation processor = Assert.Single(plan.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        Assert.Equal(5, plan.OrderedOperations.Count);
        ByteRange[] headerCopy = major == 2 ? [new(0x2E980, 0x100)] : [];
        ByteRange[] writes = [new(0x18, 4), new(0x1C, 4), new(0x3C, 4), new(0x4C, 4), new(0x5C, 4), new(0xFC, 4),
            .. replacements, new(0x2F000, major == 1 ? 0x780 : 0x800), .. headerCopy];
        ByteRange[] ordered = [.. writes.OrderBy(static range => range.Start)];
        Assert.Equal(ordered, processor.DeclaredWriteRanges);
        Assert.Equal([new ByteRange(0, 0x30000)], processor.ExternalProcessorInvocation!.AllowedReadRanges);
        Assert.Equal(new ByteRange(0, 0x30000), processor.TargetRange);
        Assert.Equal(ImageInitializationKind.Reference, plan.OutputInitialization.Kind);
        Assert.Equal(CompositionAddressSpaceIds.ReferenceBase, plan.OutputInitialization.ReferenceSpaceId);
        Assert.Equal(map.CapacityBytes, plan.OutputInitialization.Capacity);
        return ordered;
    }

    private static void AssertPostbuildEvidence(CompositionRunResult result, ByteRange[] writes, byte major)
    {
        OperationRunSummary processor = Assert.Single(result.Report.Operations,
            static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        Assert.Equal(major == 1 ? "nfc.nt51925.ctrlram-postbuild-fw1.4.1" : "nfc.nt51925.ctrlram-postbuild-v1", processor.ProcessorId);
        Assert.Equal("legacy-combiner-1.13.0", processor.ToolBindingId);
        Assert.Equal(writes, processor.ProcessorAllowedWriteRanges);
        Assert.Equal(major == 1 ? 1 : 2, processor.ExecutedCommands.Count);
        Assert.All(processor.ExecutedCommands, static command => Assert.Equal("CRC_Enable", command.Arguments[0]));
    }

    private static FirmwareImageMap GetSingleMap(byte major, int capacity)
    {
        IReadOnlyList<FirmwareImageMap> maps = BuiltInV2BundleRegistry.All["nt51925-ctrlram-replace-candidate"].GetMapVariants(
            ProfileId(major), "0.1.0", "NT51925", ExperienceIds.CtrlRamReplace, out IReadOnlyList<CompositionIssue> issues);
        Assert.Empty(issues);
        return Assert.Single(maps, map => map.CapacityBytes == capacity);
    }

    private static string ProfileId(byte major)
    {
        return major == 1 ? "nt51925-ctrlram-replace-fw141-runtime-single" : "nt51925-ctrlram-replace-fw200-runtime-single";
    }

    private static ByteRange GetRegion(FirmwareImageMap map, string regionId)
    {
        return Assert.Single(map.Regions, region => region.RegionId == regionId).Range;
    }

    private static byte[] CreateReference(FirmwareImageMap map, byte major)
    {
        byte[] reference = Nt51925MapClassificationTests.CreateReference(major, checked((int)map.CapacityBytes));
        foreach (FirmwareRegion region in map.Regions.Where(static region => region.Range.Start >= 0x100 &&
            region.Kind is FirmwareRegionKind.Code or FirmwareRegionKind.Unmapped or FirmwareRegionKind.CtrlRam or FirmwareRegionKind.CustomerInformation))
        {
            Pattern(checked((int)region.Range.Length), 23).CopyTo(reference, checked((int)region.Range.Start));
        }
        ByteRange backup = GetRegion(map, "fw-config-backup");
        ByteRange primary = GetRegion(map, "fw-config-source");
        reference.AsSpan(checked((int)backup.Start), checked((int)backup.Length))
            .CopyTo(reference.AsSpan(checked((int)primary.Start), checked((int)primary.Length)));
        SetHeaderRegion(reference, map, "fw-code", 0x00, 0x08);
        SetHeaderRegion(reference, map, "fw-config-source", 0x38, null);
        SetHeaderRegion(reference, map, "normal-ctrlram", 0x48, null);
        SetHeaderRegion(reference, map, "mp-ctrlram", 0x58, null);
        SetHeaderRegion(reference, map, "fw-header", 0xF8, 0xF4);
        Assert.True(BuiltInFirmwareInspection.TryReadFirmwareConfigBackupMetadata(
            BootstrapTestHost.Canonical.Projection, "NT51925", reference, out FirmwareConfigMetadata config));
        Assert.True(config.IsFirmwareVersionBarValid);
        Assert.Equal(1, config.ChipNumber);
        Assert.Equal(major == 1 ? "1.4.1" : "2.0.0", config.CommonFwVersion);
        return reference;
    }

    private static void SetHeaderRegion(byte[] reference, FirmwareImageMap map, string regionId, int startField, int? lengthField)
    {
        ByteRange range = GetRegion(map, regionId);
        BinaryPrimitives.WriteUInt32LittleEndian(reference.AsSpan(startField, sizeof(uint)), checked((uint)range.Start));
        if (lengthField is { } offset)
        {
            // Undeclared observation: the pinned legacy Combiner 1.13.0 (external-tools/legacy-combiner/1.13.0/manifest.json)
            // reads these size fields as length minus one, and the real NT51925 headers match. No profile declares this encoding.
            BinaryPrimitives.WriteUInt32LittleEndian(reference.AsSpan(offset, sizeof(uint)), checked((uint)(range.Length - 1)));
        }
    }

    private static Dictionary<string, byte[]> CreateReplacementInputs(FirmwareImageMap map, byte[] reference)
    {
        return new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = reference,
            ["replace-ctrlram-normal"] = Pattern(checked((int)GetRegion(map, "normal-ctrlram").Length), 41),
            ["replace-ctrlram-mp"] = Pattern(checked((int)GetRegion(map, "mp-ctrlram").Length), 53),
            ["replace-ctrlram-vn"] = Pattern(checked((int)Assert.Single(map.Regions,
                static region => region.RegionId.StartsWith("vn-ctrlram-", StringComparison.Ordinal)).Range.Length), 67),
            ["replace-ctrlram-nf"] = Pattern(checked((int)GetRegion(map, "nf-ctrlram").Length), 79),
        };
    }

    private static void AssertReplacementBytes(FirmwareImageMap map, Dictionary<string, byte[]> inputs, byte[] actual)
    {
        Dictionary<string, string> regions = new(StringComparer.Ordinal)
        {
            ["normal-ctrlram"] = "replace-ctrlram-normal",
            ["mp-ctrlram"] = "replace-ctrlram-mp",
            ["nf-ctrlram"] = "replace-ctrlram-nf",
            [Assert.Single(map.Regions, static region => region.RegionId.StartsWith("vn-ctrlram-", StringComparison.Ordinal)).RegionId] = "replace-ctrlram-vn",
        };
        foreach ((string regionId, string slotId) in regions)
        {
            ByteRange range = GetRegion(map, regionId);
            Assert.Equal(inputs[slotId], actual.AsSpan(checked((int)range.Start), checked((int)range.Length)).ToArray());
        }
        ByteRange primary = GetRegion(map, "fw-config-source");
        ByteRange backup = GetRegion(map, "fw-config-backup");
        Assert.Equal(actual.AsSpan(checked((int)primary.Start), checked((int)primary.Length)).ToArray(),
            actual.AsSpan(checked((int)backup.Start), checked((int)backup.Length)).ToArray());
    }

    private static byte[] Pattern(int length, int seed)
    {
        return [.. Enumerable.Range(0, length).Select(index => (byte)(((index * 37) + seed) % 251))];
    }

    private static void AssertOutsideRangesEqual(byte[] reference, byte[] actual, ByteRange[] writes)
    {
        Assert.Equal(reference.Length, actual.Length);
        foreach (ByteRange range in new ByteRange(0, reference.Length).Subtract(writes))
        {
            AssertRangeEqual(reference, actual, range);
        }
    }

    private static void AssertRangeEqual(byte[] expected, byte[] actual, ByteRange range)
    {
        Assert.Equal(expected.AsSpan(checked((int)range.Start), checked((int)range.Length)).ToArray(),
            actual.AsSpan(checked((int)range.Start), checked((int)range.Length)).ToArray());
    }

    private static byte[] ReadBytes(string path)
    {
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        byte[] bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        return bytes;
    }
}
