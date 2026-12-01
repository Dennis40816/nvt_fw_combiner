// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares the admitted immutable capture and the independent expected declarations.</summary>
public sealed class IcBuiltInFirmwareToolsFixture
{
    internal IcBuiltInFirmwareSource Ic { get; } = new(BuiltInIcTreeSource.Instance);
    internal IBuiltInFirmwareSource V2 { get; } = new V2BuiltInFirmwareSource();
    internal IcRuleCatalog Catalog { get; } = Assert.IsType<IcFileResult<IcRuleCatalog>.Success>(
        IcFileTreeLoader.Load(BuiltInIcTreeSource.Instance.Capture().Capture!.Sources)).Value;
}

/// <summary>Counts whole product equality and explicit per-item refusal; no partial value counts as equal.</summary>
public sealed class IcBuiltInFirmwareToolsTests(IcBuiltInFirmwareToolsFixture fixture)
    : IClassFixture<IcBuiltInFirmwareToolsFixture>
{
    /// <summary>Both Application invocation products retain every command argument and identity field.</summary>
    [Fact]
    public void EveryInvocationEqualsTheWholeV2Product()
    {
        (int equal, int refused) = CompareAll(ExternalCombinerInvocationCatalog.All,
            expected => fixture.Ic.ReadExternalInvocation(expected.ProcessorId), "ExternalInvocation");

        Assert.Equal((2, 0), (equal, refused));
        Assert.Equal(ExternalCombinerInvocationCatalog.All.Select(static item => item.ProcessorId).Order(StringComparer.Ordinal),
            fixture.Catalog.Invocations.Values.OfType<IcExternalInvocation>()
                .Where(static item => item.Commands.Any(static command => command.Parameters.Family == "input-output-file"))
                .Select(static item => item.InvocationId).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
    }

    /// <summary>All thirteen postbuild profiles reuse the compatibility owner and retain its complete values.</summary>
    [Fact]
    public void EveryPostbuildProfileEqualsTheWholeV2Product()
    {
        (int equal, int refused) = CompareAll(BuiltInPostbuildProfileCatalog.All,
            expected => fixture.Ic.ReadPostbuildProfile(expected.ProcessorId), "Postbuild");

        Assert.Equal((13, 0), (equal, refused));
    }

    /// <summary>All twelve V2 map slots, including both NT51925 intervals, are assessed as complete products.</summary>
    [Fact]
    public void EveryTpMapEqualsTheWholeV2Product()
    {
        TpFlashMapProfile[] maps = ExpectedMaps();
        (int equal, int refused) = CompareAll(maps, expected => fixture.Ic.ReadTpFlashMap(
            expected.IcId, expected.EffectiveCommonFwVersion.ToString()), "TpFlashMap");

        Assert.Equal((12, 0), (equal, refused));
    }

    /// <summary>All twenty-nine branch routes require a real report/context/source envelope.</summary>
    [Fact]
    public void EveryCtrlRamRouteHasAnItemSpecificRefusal()
    {
        (int equal, int refused) = CompareAll(CtrlRamV2RouteRegistry.All,
            expected => fixture.Ic.ReadCtrlRamRoute(expected.Key), "CtrlRamRoute");

        Assert.Equal((0, 29), (equal, refused));
        Assert.All(CtrlRamV2RouteRegistry.All, expected => AssertMissing(fixture.Ic.ReadCtrlRamRoute(expected.Key),
            $"CtrlRamRoute[{expected.Key.IcId}/{expected.Key.PostbuildProcessorId}/{expected.Key.Branch}]."));
    }

    /// <summary>Region consumers preserve every region from the admitted compatibility map.</summary>
    [Fact]
    public void EveryRegionQueryEqualsTheWholeV2Product()
    {
        IcBuiltInFirmwareSource source = fixture.Ic;
        Assert.All(ExpectedMaps(), map =>
        {
            string version = map.EffectiveCommonFwVersion.ToString();
            IReadOnlyList<TpFlashMapRegion> actual = source.ReadTpFlashRegions(map.IcId, version, null, null).Require();
            Assert.Null(IcContractStructuralComparer.FirstDifference(
                BuiltInTpFlashMapCatalog.GetRegionsOf(map, null, null), actual, "Ic.Regions"));
            Assert.Null(IcContractStructuralComparer.FirstDifference(
                BuiltInTpFlashMapCatalog.GetRegionsOf(map, null, null),
                fixture.V2.ReadTpFlashRegions(map.IcId, version, null, null).Require(), "V2.Regions"));
        });
    }

    /// <summary>Each declared plan preserves the complete adjusted region product through both adapters.</summary>
    [Fact]
    public void EveryPlanRegionQueryEqualsTheWholeV2Product()
    {
        IcBuiltInFirmwareSource source = fixture.Ic;
        Assert.All(BuiltInPostbuildProfileCatalog.All, profile => Assert.All(profile.PlanSelectors, selector =>
        {
            string version = profile.EffectiveCommonFwVersion.ToString();
            LegacyCombinerPostbuildCommandPlan plan = profile.ResolvePlan(selector);
            TpFlashMapProfile map = fixture.V2.ReadTpFlashMap(profile.IcId, version).Require();
            IReadOnlyList<TpFlashMapRegion> actual = source.ReadTpFlashRegionsForPlan(profile.IcId, version, plan).Require();
            Assert.Null(IcContractStructuralComparer.FirstDifference(
                BuiltInTpFlashMapCatalog.GetRegionsForPlan(map, plan, null), actual, "Ic.PlanRegions"));
            Assert.Null(IcContractStructuralComparer.FirstDifference(
                BuiltInTpFlashMapCatalog.GetRegionsForPlan(map, plan, null),
                fixture.V2.ReadTpFlashRegionsForPlan(profile.IcId, version, plan).Require(), "V2.PlanRegions"));
        }));
    }

    /// <summary>The About observation is a genuine IC source; equality with old custody is intentionally impossible.</summary>
    [Fact]
    public void AdmissionUsesTheEmbeddedIcSourceAndToken()
    {
        BuiltInProfileAdmission? admission = fixture.Ic.ReadAdmissionStatus().Require().Current;

        Assert.Equal(new BuiltInProfileAdmission(BuiltInProfileAdmissionSource.EmbeddedIc), admission);
        Assert.Equal("embedded-ic", admission!.SourceToken);
        Assert.Null(admission.RejectionCode);
    }

    /// <summary>A miss in the closed IC declarations cannot select the host catalog's invocation.</summary>
    [Fact]
    public void UnknownInvocationHasAnExactTypedRefusal()
    {
        Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.MissingFact,
            "ExternalInvocation[unknown].Declaration"), AssertMissing(fixture.Ic.ReadExternalInvocation("unknown"), "ExternalInvocation[unknown]"));
    }

    /// <summary>Block-based postbuild commands cannot impersonate a manifest input/output invocation.</summary>
    [Fact]
    public void PostbuildCommandsRefuseTheManifestProduct()
    {
        string processorId = BuiltInPostbuildProfileCatalog.All[0].ProcessorId;

        Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.MissingFact,
            $"ExternalInvocation[{processorId}].InputOutputCommand"),
            AssertMissing(fixture.Ic.ReadExternalInvocation(processorId), $"ExternalInvocation[{processorId}]"));
    }

    /// <summary>Declared NT51925 pending-map versions retain the compatibility owner's exact selected map.</summary>
    [Theory]
    [InlineData("1.9.9")]
    [InlineData("2.0.0")]
    [InlineData("255.255.255")]
    public void DeclaredPendingMapEqualsTheWholeV2Product(string version)
    {
        TpFlashMapProfile expected = fixture.V2.ReadTpFlashMap("NT51925", version).Require();
        TpFlashMapProfile actual = fixture.Ic.ReadTpFlashMap("NT51925", version).Require();

        Assert.Null(IcContractStructuralComparer.FirstDifference(expected, actual, "PendingMap"));
    }

    private static TpFlashMapProfile[] ExpectedMaps()
    {
        // Enumerate the whole independent V2 inventory, then request its normal
        // admitted products. Do not sample only versions found in another catalog.
        using Stream stream = File.OpenRead(RepositoryPaths.FromRepositoryRoot(
            "profiles", "built-in", "ctrlram-postbuild-v2", "flash-map.json"));
        using JsonDocument document = JsonDocument.Parse(stream);
        return [.. document.RootElement.GetProperty("profiles").EnumerateArray().Select(item =>
        {
            string icId = item.GetProperty("icId").GetString()!;
            string version = item.TryGetProperty("effectiveCommonFwVersion", out JsonElement declared)
                ? declared.GetString()!
                : LegacyCombinerCommonFwVersion.MinimumSupported.ToString();
            Assert.True(BuiltInTpFlashMapCatalog.TrySelect(icId, version, out TpFlashMapProfile? map, out _));
            return map!;
        })];
    }

    private static (int Equal, int Refused) CompareAll<T>(IEnumerable<T> expected,
        Func<T, BuiltInFirmwareSourceResult<T>> project, string path)
    {
        int equal = 0;
        int refused = 0;
        foreach (T item in expected)
        {
            BuiltInFirmwareSourceResult<T> result = project(item);
            if (result is BuiltInFirmwareSourceResult<T>.Available available)
            {
                Assert.Null(IcContractStructuralComparer.FirstDifference(item, available.Value, path));
                equal++;
            }
            else
            {
                _ = AssertMissing(result, path + "[");
                refused++;
            }
        }
        return (equal, refused);
    }

    private static BuiltInFirmwareSourceRefusal AssertMissing<T>(BuiltInFirmwareSourceResult<T> result, string factPrefix)
    {
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<T>.Refused>(result).Refusal;
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.StartsWith(factPrefix, refusal.Fact, StringComparison.Ordinal);
        Assert.Null(refusal.IcError);
        Assert.Null(refusal.CaptureRefusal);
        Assert.Empty(refusal.CompilationIssues);
        _ = Assert.Throws<InvalidDataException>(() => result.Require());
        return refusal;
    }
}
