// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Protects the declared optional-input map choice independently of the DP input length.</summary>
public sealed partial class IcRuleOutputBytesTests
{
    private const string Nt51928Inputs = "NT51928/standard-merge/gen-flash/topology-unscoped/nt51928-gen-flash/inputs/";

    private static readonly CapabilityRouteIdentity Nt51928StandardMerge =
        new("NT51928", ExperienceIds.StandardMerge, "selector-free", "nt51928-dual-capacity-256k-512k");

    /// <summary>Without LDC, both DP lengths select the declared 256-KiB map and preserve the complete output.</summary>
    [Theory]
    [InlineData(0x80000)]
    [InlineData(0x40000)]
    public async Task Nt51928WithoutLdcGivesTheSame256KiBOutputForEitherDpLengthAsync(int dpLength)
    {
        byte[] dp = ReadNt51928Input("nt51928-dp-input.bin")[..dpLength];
        Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal)
        {
            ["dp-input"] = dp,
            ["tp-input"] = ReadNt51928Input("nt51928-tp-input.bin"),
        };
        using TempWorkspace workspace = TempWorkspace.Create("ic-optional-group-capacity");
        CompositionHostServices host = await CurrentHostAsync();
        PreparedProduct candidate = await PrepareNt51928WithoutLdcAsync(host.StandardMergeAuthoring, workspace, bytes, "ic-");
        byte[] actual = await ExecuteAsync(candidate, candidate.Composition.Plan);
        Dictionary<string, byte[]> shortBytes = new(bytes, StringComparer.Ordinal)
        {
            ["dp-input"] = bytes["dp-input"][..0x40000],
        };
        PreparedProduct shorter = await PrepareNt51928WithoutLdcAsync(host.StandardMergeAuthoring, workspace, shortBytes, "short-");
        byte[] shortOutput = await ExecuteAsync(shorter, shorter.Composition.Plan);

        Assert.Equal("nt51928-standard-merge-256k", candidate.Composition.V2Details.Provenance.PhysicalContext.MapId);
        Assert.Equal(0x40000, actual.Length);
        Assert.StartsWith("6de4aba047e5fa96", Hash(StandardMergeTestSupport.PreviousBlankFill("NT51928", actual)), StringComparison.Ordinal);
        GoldenAssert.AssertEqualsGolden(shortOutput, actual);
    }

    private static byte[] ReadNt51928Input(string name)
    {
        return File.ReadAllBytes(RepositoryPaths.PathFromRelative(CanonicalGoldenTestData.Root, Nt51928Inputs + name));
    }

    private static async Task<PreparedProduct> PrepareNt51928WithoutLdcAsync(IStandardMergeAuthoring authoring,
        TempWorkspace workspace, Dictionary<string, byte[]> bytes, string prefix)
    {
        Dictionary<string, string> paths = new(StringComparer.Ordinal);
        foreach ((string space, byte[] content) in bytes)
        {
            paths[space] = workspace.PathFor(prefix + space + ".bin");
            await File.WriteAllBytesAsync(paths[space], content, TestContext.Current.CancellationToken);
        }
        CompiledAuthoringSessionPreparation prepared = authoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), Nt51928StandardMerge.IcId,
            [.. paths.Select(pair => new CompiledAuthoringSelectedInput(pair.Key, pair.Value, bytes[pair.Key]))]);
        RequireNoIssues(prepared.Issues, NotRunReason.HostPreparationFailed);
        ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
        Assert.NotNull(session.ExactCapability);
        Assert.True(session.HasCurrentInputInspection);
        return new PreparedProduct(session.ExactCapability.CompiledComposition, bytes, paths, session, null, null, null);
    }
}
