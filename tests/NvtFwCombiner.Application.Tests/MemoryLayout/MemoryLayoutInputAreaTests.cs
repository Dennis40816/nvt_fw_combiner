using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.TestSupport.CanonicalGoldenTestData;

namespace NvtFwCombiner.Application.Tests.MemoryLayout;

/// <summary>Exercises display geometry with captured inputs. Mixed cases make no output parity claim.</summary>
[Collection(nameof(MemoryLayoutProjectorSerialGroup))]
public sealed partial class MemoryLayoutInputAreaTests
{
    private static readonly CanonicalCapabilityCompilerAdapter Compiler = CreateCompiler();

    /// <summary>TP is the final source of the Standard TP window, written over the DP base copy.</summary>
    [Theory]
    [InlineData("NT51950", "51950-dp-256k", "nt51950-standard-merge-256k", 1)]
    [InlineData("NT51950", "51950-dp-256k", "nt51950-standard-merge-256k", 2)]
    [InlineData("NT51951", "51951-dp-512k", "nt51951-standard-merge-512k", 1)]
    [InlineData("NT51951", "51951-dp-512k", "nt51951-standard-merge-512k", 2)]
    public void StandardUsesInspectedTpAndSelectedLdcWindows(string ic, string caseId, string map, int count)
    {
        JsonElement standard = LoadDirectCase(ExperienceIds.StandardMerge, caseId);
        // The two-chip TP capture is the shared family geometry case. Neither Standard golden includes LDC.
        string tp = count == 1 ? PathOf(standard, "tp-input") : PathOf(LoadDirectCase(
            ExperienceIds.CtrlRamReplace, "nt51951-fw200-cascade2-auto-prj-599-20260731"), "tp-firmware-input");
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            ["dp-input"] = PathOf(standard, "dp-input"),
            ["tp-input"] = tp,
        };
        if (ic == "NT51951")
        {
            paths.Add("ldc-input", LdcPath());
        }
        MemoryLayoutSnapshot layout = Project(new(ic, ExperienceIds.StandardMerge, "selector-free", map), paths, count);
        MemoryLayoutSegment tpRange = Assert.Single(layout.AfterSegments, static segment => segment.Range.Contains(0xA000));
        Assert.Equal("tp-input", tpRange.ContentSource?.SourceSpaceId);
        Assert.Equal(["dp-input", "tp-input"], tpRange.ContributingOperations.Select(static step => step.SourceSpaceId));
        Assert.Empty(tpRange.ContributingOperations.SelectMany(static step => step.ExclusiveMergeSlots));

        // Independent endpoints from the Standard overlay and ldc-primary-1ic/2ic declarations.
        if (ic == "NT51950")
        {
            AssertAreas(layout,
                ("dp-input", MemoryArtifactKind.Dp, [0, 0xA000, 0x37000, 0x40000]),
                ("tp-input", MemoryArtifactKind.Tp, [0xA000, 0x37000]));
        }
        else
        {
            AssertAreas(layout,
                ("dp-input", MemoryArtifactKind.Dp, count == 1
                    ? [0, 0xA000, 0x37000, 0x41000, 0x42000, 0x43000, 0x5E000, 0x80000]
                    : [0, 0xA000, 0x37000, 0x41000, 0x5E000, 0x80000]),
                ("tp-input", MemoryArtifactKind.Tp, [0xA000, 0x37000]),
                ("ldc-input", MemoryArtifactKind.Ldc, count == 1
                    ? [0x41000, 0x42000, 0x43000, 0x5E000] : [0x41000, 0x5E000]));
        }
    }

    /// <summary>The narrowest covering window gets the display share, so a whole-file LDC keeps DP and TP visible.</summary>
    [Fact]
    public void Nt51951Standard256kKeepsDpAndTpUnderWholeFileLdc()
    {
        JsonElement standard = LoadDirectCase(ExperienceIds.StandardMerge, "51950-dp-256k");
        MemoryLayoutSnapshot layout = Project(new("NT51951", ExperienceIds.StandardMerge, "selector-free", "nt51951-standard-merge-256k"),
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["dp-input"] = PathOf(standard, "dp-input"),
                ["tp-input"] = PathOf(standard, "tp-input"),
                ["ldc-input"] = LdcPath(),
            });

        MemoryLayoutSegment shared = Assert.Single(layout.AfterSegments, static segment => segment.Range.Contains(0xA000));
        Assert.Null(shared.ContentSource);
        Assert.Equal(["dp-input", "tp-input", "ldc-input"], shared.ContributingOperations
            .SelectMany(static step => step.ExclusiveMergeSlots).Select(static slot => slot.SourceSpaceId));
        AssertAreas(layout,
            ("dp-input", MemoryArtifactKind.Dp, [0, 0xA000, 0x37000, 0x40000]),
            ("tp-input", MemoryArtifactKind.Tp, [0xA000, 0x37000]),
            ("ldc-input", MemoryArtifactKind.Ldc, [0x40000, 0x80000]));
    }

    /// <summary>The 1024k map keeps the declared LDC windows; DP keeps the rest of the larger output.</summary>
    [Fact]
    public void Nt51951Standard1024kKeepsSelectedLdcWindows()
    {
        JsonElement standard = LoadDirectCase(ExperienceIds.StandardMerge, "51951-dp-512k");
        MemoryLayoutSnapshot layout = Project(new("NT51951", ExperienceIds.StandardMerge, "selector-free", "nt51951-standard-merge-1024k"),
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["dp-input"] = PathOf(standard, "dp-input"),
                ["tp-input"] = PathOf(standard, "tp-input"),
                ["ldc-input"] = LdcPath(),
            }, dpLength: 0x100000);

        AssertAreas(layout,
            ("dp-input", MemoryArtifactKind.Dp, [0, 0xA000, 0x37000, 0x41000, 0x42000, 0x43000, 0x5E000, 0x100000]),
            ("tp-input", MemoryArtifactKind.Tp, [0xA000, 0x37000]),
            ("ldc-input", MemoryArtifactKind.Ldc, [0x41000, 0x42000, 0x43000, 0x5E000]));
    }

    /// <summary>Two slots sharing a physical TP file stay separate across relocation and processor writes.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AbKeepsBothTpSlotsAndOnlySelectedLdcWindows(bool withLdc)
    {
        string tp = PathOf(LoadDirectCase(ExperienceIds.StandardMerge, "51951-dp-512k"), "tp-input");
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            ["dp-ab-input"] = PathOf(LoadDirectCase(ExperienceIds.AbMerge, "nt51950-ab-osd-d03t02-20260924"), "dp-ab-input"),
            ["tp-a-input"] = tp,
            ["tp-b-input"] = tp,
        };
        if (withLdc)
        {
            paths.Add("ldc-input", LdcPath());
        }
        MemoryLayoutSnapshot layout = Project(new("NT51951", ExperienceIds.AbMerge, "selector-free", "nt51951-ab-merge-1024k"), paths);
        if (withLdc)
        {
            AssertAreas(layout,
                ("dp-ab-input", MemoryArtifactKind.DpAb, [0, 0xA000, 0x37000, 0x41000, 0x42000, 0x43000,
                    0x5E000, 0x8A000, 0xB7000, 0xC0000, 0xD8000, 0xDF000, 0xE1000, 0x100000]),
                ("tp-a-input", MemoryArtifactKind.TpA, [0xA000, 0x37000]),
                ("tp-b-input", MemoryArtifactKind.TpB, [0x8A000, 0xB7000]),
                ("ldc-input", MemoryArtifactKind.Ldc, [0x41000, 0x42000, 0x43000, 0x5E000, 0xC0000, 0xD8000, 0xDF000, 0xE1000]));
        }
        else
        {
            AssertAreas(layout,
                ("dp-ab-input", MemoryArtifactKind.DpAb, [0, 0xA000, 0x37000, 0x8A000, 0xB7000, 0x100000]),
                ("tp-a-input", MemoryArtifactKind.TpA, [0xA000, 0x37000]),
                ("tp-b-input", MemoryArtifactKind.TpB, [0x8A000, 0xB7000]));
        }
    }

    /// <summary>The three-chip TP view and DP suffix leave the physical unmapped interval unclaimed.</summary>
    [Fact]
    public void ThreeChipStandardKeepsUnmappedGap()
    {
        JsonElement reference = LoadDirectEvidenceCase(ExperienceIds.CtrlRamReplace, "nt51927-3chip-self-20260705");
        MemoryLayoutSnapshot layout = Project(new("NT51927", ExperienceIds.StandardMerge, "selector-free", "nt51927-standard-merge-256k"),
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["tp-input"] = PathOf(reference, "reference-base"),
                ["dp-input"] = PathOf(LoadDirectCase(ExperienceIds.StandardMerge, "nt51927-gen-flash"), "dp-input"),
            }, 3);
        AssertAreas(layout,
            ("tp-input", MemoryArtifactKind.Tp, [0, 0x35000]),
            ("dp-input", MemoryArtifactKind.Dp, [0x3C000, 0x40000]));
    }

    private static string PathOf(JsonElement golden, string id)
    {
        return ArtifactPath(Artifact(golden, id), golden.GetProperty("caseId").GetString()!);
    }

    private static string LdcPath()
    {
        return PathOf(LoadDirectCase(ExperienceIds.StandardMerge, "nt51928-gen-flash"), "ldc-input");
    }

    private static CanonicalCapabilityCompilerAdapter CreateCompiler()
    {
        (BuiltInFirmwareCatalogBindings Catalog, ICanonicalDynamicCompilationAdapter Compiler) source = BuiltInCapabilityTestSource.Create();
        var catalog = new CanonicalCapabilityCatalog(new CanonicalCapabilityCatalogSource(source.Catalog));
        CapabilityCatalogReloadResult loaded = catalog.Reload(TestContext.Current.CancellationToken);
        Assert.Empty(loaded.Issues.Select(static issue => issue.Code));
        return new(catalog, source.Compiler);
    }

    private static MemoryLayoutSnapshot Project(CapabilityRouteIdentity route, Dictionary<string, string> paths, int? count = null,
        int? dpLength = null)
    {
        FirmwareArtifactPayload[] artifacts = [.. paths.Select(pair =>
        {
            byte[] bytes = File.ReadAllBytes(pair.Value);
            // Only a single-bank LDC capture exists. Repeat it in memory to cover the AB backup windows.
            if (route.WorkflowId == ExperienceIds.AbMerge && pair.Key == "ldc-input")
            {
                bytes = [.. bytes, .. bytes];
            }
            // No 1024k DP capture exists. Erased flash extends the 512k capture to the larger map.
            if (dpLength.HasValue && pair.Key == "dp-input")
            {
                bytes = [.. bytes, .. Enumerable.Repeat((byte)0xFF, dpLength.Value - bytes.Length)];
            }
            return new FirmwareArtifactPayload(pair.Key, bytes);
        })];
        ResolvedCapability? capability;
        IReadOnlyList<CompositionIssue> issues;
        if (route.IcId == "NT51927")
        {
            _ = Compiler.TryCompilePublishedStandardMergeCapability(route.IcId, 0x40000, out _, out capability, out issues);
        }
        else
        {
            long capacity = artifacts.Single(static input => input.ArtifactId is "dp-input" or "dp-ab-input").LengthBytes;
            _ = Compiler.TryCompilePublishedDynamicCapability(route, capacity, artifacts, paths.Keys,
                out _, out capability, out issues);
        }
        Assert.Empty(issues.Select(static issue => issue.Code));
        Assert.NotNull(capability);
        CompiledComposition composition = capability.CompiledComposition;
        MetadataInspectionSnapshot inspection = FirmwareMetadataInspector.Inspect(new MetadataInspectionRequest(
            capability.MetadataPlan, 1, artifacts));
        if (count.HasValue)
        {
            Assert.True(FirmwareConfigGeneralParametersProjector.TryProject(inspection, out FirmwareConfigGeneralParametersFacts facts));
            Assert.Equal(count.Value, facts.ObservedIcCount);
        }
        AuthoringSlotState[] slots = [.. composition.V2Details.InputContract.Slots.Select(slot =>
            artifacts.FirstOrDefault(item => item.ArtifactId == slot.SlotId) is { } input
                ? new AuthoringSlotState(slot.SlotId, paths[slot.SlotId], new FileStamp(input.LengthBytes, input.Identity.Sha256),
                    AuthoringSlotLifecycle.Verified)
                : Slot(slot.SlotId, AuthoringSlotLifecycle.Empty))];
        var session = new ActiveSessionSnapshot(route.WorkflowId, capability.ResolutionToken, new AuthoringRevision(1),
            route.RouteId, capability.CapabilityFingerprint, true, route.IcId, route.IcCountVariant, route.MapVariant,
            [route.IcId], [route.IcCountVariant], slots, null, null, [], composition.CompilationFingerprint,
            capability, metadataInspection: inspection);
        return MemoryLayoutProjector.Project(capability, session, composition);
    }

    private static void AssertAreas(MemoryLayoutSnapshot layout, params (string Slot, MemoryArtifactKind Kind, long[] Bounds)[] expected)
    {
        Assert.Equal((MemoryLayoutFactStatus.KnownWithValues, MemoryLayoutFactUnavailableReason.None),
            (layout.InputAreas.Status, layout.InputAreas.UnavailableReason));
        Assert.Equal(expected.Select(static item => (item.Slot, item.Kind)),
            layout.InputAreas.Values.Select(static area => (area.SourceSlotId, area.ArtifactKind)));
        for (int index = 0; index < expected.Length; index++)
        {
            MemoryLayoutInputArea area = layout.InputAreas.Values[index];
            Assert.All(area.OutputRanges, range => Assert.Equal(layout.AddressSpaceId, range.AddressSpaceId));
            Assert.Equal(expected[index].Bounds, area.OutputRanges.SelectMany(static range => new[] { range.Range.Start, range.Range.EndExclusive }));
        }
    }
}
