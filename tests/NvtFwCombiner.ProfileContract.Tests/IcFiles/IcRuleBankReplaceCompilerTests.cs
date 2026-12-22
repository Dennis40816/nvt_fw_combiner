// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Buffers.Binary;
using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Exercises captured-reference AB Replace admission through the IC compiler.</summary>
public sealed partial class IcRuleBankReplaceCompilerTests
{
    /// <summary>Inspection cannot infer a native count from a single bank of a two-bank image.</summary>
    [Fact]
    public void BankInspectionReportsIncompleteReferenceViews()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        FirmwareArtifactPayload complete = Request(catalog, selection).Reference;
        FirmwareArtifactPayload singleBank = new(complete.ArtifactId, complete.Bytes[..0x40000]);

        IcFileError error = IcFileAssertions.Failure(
            IcRuleCompiler.InspectBankReplaceReference(catalog, selection, singleBank, out bool trusted),
            IcFileErrorCode.InvalidCompilation);

        Assert.False(trusted);
        Assert.Equal("AB native count requires two complete canonical bank views.", error.Subject);
    }

    /// <summary>Combining images for different chip counts identifies the bank with the conflicting count.</summary>
    [Fact]
    public void BankCompilationReportsTheConflictingNativeCount()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        byte[] bytes = request.Reference.Bytes.ToArray();
        bytes[0x40000 + 0x702B] = 2;
        FirmwareArtifactPayload reference = new(request.Reference.ArtifactId, bytes);

        IcFileError error = IcFileAssertions.Failure(
            IcRuleCompiler.Compile(catalog, selection, request with { Reference = reference }),
            IcFileErrorCode.InvalidCompilation);

        Assert.Equal("AB native IC count mismatch: bank=0x40000, read=2, expected=1.", error.Subject);
    }

    /// <summary>A bank request cannot silently discard a firmware-version edit.</summary>
    [Fact]
    public void BankFirmwareVersionEditFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        request = request with
        {
            BaseRequest = request.BaseRequest with
            {
                FirmwareVersionEdit = new V2RuntimeReferenceReplaceFirmwareVersionEdit(
                    new ByteRange(0x1F200, 2), new ByteRange(0x1F211, 1), 0x27, 0x04, "invalid-output", "mismatch-output"),
            },
        };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidCompilation);
        Assert.Equal("profile.v2.runtime-reference-replace.firmware-version-edit-invalid", error.Subject);
    }

    /// <summary>Both bank plans use independent captured slices and retain canonical seed/normalize/publish order.</summary>
    [Fact]
    public void BothBanksCompileFromCapturedReference()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);

        IcCompiledRulePlan result = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        Assert.Equal("ab-replace/output", result.Plan.OutputSpaceId);
        Assert.Equal(3, result.CapturedReferences.Length);
        Assert.Equal<string>(["a-bank", "b-bank"], result.BankValidations.Keys.Order(StringComparer.Ordinal));
        Assert.Equal<string>(["a-bank/seed", "b-bank/seed", "b-bank/normalize/bank-address-0",
            "b-bank/normalize/bank-address-1", "b-bank/normalize/bank-address-2"],
            result.Plan.OrderedOperations.Take(5).Select(static operation => operation.OperationId));
        Assert.Equal("b-bank/publish", result.Plan.OrderedOperations[^1].OperationId);
        Assert.Equal(new ByteRange(0x40000, 0x40000), result.Plan.OrderedOperations[^1].TargetRange);
    }

    /// <summary>Explicit manifest resolutions permit partial bank plans while preserving the unselected bank tail.</summary>
    [Theory]
    [InlineData("NT51950", 1, "nt51950-ab-merge-512k", 0x40000, 0x40000)]
    [InlineData("NT51950", 2, "nt51950-ab-merge-1024k", 0x80000, 0x40000)]
    [InlineData("NT51951", 1, "nt51951-ab-merge-1024k", 0x80000, 0x80000)]
    [InlineData("NT51951", 2, "nt51951-ab-merge-1024k", 0x80000, 0x80000)]
    public void PartialBanksPublishOnlyDeclaredLocalPrefix(string ic, int count, string map, long bankStart, long localLength)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, ic, $"ab-replace@{map}@{count}-ic", count);
        IcBankReplaceCompileRequest request = PartialRequest(catalog, selection, count);

        IcCompiledRulePlan result = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        Assert.Equal("ab-replace/b-finalize", result.Plan.OrderedOperations[^1].OperationId);
        CompositionOperation publish = Assert.Single(result.Plan.OrderedOperations,
            static operation => operation.OperationId == "b-bank/publish");
        Assert.Equal(new ByteRange(bankStart, localLength), publish.TargetRange);
        Assert.Equal(localLength, result.CapturedReferences[2].LengthBytes);
    }

    /// <summary>The compiler refuses a partial bank finalizer that lacks an explicitly resolved finalizer.</summary>
    [Fact]
    public void PartialBWithoutResolvedFinalizerFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, "NT51950", "ab-replace@nt51950-ab-merge-512k@1-ic");
        IcBankReplaceCompileRequest request = PartialRequest(catalog, selection, 1);
        request = request with { BaseRequest = request.BaseRequest with { Processors = [] } };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.MissingFact);

        Assert.Equal("resolved typed AB finalizer", error.Subject);
    }

    /// <summary>A one-byte native count mutation cannot be replaced by the supplied topology fact.</summary>
    [Fact]
    public void PartialCountByteMustMatchRequestedTopology()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, "NT51950", "ab-replace@nt51950-ab-merge-512k@1-ic");
        IcBankReplaceCompileRequest request = PartialRequest(catalog, selection, 1);
        byte[] bytes = request.Reference.Bytes.ToArray();
        bytes[0x76017] = 2;
        request = request with { Reference = new FirmwareArtifactPayload("reference-base", bytes) };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidCompilation);

        Assert.Contains("partial native count or marker mismatch", error.Subject ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>A reference one byte shorter or longer than the declaration is refused.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void ReferenceLengthOffByOneFailsClosed(int delta)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        request = request with { Reference = new FirmwareArtifactPayload("reference-base", new byte[0x80000 + delta]) };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);
    }

    /// <summary>A bank claiming the first byte outside the captured reference is refused.</summary>
    [Fact]
    public void BankOutsideReferenceByOneByteFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        IcRegion b = selection.Layout.Regions["b-bank"];
        selection = selection with
        {
            Layout = selection.Layout with
            {
                Regions = selection.Layout.Regions.SetItem(b.Id, b with { Range = new ByteRange(b.Range.Start, b.Range.Length + 1) }),
            },
        };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.RegionOutsideLayout);
    }

    /// <summary>A local initializer shortened by one byte cannot masquerade as the declared full prefix.</summary>
    [Fact]
    public void LocalPrefixLengthOffByOneFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(catalog, selection, "a-bank", request.Topology);
        IcRule rule = catalog.Rules[local.Binding.RuleId];
        catalog = catalog with
        {
            Rules = catalog.Rules.SetItem(rule.Id, rule with
            {
                Plans = rule.Plans.SetItem(local.Plan.Id, local.Plan with
                {
                    Initial = local.Plan.Initial with { Length = new IcExtent(0x3FFFF, null, null) },
                }),
            }),
        };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidCompilation);
    }

    /// <summary>Changing the single bank designator from b to a creates a typed duplicate failure.</summary>
    [Fact]
    public void DuplicateBankIdFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        request = request with { Banks = [request.Banks[0], request.Banks[1] with { BankInstanceId = "a-bank" }] };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.DuplicateId);
    }

    /// <summary>A one-character bank-id mutation never aliases a declared instance.</summary>
    [Fact]
    public void UnknownBankIdFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        request = request with { Banks = [request.Banks[0], request.Banks[1] with { BankInstanceId = "c-bank" }] };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.DanglingReference);
    }

    /// <summary>A two-byte write starting at the last local byte cannot cross into the next bank.</summary>
    [Fact]
    public void MappingCrossingBankByOneByteFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        IcBankReplaceRequest a = request.Banks[0];
        ExplicitMapping mapping = Mapping(0x3FFFF);
        request = request with { Banks = [a with { Mappings = [mapping] }, request.Banks[1]] };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);
    }

    /// <summary>Both missing and duplicate local links produce typed failures rather than a guessed parent.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NonUniqueLocalRuleFailsClosed(bool duplicate)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        IcBankProcessing a = selection.Layout.BankProcessing[0];
        ImmutableArray<IcBankProcessing> links = duplicate ? [a, a, selection.Layout.BankProcessing[1]] : [selection.Layout.BankProcessing[1]];
        selection = selection with { Layout = selection.Layout with { BankProcessing = links } };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.MissingFact);
    }

    /// <summary>A dangling local rule catalog entry produces a typed failure.</summary>
    [Fact]
    public void MissingLocalRuleCatalogEntryFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(catalog, selection, "a-bank", request.Topology);
        catalog = catalog with { Rules = catalog.Rules.Remove(local.Binding.RuleId) };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.MissingFact);
    }

    /// <summary>A one-byte change in the B address is refused even when A is the only selected bank.</summary>
    [Fact]
    public void AOnlyStillAdmitsBothBankHeaders()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        byte[] bytes = request.Reference.Bytes.ToArray();
        bytes[0x47164]++;
        selection = selection with { Facts = selection.Facts.SetItem("setting.banks", IcFactValue.String("a")) };
        request = request with { Reference = new FirmwareArtifactPayload("reference-base", bytes), Banks = [request.Banks[0]] };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidCompilation);

        Assert.Contains("AB address mismatch", error.Subject ?? string.Empty, StringComparison.Ordinal);
    }

    private static IcRuleSelection Selection(IcRuleCatalog catalog)
    {
        return IcRuleBankTestSupport.Select(catalog, "NT51929", "ab-replace@nt51929-ab-merge-512k@1-ic");
    }

    private static ExplicitMapping Mapping(long target)
    {
        return new ExplicitMapping("replace-nf", 1, ExplicitMappingOperationKind.ReplaceRange,
            "source", new ByteRange(0, 2), CompositionAddressSpaceIds.OutputImage,
            new ByteRange(target, 2), OverlapPolicy.Reject, 1, "Synthetic bank admission mapping.");
    }

    private static IcBankReplaceCompileRequest Request(IcRuleCatalog catalog, IcRuleSelection selection)
    {
        TopologySelection topology = new(1, "single", TopologySelectionSource.Requested, "ic-count");
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(catalog, selection, "a-bank", topology);
        byte[] bytes = new byte[0x80000];
        long diff = local.Layout.Regions["fw-config-backup"].Range.Start - 0x1000;
        SetBank(bytes, 0, local.Layout.Regions["fw-config-source"].Range.Start, diff);
        SetBank(bytes, 0x40000, local.Layout.Regions["fw-config-source"].Range.Start, diff);
        IcResolvedInput reference = new("reference-base", "reference-base", bytes.Length);
        IcResolvedInput source = new("source", "ctrlram-source", 2);
        ExplicitMapping mapping = Mapping(local.Layout.Regions["nf-ctrlram"].Range.Start);
        IcResolvedProcessor processor = IcRuleBankTestSupport.Processor();
        return new IcBankReplaceCompileRequest(new IcRuleCompileRequest([reference, source], [], []),
            new FirmwareArtifactPayload("reference-base", bytes), reference, topology,
            [new IcBankReplaceRequest("a-bank", [mapping], [source], processor),
             new IcBankReplaceRequest("b-bank", [mapping], [source], processor)]);
    }

    private static void SetBank(byte[] bytes, int bank, long source, long diff)
    {
        bytes[bank + 0x702B] = 1;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bank + 0x7038), checked((uint)source));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bank + 0x7164), checked((uint)(bank + 0x7200)));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bank + 0x7168), checked((uint)(bank + 0x8000)));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bank + 0x716C), checked((uint)(bank + diff)));
    }

    private static IcBankReplaceCompileRequest PartialRequest(IcRuleCatalog catalog, IcRuleSelection selection, int count)
    {
        TopologySelection topology = new(count, count == 1 ? "single" : "cascade", TopologySelectionSource.Requested, "ic-count");
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(catalog, selection, "a-bank", topology);
        byte[] bytes = new byte[checked((int)selection.Layout.Size.Length!.Value)];
        int delta = checked((int)selection.Layout.Banks[1].Start);
        SetPartialBank(bytes, 0, count);
        SetPartialBank(bytes, delta, count);
        IcResolvedInput reference = new("reference-base", "reference-base", bytes.Length);
        IcResolvedInput source = new("source", "ctrlram-source", 2);
        ExplicitMapping mapping = Mapping(local.Layout.Regions["normal-ctrlram"].Range.Start);
        IcResolvedProcessor processor = IcRuleBankTestSupport.Processor(PartialPlacement(catalog, local));
        string finalizer = selection.Layout.BankProcessing[1].Finalize
            ?? throw new InvalidDataException("No declared partial finalizer.");
        IcExternalInvocation declaration = (IcExternalInvocation)catalog.Invocations[finalizer];
        IcResolvedProcessor finalizerProcessor = IcRuleBankTestSupport.ManifestProcessor(declaration);
        return new IcBankReplaceCompileRequest(new IcRuleCompileRequest([reference, source], [],
            ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(finalizer, finalizerProcessor)),
            new FirmwareArtifactPayload("reference-base", bytes), reference, topology,
            [new IcBankReplaceRequest("a-bank", [mapping], [source], processor),
             new IcBankReplaceRequest("b-bank", [mapping], [source], processor)]);
    }

    private static void SetPartialBank(byte[] bytes, int bank, int count)
    {
        bytes[bank + 0x36017] = checked((byte)count);
        ReadOnlySpan<byte> marker = [0x00, 0x4E, 0x56, 0x54];
        marker.CopyTo(bytes.AsSpan(bank + 0x36FFC));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bank + 0xA038), 0x22200);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bank + 0xA100), checked((uint)(bank + 0xA200)));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bank + 0xA110), checked((uint)(bank + 0xB000)));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bank + 0xA120), checked((uint)(bank + 0x30000)));
    }
}
