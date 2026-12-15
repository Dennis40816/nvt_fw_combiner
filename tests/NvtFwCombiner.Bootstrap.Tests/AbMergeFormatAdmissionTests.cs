using System.Security.Cryptography;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Configuration;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Captured primary metadata drives one Application format decision; not runtime publication.</summary>
public sealed partial class AbMergeFormatAdmissionTests
{
    private const string ConfigHash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    private static AbMergeFormatAdmissionResult AssessFormat(FirmwareFamilyResolutionDefinition family, string ic,
        EventBufferFormatConfigurationState? state, TopologySelection? topology,
        IReadOnlyCollection<FirmwareBinInspectionArtifact>? artifacts)
    {
        return AbMergeFormatAdmission.Assess(family, ic, state, topology, artifacts, InputCandidates(ic, topology));
    }

    private static CompiledComposition[] InputCandidates(string ic, TopologySelection? topology)
    {
        TopologySelection? effective = ic == "NT51950" ? topology ?? Topology(1) : null;
        List<CompiledComposition> compositions = [];
        foreach (ResolvedCapabilityRoute route in BootstrapTestHost.Canonical.Catalog.GetCurrentSnapshot().DynamicRoutes.Where(route =>
            route.Identity.WorkflowId == ExperienceIds.AbMerge && route.Identity.IcId == ic &&
            (route.AbMergeTopologyChoice is { } choice ? effective is not null && choice.Selection.ChipCount == 1 == (effective.ChipCount == 1) : effective is null)))
        {
            Assert.True(BootstrapTestHost.Services.Compiler.TryCompilePublishedDynamicCapability(route.Identity, null, null,
                out CompiledComposition? compiled, out _, out IReadOnlyList<CompositionIssue> issues, effective), string.Join(',', issues.Select(static issue => issue.Code)));
            compositions.Add(compiled!);
        }
        Assert.NotEmpty(compositions);
        return [.. compositions];
    }

    /// <summary>Real persisted configuration must be consumable immediately and after a fresh session reload.</summary>
    [Theory]
    [InlineData(false, 0x97, "desay", "nt51951-ab-merge-1024k")]
    [InlineData(true, 0x97, "desay", "nt51951-ab-merge-1024k")]
    [InlineData(false, 0x84, "common", "nt51951-ab-merge-1024k")]
    [InlineData(true, 0x84, "common", "nt51951-ab-merge-1024k")]
    public async Task PersistedConfigurationIsAcceptedByFormatAdmissionAsync(bool reload, byte raw, string format, string map)
    {
        FirmwareFamilyResolutionDefinition family = Family("NT51951", 0);
        FirmwareAbFormatPolicy policy = Assert.IsType<FirmwareAbFormatPolicy>(family.AbFormatPolicy);
        EventBufferFormatIdentity[] identities = [.. policy.Formats.Select(item =>
            new EventBufferFormatIdentity(item.UniqueId, item.DisplayName))];
        EventBufferFormatDraftEntry[] defaults = [.. policy.Formats.Select(item => new EventBufferFormatDraftEntry(
            item.UniqueId, null, [.. item.DefaultRecognitionValues.Select(value => (int)value)]))];
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = workspace.PathFor("config/event-buffer-format.v1.json");
        using EventBufferFormatConfigurationSession savedSession = new(policy.ScopeId, identities, defaults,
            new EventBufferFormatConfigurationStorage(new LocalFileStore(), path));
        EventBufferFormatConfigurationOperationResult saved = await savedSession.SaveAsync(
            savedSession.CreateDefaultsDraft(), TestContext.Current.CancellationToken);
        Assert.True(saved.Succeeded);
        using EventBufferFormatConfigurationSession freshSession = new(policy.ScopeId, identities, defaults,
            new EventBufferFormatConfigurationStorage(new LocalFileStore(), path));
        EventBufferFormatConfigurationOperationResult current = reload
            ? await freshSession.ReloadAsync(TestContext.Current.CancellationToken)
            : saved;
        Assert.True(current.Succeeded);
        byte[] tp = Tp(raw);
        AbMergeFormatAdmissionResult result = AssessFormat(family, "NT51951", current.State,
            null, Artifacts(tp, tp));

        Assert.True(result.Succeeded, string.Join(" | ", result.Issues.Select(issue => issue.Code)));
        AbMergeFormatSelection selected = Assert.IsType<AbMergeFormatSelection>(result.Selection);
        Assert.Equal(format, selected.FormatId);
        Assert.Equal(map, selected.MapId);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))), selected.ConfigurationSourceSha256);
        Assert.Equal(saved.State.SourceSha256, current.State.SourceSha256);
    }

    /// <summary>Changing alias alone cannot select another map; configured bytes actually change recognition.</summary>
    [Theory]
    [InlineData(0x97, "customer alias", "desay", "customer alias")]
    [InlineData(0x84, "customer alias", "common", "Common")]
    public void ConfigurationValuesAndDisplayAliasHaveSeparateAuthority(byte recognition, string alias, string expectedFormat, string label)
    {
        FirmwareFamilyResolutionDefinition family = Family("NT51951", 0);
        AbMergeFormatAdmissionResult result = AssessFormat(family, "NT51951",
            Configuration(family, values: [recognition], alias: alias), null, Artifacts(Tp(0x97), Tp(0x97)));
        Assert.True(result.Succeeded);
        Assert.Equal(expectedFormat, result.Selection!.FormatId);
        Assert.Equal(label, result.Selection.DisplayName);
    }

    /// <summary>Invalid primary relations cannot borrow valid Backup values or imply Common.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidOrTruncatedPrimaryBlocks(bool truncate)
    {
        FirmwareFamilyResolutionDefinition family = Family("NT51951", 0);
        byte[] tpA = Tp(0x84);
        if (truncate)
        {
            tpA = tpA[..0x22228];
        }
        else
        {
            tpA[0x22201] = 0;
        }

        AssertBlocked(AssessFormat(family, "NT51951", Configuration(family),
            null, Artifacts(tpA, Tp(0x84))), "AB_FORMAT_PRIMARY_INVALID");
    }

    /// <summary>Absent, invalid or wrong-scope config cannot reuse LastSaved or become Common.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ConfigurationFailureNeverFallsBack(int failure)
    {
        FirmwareFamilyResolutionDefinition family = Family("NT51951", 0);
        EventBufferFormatConfigurationState saved = Configuration(family);
        EventBufferFormatConfigurationState? state = failure switch
        {
            0 => null,
            1 => saved with { Status = EventBufferFormatConfigurationStatus.Invalid, Configuration = null },
            2 => Configuration(family, scope: "different-scope"),
            _ => saved with { SourceSha256 = null },
        };
        AssertBlocked(AssessFormat(family, "NT51951", state,
            null, Artifacts(Tp(0x84), Tp(0x84))), "AB_FORMAT_CONFIGURATION_INVALID");
    }

    /// <summary>Rejected topology cannot be hidden by two apparent exact counts.</summary>
    [Fact]
    public void TopologyFailurePrecedesExactOverride()
    {
        FirmwareFamilyResolutionDefinition family = Family("NT51950", 1);
        byte[] a = Tp(0x84, 2);
        byte[] b = Tp(0x84, 2);
        TopologySelection topology = Topology(1)!;
        AssertBlocked(AssessFormat(family, "NT51950", Configuration(family), topology, Artifacts(a, b)),
            "AB_TP_TOPOLOGY_SELECTION_MISMATCH");
    }

    /// <summary>Matching scope alone does not admit a now-unknown configured identity.</summary>
    [Fact]
    public void StaleConfigurationCatalogIsRejected()
    {
        FirmwareFamilyResolutionDefinition family = Family("NT51951", 0);
        EventBufferFormatConfigurationState state = Configuration(family);
        EventBufferFormatConfiguration stale = EventBufferFormatConfigurationAdmission.Admit(
            state.Configuration!.ScopeId, [new("unknown-vendor", "Old vendor")],
            [new("unknown-vendor", null, [0x97])]).Configuration!;
        AssertBlocked(AssessFormat(family, "NT51951", state with { Configuration = stale },
            null, Artifacts(Tp(0x97), Tp(0x97))), "AB_FORMAT_CONFIGURATION_INVALID");
    }

    /// <summary>Old count admission cannot be combined with new inputs or a changed selector.</summary>
    [Theory]
    [InlineData(3, 2)]
    [InlineData(2, 1)]
    public void OldTopologySuccessCannotAuthorizeAnotherInputOrSelector(byte currentCount, int selectedCount)
    {
        FirmwareFamilyResolutionDefinition family = Family("NT51950", selectedCount);
        FirmwareFamilyResolutionDefinition oldFamily = Family("NT51950", 2);
        AbMergeFormatAdmissionResult previous = AssessFormat(oldFamily, "NT51950", Configuration(oldFamily),
            Topology(2), Artifacts(Tp(0x84, 2), Tp(0x84, 2)));
        Assert.True(previous.Succeeded);
        Assert.Equal("nt51950-ab-merge-1024k", previous.Selection!.MapId);
        AbMergeFormatAdmissionResult result = AssessFormat(family, "NT51950", Configuration(family),
            Topology(selectedCount), Artifacts(Tp(0x84, currentCount), Tp(0x84, currentCount)));
        if (selectedCount == 1)
        {
            AssertBlocked(result, "AB_TP_TOPOLOGY_SELECTION_MISMATCH");
        }
        else
        {
            Assert.True(result.Succeeded);
            Assert.Equal("nt51950-ab-merge-1024k", result.Selection!.MapId);
        }
    }

    /// <summary>Each primary must be resolved from its own current payload, even when only unrelated bytes change.</summary>
    [Fact]
    public void CurrentPayloadDeterminesPrimaryIdentity()
    {
        FirmwareFamilyResolutionDefinition family = Family("NT51950", 2);
        byte[] a = Tp(0x84, 2);
        byte[] b = Tp(0x84, 2);
        a[0x10] ^= 1;
        FirmwareBinInspectionArtifact[] artifacts = Artifacts(a, b);
        AbMergeFormatAdmissionResult result = AssessFormat(family, "NT51950", Configuration(family), Topology(2), artifacts);

        Assert.True(result.Succeeded);
        AbMergeFormatSelection selection = Assert.IsType<AbMergeFormatSelection>(result.Selection);
        Assert.Equal(artifacts[0].Sha256, selection.TpAPrimary.Resolved!.ArtifactIdentity.Sha256);
        Assert.Equal(artifacts[1].Sha256, selection.TpBPrimary.Resolved!.ArtifactIdentity.Sha256);
    }

    /// <summary>Missing or duplicate TP bindings cannot supply both primaries.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void MissingOrDuplicatePayloadBlocks(int mutation)
    {
        FirmwareFamilyResolutionDefinition family = Family("NT51950", 2);
        FirmwareBinInspectionArtifact[] pair = Artifacts(Tp(0x84), Tp(0x84));
        FirmwareBinInspectionArtifact[]? artifacts = mutation switch
        {
            0 => null,
            1 => [pair[0]],
            _ => [.. pair, pair[0]],
        };
        AssertBlocked(AssessFormat(family, "NT51950", Configuration(family), Topology(2), artifacts),
            "AB_FORMAT_PRIMARY_INVALID");
    }

    private static FirmwareBinInspectionArtifact[] Artifacts(byte[] a, byte[] b)
    {
        return [new("tp-a-input", a), new("tp-b-input", b)];
    }

    private static void AssertBlocked(AbMergeFormatAdmissionResult result, string code)
    {
        Assert.False(result.Succeeded);
        Assert.Null(result.Selection);
        Assert.Contains(result.Issues, issue => issue.Code == code);
    }

    private static EventBufferFormatConfigurationState Configuration(
        FirmwareFamilyResolutionDefinition family, string? scope = null, IReadOnlyList<int>? values = null, string? alias = null)
    {
        FirmwareAbFormatPolicy policy = Assert.IsType<FirmwareAbFormatPolicy>(family.AbFormatPolicy);
        EventBufferFormatIdentity[] identities = [.. policy.Formats.Select(format => new EventBufferFormatIdentity(format.UniqueId, format.DisplayName))];
        EventBufferFormatDraftEntry[] draft = [.. policy.Formats.Select(format => new EventBufferFormatDraftEntry(
            format.UniqueId, alias, values ?? [.. format.DefaultRecognitionValues.Select(value => (int)value)]))];
        EventBufferFormatConfiguration configuration = EventBufferFormatConfigurationAdmission.Admit(scope ?? policy.ScopeId, identities, draft).Configuration!;
        return new(1, EventBufferFormatConfigurationStatus.Ready, configuration, ConfigHash, configuration, ConfigHash);
    }

    private static FirmwareFamilyResolutionDefinition Family(string ic, int count)
    {
        string variant = ic == "NT51950"
            ? count == 1 ? "nt51950-ab-merge-maps" : "nt51950-ab-cascade-maps"
            : "nt51951-ab-merge-1024k";
        return BuiltInV2RegistrationRegistry.FindAbMergeRegistration(ic, variant)!.GetFirmwareFamily();
    }

    private static TopologySelection? Topology(int count)
    {
        return count == 0 ? null : new(count, "test", TopologySelectionSource.Requested, "test");
    }

    private static byte[] Tp(byte format, byte count = 2)
    {
        byte[] bytes = new byte[0x37000];
        bytes[0x22200] = 0x31;
        bytes[0x22201] = 0xCE;
        bytes[0x2220C] = format;
        bytes[0x36000] = 0x42;
        bytes[0x36001] = 0xBD;
        bytes[0x3600C] = 0x84;
        bytes[0x36017] = count;
        new byte[] { 0, 0x4E, 0x56, 0x54 }.CopyTo(bytes, 0x36FFC);
        return bytes;
    }
}
