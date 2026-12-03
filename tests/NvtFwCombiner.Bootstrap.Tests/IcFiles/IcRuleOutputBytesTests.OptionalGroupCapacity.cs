// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Protects the V2 rule that an optional input group, not the DP length, chooses a Standard Merge map.</summary>
public sealed partial class IcRuleOutputBytesTests
{
    private const string Nt51928Inputs = "NT51928/standard-merge/gen-flash/topology-unscoped/nt51928-gen-flash/inputs/";

    private static readonly CapabilityRouteIdentity Nt51928StandardMerge =
        new("NT51928", ExperienceIds.StandardMerge, "selector-free", "nt51928-dual-capacity-256k-512k");

    /// <summary>Without LDC, a 512-KiB DP and a 256-KiB DP both give the same 256-KiB output on V2 and IC.</summary>
    [Theory]
    [InlineData(0x80000)]
    [InlineData(0x40000)]
    public async Task Nt51928WithoutLdcGivesTheSame256KiBOutputForEitherDpLengthAsync(int dpLength)
    {
        (CompiledComposition v2, CompiledComposition ic, Dictionary<string, byte[]> bytes) =
            CompileNt51928WithoutLdc(dpLength);
        Assert.Equal("nt51928-standard-merge-256k", v2.V2Details.Provenance.PhysicalContext.MapId);
        Assert.Equal("nt51928-standard-merge-256k", ic.V2Details.Provenance.PhysicalContext.MapId);
        Assert.Empty(NeutralPlanComparison.Compare(v2.Plan, ic.Plan));

        foreach (CompiledComposition composition in new[] { v2, ic })
        {
            using TempWorkspace workspace = TempWorkspace.Create("ic-optional-group-capacity");
            Dictionary<string, string> paths = new(StringComparer.Ordinal);
            foreach ((string space, byte[] content) in bytes)
            {
                paths[space] = workspace.PathFor(space + ".bin");
                await File.WriteAllBytesAsync(paths[space], content, TestContext.Current.CancellationToken);
            }
            byte[] actual = await ExecuteAsync(
                new PreparedProduct(composition, bytes, paths, null, null, null, null), composition.Plan);
            Assert.Equal(0x40000, actual.Length);
            Assert.StartsWith("6de4aba047e5fa96", Hash(actual), StringComparison.Ordinal);
        }
    }

    /// <summary>With LDC selected, a 256-KiB DP gets the same map choice and the same issue codes from V2 and IC.</summary>
    [Fact]
    public void Nt51928WithLdcAndShortDpAnswersLikeV2()
    {
        byte[] dp = ReadNt51928Input("nt51928-dp-input.bin")[..0x40000];
        FirmwareArtifactPayload[] artifacts =
        [
            new("dp-input", dp),
            new("tp-input", ReadNt51928Input("nt51928-tp-input.bin")),
            new("ldc-input", ReadNt51928Input("nt51928-ldc-input.bin")),
        ];
        string[] slots = ["dp-input", "tp-input", "ldc-input"];
        new BuiltInV2DynamicCompilationAdapter().Compile(Nt51928StandardMerge, dp.Length, artifacts, slots,
            out CompiledComposition? v2, out _, out IReadOnlyList<CompositionIssue> v2Issues);
        products.DynamicSource.CreateDynamicCompiler().Require().Compile(Nt51928StandardMerge, dp.Length, artifacts, slots,
            out CompiledComposition? ic, out _, out IReadOnlyList<CompositionIssue> icIssues);

        Assert.Equal(v2Issues.Select(static issue => issue.Code), icIssues.Select(static issue => issue.Code));
        Assert.Equal(v2?.V2Details.Provenance.PhysicalContext.MapId, ic?.V2Details.Provenance.PhysicalContext.MapId);
    }

    private (CompiledComposition V2, CompiledComposition Ic, Dictionary<string, byte[]> Bytes) CompileNt51928WithoutLdc(
        int dpLength)
    {
        byte[] dp = ReadNt51928Input("nt51928-dp-input.bin")[..dpLength];
        byte[] tp = ReadNt51928Input("nt51928-tp-input.bin");
        FirmwareArtifactPayload[] artifacts = [new("dp-input", dp), new("tp-input", tp)];
        string[] slots = ["dp-input", "tp-input"];
        new BuiltInV2DynamicCompilationAdapter().Compile(Nt51928StandardMerge, dpLength, artifacts, slots,
            out CompiledComposition? v2, out _, out IReadOnlyList<CompositionIssue> v2Issues);
        products.DynamicSource.CreateDynamicCompiler().Require().Compile(Nt51928StandardMerge, dpLength, artifacts, slots,
            out CompiledComposition? ic, out _, out IReadOnlyList<CompositionIssue> icIssues);
        Assert.Empty(v2Issues);
        Assert.Empty(icIssues);
        Assert.NotNull(v2);
        Assert.NotNull(ic);
        return (v2, ic, new(StringComparer.Ordinal) { ["dp-input"] = dp, ["tp-input"] = tp });
    }

    private static byte[] ReadNt51928Input(string name)
    {
        return File.ReadAllBytes(RepositoryPaths.PathFromRelative(CanonicalGoldenTestData.Root, Nt51928Inputs + name));
    }
}
