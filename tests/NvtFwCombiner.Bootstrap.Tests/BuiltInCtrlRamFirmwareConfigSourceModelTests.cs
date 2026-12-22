using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Bootstrap.Tests.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Cross-checks built-in IC CtrlRAM profiles against their declared FWConfig source.</summary>
public sealed class BuiltInCtrlRamFirmwareConfigSourceModelTests
{
    private static readonly IReadOnlyDictionary<string, string> ExpectedCtrlRamMapTopologies =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["nt51923-ctrlram-fw141-single-tp-work-240k"] = "single",
            ["nt51923-ctrlram-fw141-single-full-flash"] = "single",
            ["nt51923-ctrlram-fw141-cascade3-tp-work-240k"] = "cascade:2-*",
            ["nt51923-ctrlram-fw141-cascade3-full-flash"] = "cascade:2-*",
            ["nt51925-ctrlram-fw141-single-tp-work-192k"] = "single",
            ["nt51925-ctrlram-fw141-single-full-flash-256k"] = "single",
            ["nt51925-ctrlram-fw141-cascade-tp-work-192k"] = "cascade:2-3",
            ["nt51925-ctrlram-fw141-cascade-full-flash-256k"] = "cascade:2-3",
            ["nt51925-ctrlram-fw200-single-tp-work-192k"] = "single",
            ["nt51925-ctrlram-fw200-single-full-flash-256k"] = "single",
            ["nt51925-ctrlram-fw200-cascade-tp-work-192k"] = "cascade:2-3",
            ["nt51925-ctrlram-fw200-cascade-full-flash-256k"] = "cascade:2-3",
            ["nt51926-ctrlram-fw141-tp-work-240k"] = "none",
            ["nt51926-ctrlram-fw141-full-flash-256k"] = "none",
            ["nt51926-ctrlram-fw200-tp-work-240k"] = "none",
            ["nt51926-ctrlram-fw200-full-flash-256k"] = "none",
            ["nt51927-ctrlram-fw132-twochip-tp-work-212k"] = "exact-count:2",
            ["nt51927-ctrlram-fw132-twochip-full-flash"] = "exact-count:2",
            ["nt51927-ctrlram-fw140-threechip-tp-work-212k"] = "exact-count:3",
            ["nt51927-ctrlram-fw140-threechip-full-flash"] = "exact-count:3",
            ["nt51927-ctrlram-fw141-single-tp-work-212k"] = "single",
            ["nt51927-ctrlram-fw141-single-full-flash"] = "single",
            ["nt51928-ctrlram-fw141-single-tp-work-212k"] = "single",
            ["nt51928-ctrlram-fw141-single-full-flash"] = "single",
            ["nt51928-ctrlram-fw132-twochip-tp-work-212k"] = "exact-count:2",
            ["nt51928-ctrlram-fw132-twochip-full-flash"] = "exact-count:2",
            ["nt51928-ctrlram-fw140-threechip-tp-work-212k"] = "exact-count:3",
            ["nt51928-ctrlram-fw140-threechip-full-flash"] = "exact-count:3",
            ["nt51929-ctrlram-fw200-single-full-flash"] = "single",
            ["nt51929-ctrlram-fw1x-cascade-full-flash"] = "cascade:2-8",
            ["nt51932-ctrlram-fw1x-single-full-flash"] = "single",
            ["nt51932-ctrlram-fw200-cascade-full-flash"] = "cascade:2-8",
            ["nt51950-ctrlram-fw200-single-tp-work"] = "single",
            ["nt51950-ctrlram-fw200-single-full-flash"] = "single",
            ["nt51950-ctrlram-fw1x-cascade-tp-work"] = "exact-count:2",
            ["nt51950-ctrlram-fw1x-cascade-full-flash"] = "exact-count:2",
            ["nt51951-ctrlram-fw200-single-tp-work"] = "single",
            ["nt51951-ctrlram-fw200-single-full-flash"] = "single",
            ["nt51951-ctrlram-fw1x-cascade-tp-work"] = "exact-count:2",
            ["nt51951-ctrlram-fw1x-cascade-full-flash"] = "exact-count:2",
        };

    /// <summary>Production CtrlRAM map admission uses requested topology, never golden fixture metadata.</summary>
    [Fact]
    public void CtrlRamProductionMapsDoNotUseGoldenMetadataAdmission()
    {
        Dictionary<string, string> actualTopologies = new(StringComparer.Ordinal);
        foreach (FirmwareImageMap map in ReadCtrlRamMaps())
        {
            Assert.Empty(map.Applicability.MetadataPredicates);
            Assert.True(actualTopologies.TryAdd(map.MapId, FormatTopology(map.Applicability.TopologyRequirement)),
                $"Duplicate CtrlRAM map id '{map.MapId}'.");
        }
        Assert.Equal(ExpectedCtrlRamMapTopologies, actualTopologies);
    }

    /// <summary>Existing CtrlRAM profiles stay Supported; the four NT51925 executable candidates retain their blockers.</summary>
    [Fact]
    public void ExistingCtrlRamProfilesStaySupportedAndNt51925RemainsExecutableCandidate()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcPublishedProfile[] profiles = [.. catalog.PublishedRoutes.Where(static route => route.Traits.IsCtrlRam)
            .SelectMany(static route => route.Profiles)
            .Where(static profile => profile.ProfileId.Contains("-ctrlram-replace-", StringComparison.Ordinal))
            .DistinctBy(static profile => profile.ProfileId)];
        foreach (IcPublishedProfile profile in profiles)
        {
            if (profile.ProfileId is "nt51925-ctrlram-replace-fw141-runtime-single" or
                "nt51925-ctrlram-replace-fw141-runtime-cascade" or
                "nt51925-ctrlram-replace-fw200-runtime-single" or
                "nt51925-ctrlram-replace-fw200-runtime-cascade")
            {
                Assert.Equal("executable-candidate", profile.Promotion.Stage);
                Assert.Equal(["golden", "human-review", "map"],
                    profile.Promotion.Blockers.Select(static blocker => blocker.Kind).Order(StringComparer.Ordinal));
            }
            else
            {
                Assert.Equal("supported", profile.Promotion.Stage);
                Assert.Empty(profile.Promotion.Blockers);
            }
        }
        (IcRule rule, IcViewContract contract)[] contracts = ReadCtrlRamContracts(catalog);
        Assert.Equal(29, contracts.Length);
        Assert.Equal(["nt51926-ctrlram-replace-fw141-cascade"], contracts.Select(static item => item.contract.Id)
            .Except(profiles.Select(static profile => profile.ProfileId), StringComparer.Ordinal));
        Assert.Equal(["nt51929-ctrlram-replace-fw1x-cascade"], profiles.Select(static profile => profile.ProfileId)
            .Except(contracts.Select(static item => item.contract.Id), StringComparer.Ordinal));
        IcRuleBinding[] shared = [.. catalog.Ics["ic/nt51929.yaml"].Bindings.Values.Where(static binding =>
            binding.Id.StartsWith("nt51929-ctrlram-replace-fw1x-cascade@", StringComparison.Ordinal))];
        Assert.NotEmpty(shared);
        Assert.All(shared, binding => Assert.Equal("nt51919-ctrlram-replace-fw1x-cascade",
            binding.ContractId ?? catalog.Rules[binding.RuleId].DefaultContractId));

    }

    /// <summary>Every CtrlRAM profile requires one TP firmware-config region at the cataloged Primary start.</summary>
    [Fact]
    public void EveryCtrlRamProfileRequiresItsCatalogedFirmwareConfigSource()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        FirmwareImageMap[] maps = ReadCtrlRamMaps();
        HashSet<string> coveredIcIds = new(StringComparer.Ordinal);
        (IcRule rule, IcViewContract contract)[] contracts = ReadCtrlRamContracts(catalog);
        foreach ((IcRule rule, IcViewContract contract) in contracts)
        {
            Assert.Contains(contract.Inputs, static input => input.SlotId == CompositionAddressSpaceIds.ReferenceBase &&
                input.Required && input.ArtifactClass == CompiledInputArtifactClass.ReferenceImage);
            foreach (string icId in rule.IcRefs)
            {
                Assert.True(BuiltInTpFlashMapCatalog.TrySelect(icId, "1.0.0", out TpFlashMapProfile? flashMap, out _),
                    $"{icId} has no TP flash-map profile.");
                FirmwareImageMap[] memberMaps = [.. maps.Where(map => map.Applicability.MemberIds.Contains(icId, StringComparer.Ordinal))];
                Assert.NotEmpty(memberMaps);
                foreach (FirmwareImageMap map in memberMaps)
                {
                    FirmwareRegion source = Assert.Single(map.Regions, static region => region.RegionId == "fw-config-source");
                    Assert.Equal(flashMap!.FirmwareConfigPrimaryStart, source.Range.Start);
                    Assert.True(source.Range.Length >= FirmwareConfigLayout.RequiredLength,
                        $"{contract.Id}/{map.MapId} does not cover the complete FWConfig read contract.");
                    Assert.Equal(FirmwareRegionOwner.Tp, source.Owner);
                    Assert.Equal(FirmwareRegionKind.FirmwareConfig, source.Kind);
                    Assert.Equal(FirmwareWriteConstraint.Forbidden, source.WriteConstraint);
                }
                _ = coveredIcIds.Add(icId);
            }
        }
        Assert.Equal(29, contracts.Length);
        Assert.Equal(
            ["NT51917", "NT51919", "NT51923", "NT51925", "NT51926", "NT51927", "NT51928",
             "NT51929", "NT51932", "NT51950", "NT51951"],
            [.. coveredIcIds.Order(StringComparer.Ordinal)]);
    }

    private static (IcRule rule, IcViewContract contract)[] ReadCtrlRamContracts(IcRuleCatalog catalog)
    {
        return [.. catalog.Rules.Values.SelectMany(rule => rule.Contracts.Values.Select(contract => (rule, contract)))
            .Where(static item => item.contract.Id.Contains("-ctrlram-replace-", StringComparison.Ordinal))
            .DistinctBy(static item => item.contract.Id)];
    }

    private static FirmwareImageMap[] ReadCtrlRamMaps()
    {
        IcBuiltInFirmwareSource source = Assert.IsType<IcBuiltInFirmwareSource>(CompositionHostServices.CreateBuiltInFirmwareSource());
        return [.. source.ReadMetadataFamilies().Require().SelectMany(static item => item.Family.ImageMaps)
            .Where(static map => map.Applicability.ModeIds.Contains(ExperienceIds.CtrlRamReplace, StringComparer.Ordinal))];
    }

    private static string FormatTopology(TopologyRequirement topology)
    {
        return topology.Kind switch
        {
            TopologyRequirementKind.None => "none",
            TopologyRequirementKind.SingleChip => "single",
            TopologyRequirementKind.Cascade => $"cascade:{topology.MinimumChipCount}-{(topology.MaximumChipCount is { } maximum ? maximum.ToString(System.Globalization.CultureInfo.InvariantCulture) : "*")}",
            TopologyRequirementKind.ExactCount => $"exact-count:{topology.ExactChipCount}",
            _ => topology.CanonicalId,
        };
    }
}
