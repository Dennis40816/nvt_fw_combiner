// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Runs each format policy through the existing resolver, terminal admission and configuration catalog.</summary>
public sealed class IcMetadataConsumerFormatTests(IcMetadataComparisonFixture fixture) : IClassFixture<IcMetadataComparisonFixture>
{
    private const byte CommonRaw = 0x84;

    /// <summary>All fourteen layouts with the NT51950/NT51951 policy retain a separate comparison.</summary>
    public static TheoryData<string, string> PolicyCases()
    {
        TheoryData<string, string> rows = [];
        foreach ((string file, string layout, _, _, int pins) in IcMetadataComparisonInventory.Rows()
                     .Where(static row => row.Pins is 10 or 13 or 14))
        {
            rows.Add(file, layout);
        }

        return rows;
    }

    /// <summary>Each policy runs the Common format, the only executable one, on all three member/topology baseline maps.</summary>
    public static TheoryData<string, string, string, int> SelectionCases()
    {
        TheoryData<string, string, string, int> rows = [];
        (string Member, int Count)[] selectors = [("NT51950", 1), ("NT51950", 2), ("NT51951", 0)];
        foreach ((string file, string layout, _, _, _) in IcMetadataComparisonInventory.Rows()
                     .Where(static row => row.Pins is 10 or 13 or 14))
        {
            foreach ((string member, int count) in selectors)
            {
                rows.Add(file, layout, member, count);
            }
        }

        return rows;
    }

    /// <summary>The complete map choice and all issues agree for each projected policy.</summary>
    [Theory]
    [MemberData(nameof(SelectionCases))]
    public void ProjectedPoliciesDriveTheSameFormatMapResolver(string file, string layoutId, string member, int count)
    {
        const byte raw = CommonRaw;
        FirmwareFamilyResolutionDefinition product = Product();
        FirmwareFamilyResolutionDefinition projected = Projected(file, layoutId);
        EventBufferFormatConfiguration configuration = Configuration(product).Configuration!;
        TopologySelection? topology = Topology(count);
        int observed = count == 0 ? 1 : count;

        AbFormatMapResolutionResult expected = AbFormatMapResolver.Resolve(product, member, configuration, raw, raw, topology, observed, observed);
        AbFormatMapResolutionResult actual = AbFormatMapResolver.Resolve(projected, member, configuration, raw, raw, topology, observed, observed);

        Assert.NotNull(expected.Selection);
        Assert.Empty(expected.Issues);
        Assert.Equal(expected.Selection, actual.Selection);
        EqualIssues(expected.Issues, actual.Issues);
    }

    /// <summary>The complete terminal format result retains primary decode evidence and configuration identity.</summary>
    [Theory]
    [MemberData(nameof(SelectionCases))]
    public void ProjectedPoliciesDriveTheSameTerminalFormatAdmission(string file, string layoutId, string member, int count)
    {
        const byte raw = CommonRaw;
        FirmwareFamilyResolutionDefinition product = Product();
        FirmwareFamilyResolutionDefinition projected = Projected(file, layoutId);
        EventBufferFormatConfigurationState configuration = Configuration(product);
        FirmwareBinInspectionArtifact[] artifacts = [new("tp-a-input", Tp(raw, count)), new("tp-b-input", Tp(raw, count))];
        CompiledComposition[] candidates = Candidates(member, count);

        AbMergeFormatAdmissionResult expected = AbMergeFormatAdmission.Assess(product, member, configuration, Topology(count), artifacts, candidates);
        AbMergeFormatAdmissionResult actual = AbMergeFormatAdmission.Assess(projected, member, configuration, Topology(count), artifacts, candidates);

        Assert.True(expected.Succeeded, string.Join(" | ", expected.Issues.Select(static issue => issue.Code)));
        EqualAdmission(expected, actual);
    }

    /// <summary>The configuration consumer retains scope, every identity and every addressed TP B effect.</summary>
    [Theory]
    [MemberData(nameof(PolicyCases))]
    public void ProjectedPoliciesDriveTheSameEventBufferCatalog(string file, string layoutId)
    {
        EventBufferFormatConfigurationCatalog retired = EventBufferFormatConfigurationCatalog.FromFamily(Projected(file, layoutId));
        EventBufferFormatConfigurationCatalog expected = EventBufferFormatConfigurationCatalog.FromFamily(
            SyntheticAbFormatFamily.AddConfigurableFormat(Product()));
        EventBufferFormatConfigurationCatalog actual = EventBufferFormatConfigurationCatalog.FromFamily(
            SyntheticAbFormatFamily.AddConfigurableFormat(Projected(file, layoutId)));

        // A retained definition without a variant offers no configuration choice or output effect.
        Assert.Empty(retired.Identities);
        Assert.Empty(retired.OutputEffects);
        Assert.Equal(expected.ScopeId, actual.ScopeId);
        Assert.Equal(expected.Identities, actual.Identities);
        Assert.Equal(expected.OutputEffects, actual.OutputEffects);
        Assert.Equal(SyntheticAbFormatFamily.FormatId, Assert.Single(actual.Identities).UniqueId);
        Assert.Equal(3, actual.OutputEffects.Count);
    }

    /// <summary>A format disagreement returns the same complete typed issue for both policies.</summary>
    [Theory]
    [MemberData(nameof(PolicyCases))]
    public void FormatMapResolverRejectsMismatchedInputs(string file, string layoutId)
    {
        FirmwareFamilyResolutionDefinition product = SyntheticAbFormatFamily.AddConfigurableFormat(Product());
        FirmwareFamilyResolutionDefinition projected = SyntheticAbFormatFamily.AddConfigurableFormat(Projected(file, layoutId));
        EventBufferFormatConfiguration configuration = Configuration(product).Configuration!;

        AbFormatMapResolutionResult expected = AbFormatMapResolver.Resolve(product, "NT51951", configuration,
            SyntheticAbFormatFamily.PrimaryRaw, CommonRaw, null, 1, 1);
        AbFormatMapResolutionResult actual = AbFormatMapResolver.Resolve(projected, "NT51951", configuration,
            SyntheticAbFormatFamily.PrimaryRaw, CommonRaw, null, 1, 1);

        Assert.Null(expected.Selection);
        Assert.Null(actual.Selection);
        EqualIssues(expected.Issues, actual.Issues);
        Assert.Equal("AB_FORMAT_MISMATCH", Assert.Single(actual.Issues).Code);
    }

    /// <summary>Both retired recognition bytes return the same refusal for both policies, in the resolver and terminal admission.</summary>
    [Theory]
    [MemberData(nameof(PolicyCases))]
    public void ProjectedPoliciesRefuseRetiredFormats(string file, string layoutId)
    {
        FirmwareFamilyResolutionDefinition product = Product();
        FirmwareFamilyResolutionDefinition projected = Projected(file, layoutId);
        EventBufferFormatConfigurationState state = Configuration(product);
        FirmwareBinInspectionArtifact[] artifacts = [new("tp-a-input", Tp(0x97, 1)), new("tp-b-input", Tp(0xA6, 1))];
        CompiledComposition[] candidates = Candidates("NT51951", 0);

        AbFormatMapResolutionResult expected = AbFormatMapResolver.Resolve(product, "NT51951", state.Configuration!, 0x97, 0xA6, null, 1, 1);
        AbFormatMapResolutionResult actual = AbFormatMapResolver.Resolve(projected, "NT51951", state.Configuration!, 0x97, 0xA6, null, 1, 1);
        AbMergeFormatAdmissionResult expectedAdmission = AbMergeFormatAdmission.Assess(product, "NT51951", state, null, artifacts, candidates);
        AbMergeFormatAdmissionResult actualAdmission = AbMergeFormatAdmission.Assess(projected, "NT51951", state, null, artifacts, candidates);

        Assert.Null(actual.Selection);
        EqualIssues(expected.Issues, actual.Issues);
        Assert.Equal("AB_FORMAT_ROUTE_UNAVAILABLE", Assert.Single(actual.Issues).Code);
        EqualAdmission(expectedAdmission, actualAdmission);
        Assert.False(actualAdmission.Succeeded);
        Assert.Equal("AB_FORMAT_ROUTE_UNAVAILABLE", Assert.Single(actualAdmission.Issues).Code);
    }

    /// <summary>An invalid primary complement never becomes an admitted format selection.</summary>
    [Theory]
    [MemberData(nameof(PolicyCases))]
    public void FormatAdmissionRejectsInvalidPrimary(string file, string layoutId)
    {
        FirmwareFamilyResolutionDefinition product = Product();
        byte[] invalid = Tp(0x97, 1);
        invalid[0x22201] = 0;
        FirmwareBinInspectionArtifact[] artifacts = [new("tp-a-input", invalid), new("tp-b-input", Tp(0x97, 1))];
        CompiledComposition[] candidates = Candidates("NT51951", 0);
        EventBufferFormatConfigurationState configuration = Configuration(product);

        AbMergeFormatAdmissionResult expected = AbMergeFormatAdmission.Assess(product, "NT51951", configuration, null, artifacts, candidates);
        AbMergeFormatAdmissionResult actual = AbMergeFormatAdmission.Assess(Projected(file, layoutId), "NT51951", configuration, null, artifacts, candidates);

        EqualAdmission(expected, actual);
        Assert.False(actual.Succeeded);
        Assert.Equal("AB_FORMAT_PRIMARY_INVALID", Assert.Single(actual.Issues).Code);
    }

    /// <summary>A family with no format policy cannot manufacture a configuration catalog.</summary>
    [Fact]
    public void EventBufferCatalogRejectsAbsentPolicy()
    {
        FirmwareFamilyResolutionDefinition product = Product();
        FirmwareFamilyResolutionDefinition baseline = new(product.FamilyId, product.FamilyVersion, product.FamilyContentHash,
            product.ImageMaps, product.MetadataSets);
        FirmwareFamilyResolutionDefinition missing = fixture.FormatFamily(null);

        ArgumentException expected = Assert.Throws<ArgumentException>(() => EventBufferFormatConfigurationCatalog.FromFamily(baseline));
        ArgumentException actual = Assert.Throws<ArgumentException>(() => EventBufferFormatConfigurationCatalog.FromFamily(missing));

        Assert.Equal((expected.ParamName, expected.Message), (actual.ParamName, actual.Message));
        Assert.Equal("family", actual.ParamName);
    }

    /// <summary>The matrix pins all layout, selector, variant and catalog effect counts.</summary>
    [Fact]
    public void FormatConsumerInventoryHasExactCounts()
    {
        Assert.Equal(14, PolicyCases().Count);
        Assert.Equal(42, SelectionCases().Count);
        Assert.Equal(3, Assert.IsType<FirmwareAbFormatPolicy>(Product().AbFormatPolicy).Variants.Count);
    }

    private FirmwareFamilyResolutionDefinition Product()
    {
        return fixture.Families["nt51950-ab-merge/families/nt51950-ab-merge.json"];
    }

    private FirmwareFamilyResolutionDefinition Projected(string file, string layoutId)
    {
        FirmwareAbFormatPolicy policy = Assert.Single(fixture.Project(file, layoutId).FormatPolicies);
        return fixture.FormatFamily(policy);
    }

    private static EventBufferFormatConfigurationState Configuration(FirmwareFamilyResolutionDefinition family)
    {
        FirmwareAbFormatPolicy policy = Assert.IsType<FirmwareAbFormatPolicy>(family.AbFormatPolicy);
        EventBufferFormatConfigurationAdmissionResult admitted = EventBufferFormatConfigurationAdmission.Admit(policy.ScopeId,
            [.. policy.ConfigurableFormats.Select(static format => new EventBufferFormatIdentity(format.UniqueId, format.DisplayName))],
            [.. policy.ConfigurableFormats.Select(static format => new EventBufferFormatDraftEntry(format.UniqueId, null,
                [.. format.DefaultRecognitionValues.Select(static value => (int)value)]))]);
        EventBufferFormatConfiguration configuration = Assert.IsType<EventBufferFormatConfiguration>(admitted.Configuration);
        string hash = new('a', 64);
        return new(7, EventBufferFormatConfigurationStatus.Ready, configuration, hash, configuration, hash);
    }

    private static TopologySelection? Topology(int count)
    {
        return count == 0 ? null : IcMetadataComparisonFixture.Topology(count);
    }

    private static CompiledComposition[] Candidates(string member, int count)
    {
        string profile = member == "NT51951" ? "nt51951-ab-merge-1024k"
            : count == 1 ? "nt51950-ab-merge-maps" : "nt51950-ab-cascade-maps";
        BuiltInV2Registration registration = Assert.IsType<BuiltInV2Registration>(BuiltInV2RegistrationRegistry.FindAbMergeRegistration(member, profile));
        registration.TryCompile(null, Topology(count), out CompiledComposition? composition, out IReadOnlyList<CompositionIssue> issues);
        Assert.Empty(issues);
        return [Assert.IsType<CompiledComposition>(composition)];
    }

    private static byte[] Tp(byte raw, int count)
    {
        byte[] bytes = new byte[0x37000];
        bytes[0x22200] = 0x31;
        bytes[0x22201] = 0xCE;
        bytes[0x2220C] = raw;
        bytes[0x36000] = 0x42;
        bytes[0x36001] = 0xBD;
        bytes[0x3600C] = 0x84;
        bytes[0x36017] = checked((byte)(count == 0 ? 1 : count));
        bytes[0x36FFD] = 0x4E;
        bytes[0x36FFE] = 0x56;
        bytes[0x36FFF] = 0x54;
        return bytes;
    }

    private static void EqualAdmission(AbMergeFormatAdmissionResult expected, AbMergeFormatAdmissionResult actual)
    {
        Assert.Equal(expected.Succeeded, actual.Succeeded);
        EqualIssues(expected.Issues, actual.Issues);
        if (expected.Selection is not { } left)
        {
            Assert.Null(actual.Selection);
            return;
        }

        AbMergeFormatSelection right = Assert.IsType<AbMergeFormatSelection>(actual.Selection);
        Assert.Equal((left.MapId, left.FormatId, left.DisplayName, left.TpAFormatByte, left.TpBFormatByte,
                left.ConfigurationGeneration, left.ConfigurationSourceSha256, left.FamilyId, left.FamilyVersion, left.FamilyContentHash),
            (right.MapId, right.FormatId, right.DisplayName, right.TpAFormatByte, right.TpBFormatByte,
                right.ConfigurationGeneration, right.ConfigurationSourceSha256, right.FamilyId, right.FamilyVersion, right.FamilyContentHash));
        Assert.Null(left.PrimaryInspection);
        Assert.Null(right.PrimaryInspection);
        IcMetadataConsumerInspectionTests.EqualResolutions(left.TpAPrimary, right.TpAPrimary);
        IcMetadataConsumerInspectionTests.EqualResolutions(left.TpBPrimary, right.TpBPrimary);
    }

    private static void EqualIssues(IReadOnlyList<CompositionIssue> expected, IReadOnlyList<CompositionIssue> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        foreach ((CompositionIssue left, CompositionIssue right) in expected.Zip(actual))
        {
            Assert.Equal(left.Code, right.Code);
            Assert.Equal(left.Message, right.Message);
            Assert.Equal(left.Severity, right.Severity);
            Assert.Equal(left.OperationId, right.OperationId);
        }
    }
}
