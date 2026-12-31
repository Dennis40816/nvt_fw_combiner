// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Complete accepted-payload and publication contracts for the shared finishing step.</summary>
public sealed class FlashCodeFooterFinishingTests
{
    private static readonly DateTimeOffset Started = new(2026, 12, 6, 23, 59, 59, TimeSpan.FromHours(8));
    private static readonly VendorFooterDefinition Footer = new(0, "checksum32", "INX");

    /// <summary>Each retained flow preserves the complete off output and appends only the declared footer when enabled.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge, false)]
    [InlineData(ExperienceIds.AbMerge, false)]
    [InlineData(ExperienceIds.GeneralMerge, false)]
    [InlineData(ExperienceIds.CtrlRamReplace, true)]
    public async Task EveryFlowFinishesOnlyItsAcceptedPayload(string workflow, bool replace)
    {
        (CompositionRunRequest request, Dictionary<string, byte[]> inputs, byte[] expected) = Create(workflow, replace);
        RecordingWriter offWriter = new();
        CompositionRunResult off = Assert.IsType<CompositionRunResult>(await Service(inputs, offWriter).PreviewOrBuildAsync(request, true, TestContext.Current.CancellationToken));
        RecordingWriter onWriter = new();
        CompositionRunResult on = Assert.IsType<CompositionRunResult>(await Service(inputs, onWriter).PreviewOrBuildAsync(Create(workflow, replace, footer: Footer).Request, true, TestContext.Current.CancellationToken));

        Assert.True(off.Succeeded);
        Assert.True(on.Succeeded);
        Assert.Equal(expected, off.OutputBytes.ToArray());
        Assert.Equal(expected, offWriter.Bytes);
        // Independent checksum32 values: sum(1..8)=36; replacement changes 3,4 to 9,8 (sum=46).
        byte[] tail = Convert.FromHexString(replace ? "2026120623595900D2FFFFFF00000000" : "2026120623595900DCFFFFFF00000000");
        Assert.Equal<byte>([.. expected, .. tail], on.OutputBytes.ToArray());
        Assert.Equal(on.OutputBytes.ToArray(), onWriter.Bytes);
        Assert.Equal(CanonicalSha256.Compute(onWriter.Bytes), on.Report.Output.Sha256);
        Assert.Equal("customer_INX.bin", onWriter.PreflightName);
        Assert.Equal("customer_INX.bin", on.Report.Output.FileName);
        Assert.Equal("customer.bin", off.Report.Output.FileName);
        Assert.DoesNotContain(request.CompiledComposition.Plan.OrderedOperations, static operation => operation.Kind == CompositionOperationKind.AppendVendorFooter);
        Assert.Equal(new ByteRange(expected.Length, 16), on.Report.Mutations[^1].TargetRange);
        Assert.Equal(inputs["source"], replace ? [1, 2, 3, 4, 5, 6, 7, 8] : expected);
        if (replace)
        {
            Assert.Equal(inputs["source"][..2], on.OutputBytes[..2].ToArray());
            Assert.Equal(inputs["source"][4..], on.OutputBytes.Slice(4, 4).ToArray());
            Assert.All(on.Report.OutputDifferences, static difference => Assert.True(difference.IsAccepted));
            Assert.Equal(expected, on.InspectionSnapshot!.OutputBytes.ToArray());
            Assert.Equal(on.Report.Output.Sha256, on.InspectionSnapshot.OutputSha256);
        }
    }

    /// <summary>AB main and loose A output each cover their entire own payload and share the captured timestamp.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AbMainAndAHaveIndependentFootersAndReceipts(bool enabled)
    {
        (CompositionRunRequest request, Dictionary<string, byte[]> inputs, byte[] expected) = Create(ExperienceIds.AbMerge, false, additional: true,
            footer: enabled ? Footer : null);
        RecordingWriter primary = new();
        RecordingDelivery additional = new();
        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await Service(inputs, primary, additional).PreviewOrBuildAsync(request, true, TestContext.Current.CancellationToken));
        Assert.True(result.Succeeded);
        byte[] mainTail = enabled ? Convert.FromHexString("2026120623595900DCFFFFFF00000000") : [];
        byte[] aTail = enabled ? Convert.FromHexString("2026120623595900F6FFFFFF00000000") : [];
        Assert.Equal<byte>([.. expected, .. mainTail], primary.Bytes);
        Assert.Equal<byte>([.. expected[..4], .. aTail], additional.Bytes);
        Assert.Equal(enabled ? "a_INX.bin" : "a.bin", additional.PreflightName);
        Assert.Equal(CanonicalSha256.Compute(additional.Bytes), Assert.Single(result.Report.DeliveryArtifacts!).Sha256);
        Assert.Equal(new ByteRange(0, 4), Assert.Single(result.Report.DeliveryArtifacts!).SourceRange);
        if (enabled) { Assert.Equal(primary.Bytes.AsSpan(8, 7).ToArray(), additional.Bytes.AsSpan(4, 7).ToArray()); }
    }

    /// <summary>Bundle previews and custom names are marked together; the mandatory TPFW keeps its own role.</summary>
    [Fact]
    public void PreparationMarksPrimaryAndAWithoutMarkingTpFirmware()
    {
        OutputNamingSummary summary = Naming("automatic.bin");
        CompositionOutputPreparation preparation = new(new CompositionOutputNamePreview("automatic.bin", summary, []),
            [new CompositionAdditionalDeliveryPlan("ab", CompiledAdditionalDelivery.AbAFlashCodeKind, new ByteRange(0, 4), "a.bin")])
        { RequiredOutputs = [PreparedOutput.TpFirmware("tp.bin")] };
        CompositionOutputPreparation marked = preparation.WithVendorFooter(Footer);
        Assert.Equal("automatic_INX.bin", marked.OutputName.FileName);
        Assert.Equal("automatic_INX.bin", marked.OutputName.OutputNaming?.AutomaticFileName);
        Assert.Equal("a_INX.bin", Assert.Single(marked.AdditionalDeliveries).FileName);
        Assert.Equal("tp.bin", marked.TpFirmwareFileName);
        Assert.Equal("customer_INX.bin", Assert.Single(marked.AdditionalDeliveries).WithFileName("customer.bin").WithVendorFooter(Footer).FileName);
        Assert.Equal("automatic.bin", preparation.OutputName.FileName);
    }

    private static CompositionRunService Service(Dictionary<string, byte[]> inputs, RecordingWriter primary, RecordingDelivery? additional = null)
    {
        return new(new FakeArtifactReader(inputs), new FakeClock([Started.ToUniversalTime(), Started.AddSeconds(2).ToUniversalTime()],
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Taipei")), primary, null, additional);
    }

    private static (CompositionRunRequest Request, Dictionary<string, byte[]> Inputs, byte[] Expected) Create(
        string workflow, bool replace, bool additional = false, VendorFooterDefinition? footer = null)
    {
        const string output = CompositionAddressSpaceIds.OutputImage;
        Dictionary<string, byte[]> inputs = new() { ["source"] = [1, 2, 3, 4, 5, 6, 7, 8] };
        List<AddressSpace> spaces = [new("source", 8, AddressSpaceMutability.Immutable), new(output, 8, AddressSpaceMutability.Mutable)];
        List<CompositionOperation> operations = [];
        if (replace)
        {
            inputs.Add("replacement", [9, 8]);
            spaces.Add(new("replacement", 2, AddressSpaceMutability.Immutable));
            operations.Add(CompositionOperation.CopyRange("replace", 1, "replacement", new ByteRange(0, 2), output,
                new ByteRange(2, 2), OverlapPolicy.Reject, "Replace the declared region."));
        }
        else
        {
            operations.Add(CompositionOperation.CopyRange("copy", 1, "source", new ByteRange(0, 8), output,
                new ByteRange(0, 8), OverlapPolicy.Reject, "Copy the complete payload."));
        }
        CompositionPlan plan = new(replace ? ImageInitialization.Reference(output, "source", 8) : ImageInitialization.Blank(output, 8, 0xFF), spaces, operations);
        CompiledComposition composition = CompiledCompositionTestFactory.Create(plan,
            new("footer-test", "1.0.0", "NT51929", workflow, workflow, replace ? CompositionKind.Replace : CompositionKind.Merge),
            "customer.bin", allowOutputOverride: true, nonReferenceArtifactClass: CompiledInputArtifactClass.Auxiliary);
        if (additional)
        {
            V2CompiledCompositionDetails original = composition.V2Details;
            composition = CompiledComposition.CreateV2RuntimeExecutable(plan, new V2CompiledCompositionDetails(original.ProfileId, original.ProfileVersion,
                original.ExperienceId, original.CompositionKind, original.Provenance, original.InputContract, original.RegionAccessContract,
                original.OutputNamingRequirement, original.IcNumberInputMode,
                [new CompiledAdditionalDelivery(CompiledAdditionalDelivery.AbAFlashCodeKind, new ByteRange(0, 4), "{name}.bin", ["name"])]));
        }
        CompositionRunRequest request = new("footer-test", composition, inputs.Select(pair => new InputArtifactBinding(
            pair.Key, pair.Key, pair.Key, pair.Key + ".bin", replace && pair.Key == "source" ? CompiledInputArtifactClass.ReferenceImage
                : workflow == ExperienceIds.CtrlRamReplace ? CompiledInputArtifactClass.CtrlRamReplacement
                : CompiledInputArtifactClass.Auxiliary)), "customer.bin")
        { VendorFooter = footer };
        if (additional) { request.PreparedOutputName = new("customer.bin", Naming("customer.bin"), []); }
        return (request, inputs, replace ? [1, 2, 9, 8, 5, 6, 7, 8] : [1, 2, 3, 4, 5, 6, 7, 8]);
    }

    private static OutputNamingSummary Naming(string name)
    {
        return new("synthetic", name, name, name, false, "run-date-local", Started,
            [new OutputNamingTokenSummary("name", "a", true, null, null, "accepted-test-token")]);
    }

    private sealed class RecordingWriter : ICompositionOutputWriter, ICompositionOutputCommitPreflight
    {
        internal byte[] Bytes { get; private set; } = [];
        internal string? PreflightName { get; private set; }
        public CompositionRefusal? EnsureCanCommit(string fileName, OutputNamingSummary? naming)
        {
            PreflightName = fileName;
            return null;
        }
        public ValueTask<(CompositionOutputCommitReceipt? Receipt, CompositionRefusal? Refusal)> CommitAsync(string fileName, ReadOnlyMemory<byte> outputBytes, CancellationToken cancellationToken)
        {
            Bytes = outputBytes.ToArray();
            return ValueTask.FromResult<(CompositionOutputCommitReceipt?, CompositionRefusal?)>((CompositionOutputCommitReceipt.CreateLoose(fileName, fileName, Bytes), null));
        }
    }

    private sealed class RecordingDelivery : ICompositionDeliveryWriter
    {
        public string DeliveryKind => CompiledAdditionalDelivery.AbAFlashCodeKind;
        internal byte[] Bytes { get; private set; } = [];
        internal string? PreflightName { get; private set; }
        public string EnsureCanCommit(string primaryOutputFileName, string suggestedDeliveryFileName)
        {
            PreflightName = suggestedDeliveryFileName;
            return suggestedDeliveryFileName;
        }
        public ValueTask<string> CommitAsync(string fileName, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
        {
            Bytes = bytes.ToArray();
            return ValueTask.FromResult(fileName);
        }
    }
}
