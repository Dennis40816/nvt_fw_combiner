// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Buffers.Binary;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Preparation and execution must agree on an accepted numeric CtrlRAM request.</summary>
public sealed class CtrlRamNumericRequestExecutionTests
{
    /// <summary>An accepted numeric cascade alias must reach Preview with the compiled IC-number policy.</summary>
    [Fact]
    public async Task AcceptedNumericCascadeRequestCanBePreviewed()
    {
        CompositionRunResult result = await PreviewAsync("2");

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Null(result.CommittedOutputId);
        Assert.Equal(0x3C000, result.OutputBytes.Length);
        Assert.Equal((byte)0x5A, result.OutputBytes.Span[0x315D0]);
        Assert.Equal("nt51926-ctrlram-replace.bin", result.OutputFileName);
    }

    /// <summary>Numeric and token requests preserve the same accepted plan and complete preview output.</summary>
    [Fact]
    public async Task NumericAndTokenRequestsProduceTheSamePlanAndPreview()
    {
        CompositionRunResult numeric = await PreviewAsync("2");
        CompositionRunResult token = await PreviewAsync("cascade");
        ResolvedCapability numericCapability = Assert.IsType<ResolvedCapability>(numeric.ResolvedCapability);
        ResolvedCapability tokenCapability = Assert.IsType<ResolvedCapability>(token.ResolvedCapability);
        AcceptedCtrlRamExecutionPlan numericPlan = Assert.IsType<AcceptedCtrlRamExecutionPlan>(numericCapability.CtrlRamExecutionPlan);
        AcceptedCtrlRamExecutionPlan tokenPlan = Assert.IsType<AcceptedCtrlRamExecutionPlan>(tokenCapability.CtrlRamExecutionPlan);

        Assert.Equal("CascadeSelector:cascade", numericPlan.IcNumberSelection.ToStableToken());
        Assert.Equal(tokenPlan.IcNumberSelection.ToStableToken(), numericPlan.IcNumberSelection.ToStableToken());
        Assert.Equal(tokenCapability.CompiledComposition.V2Details.Provenance.ResolvedMap.TopologySelection,
            numericCapability.CompiledComposition.V2Details.Provenance.ResolvedMap.TopologySelection);
        Assert.Equal(tokenCapability.CompiledComposition.CompilationFingerprint,
            numericCapability.CompiledComposition.CompilationFingerprint);
        Assert.Equal(JsonSerializer.Serialize(tokenCapability.CompiledComposition.Plan),
            JsonSerializer.Serialize(numericCapability.CompiledComposition.Plan));
        Assert.Equal(token.OutputFileName, numeric.OutputFileName);
        Assert.Equal(token.OutputBytes.ToArray(), numeric.OutputBytes.ToArray());
    }

    private static async Task<CompositionRunResult> PreviewAsync(string number)
    {
        byte[] reference = CreateReference();
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = Path.GetFullPath("synthetic-numeric-reference.bin"),
            ["replace-ctrlram-vn"] = Path.GetFullPath("synthetic-vn.bin"),
        };
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = reference,
            ["replace-ctrlram-vn"] = [0x5A],
        };
        CompositionHostServices host = BootstrapTestHost.Services;
        AuthoringSessionState session = new(ExperienceIds.CtrlRamReplace);

        CtrlRamAuthoringSessionPreparation prepared = host.CtrlRamAuthoring.PrepareSession(
            session, "NT51926", number, paths, inputs);

        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(accepted.ExactCapability);
        Assert.Equal("nt51926-ctrlram-replace-fw141-runtime-cascade",
            capability.CompiledComposition.V2Details.ProfileId);
        Assert.Equal(IcNumberInputMode.CascadeSelector,
            capability.CompiledComposition.V2Details.IcNumberInputMode);
        CapabilityActionReadinessSnapshot readiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
            await host.CtrlRamAuthoring.GetActionReadinessAsync(
                "NT51926", number, paths, accepted, TestContext.Current.CancellationToken));
        Assert.True(readiness.Preview.IsAvailable);

        CompositionRunResult result = await host.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(accepted, paths, build: false, actionReadiness: readiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal(host.CompositionOutputNaming.ResolveAcceptedOutput(accepted).OutputName.FileName,
            result.OutputFileName);
        return result;
    }

    private static byte[] CreateReference()
    {
        IReadOnlyList<FirmwareImageMap> maps = BuiltInV2BundleRegistry.All["nt51926-ctrlram-replace-candidate"].GetMapVariants(
            "nt51926-ctrlram-replace-fw141-runtime-cascade", "0.4.0", "NT51926", ExperienceIds.CtrlRamReplace,
            out IReadOnlyList<CompositionIssue> issues);
        Assert.Empty(issues);
        FirmwareImageMap map = Assert.Single(maps, static candidate => candidate.MapId == "nt51926-ctrlram-fw141-tp-work-240k");
        byte[] reference = new byte[checked((int)map.CapacityBytes)];
        ByteRange backup = GetRegion(map, "fw-config-backup");
        int backupStart = checked((int)backup.Start);
        reference[backupStart + FirmwareConfigLayout.FirmwareVersionBarOffset] = 0xFF;
        reference[backupStart + FirmwareConfigLayout.ChipNumberOffset] = 2;
        reference[backupStart + FirmwareConfigLayout.CommonFwMajorVersionOffset] = 1;
        reference[backupStart + FirmwareConfigLayout.CommonFwMinorVersionOffset] = 4;
        reference[backupStart + FirmwareConfigLayout.CommonFwAdditionalVersionOffset] = 1;
        byte[] nvtMarker = [0x00, 0x4E, 0x56, 0x54];
        nvtMarker.CopyTo(reference, reference.Length - nvtMarker.Length);
        ByteRange config = GetRegion(map, "fw-config-source");
        reference.AsSpan(backupStart, checked((int)backup.Length))
            .CopyTo(reference.AsSpan(checked((int)config.Start), checked((int)config.Length)));

        FirmwareImageMap headerMap = Assert.Single(BuiltInV2BundleRegistry.All["nt51923-standard-merge"].GetMapVariants(
            "nt51926-standard-merge-gen-flash", "0.6.0", "NT51926", ExperienceIds.StandardMerge, out issues));
        Assert.Empty(issues);
        FirmwareMetadataStructure header = Assert.Single(
            headerMap.MetadataSetBindings.SelectMany(static binding => binding.Value.Structures),
            static structure => structure.StructureId == "nt51926-normal-tp-flash-header");
        FirmwareRegionRelativeLocator locator = Assert.IsType<FirmwareRegionRelativeLocator>(header.Locator);
        long headerStart = checked(GetRegion(headerMap, locator.RegionId).Start + locator.Offset);
        // Use this declared unmapped span as synthetic ILM payload; it does not declare a code region.
        ByteRange ilm = GetRegion(map, "gap-prefix-100");
        SetHeaderField(reference, header, headerStart, "ilm-start-address-in-bin", ilm.Start);
        SetHeaderField(reference, header, headerStart, "fw-config-start-address-in-bin", config.Start);
        SetHeaderField(reference, header, headerStart, "ctrlram-start-address-in-bin", GetRegion(map, "normal-ctrlram").Start);
        SetHeaderField(reference, header, headerStart, "mp-ctrlram-start-address-in-bin", GetRegion(map, "mp-ctrlram").Start);
        SetHeaderField(reference, header, headerStart, "header-start-address-in-bin", headerStart);
        // Undeclared observation: the pinned legacy Combiner 1.13.0 (external-tools/legacy-combiner/1.13.0/manifest.json)
        // reads these size fields as length minus one. No profile declares this encoding.
        SetHeaderField(reference, header, headerStart, "ilm-size", ilm.Length - 1);
        SetHeaderField(reference, header, headerStart, "header-size", header.LengthBytes - 1);
        return reference;
    }

    private static ByteRange GetRegion(FirmwareImageMap map, string regionId)
    {
        return Assert.Single(map.Regions, region => region.RegionId == regionId).Range;
    }

    private static void SetHeaderField(
        byte[] reference, FirmwareMetadataStructure header, long headerStart, string fieldId, long value)
    {
        FirmwareMetadataField field = Assert.Single(header.Fields, candidate => candidate.FieldId == fieldId);
        Assert.Equal(sizeof(uint), field.WidthBytes);
        Assert.Equal(FirmwareMetadataByteOrder.LittleEndian, field.ByteOrder);
        BinaryPrimitives.WriteUInt32LittleEndian(
            reference.AsSpan(checked((int)(headerStart + field.Range.Start)), field.WidthBytes), checked((uint)value));
    }
}
