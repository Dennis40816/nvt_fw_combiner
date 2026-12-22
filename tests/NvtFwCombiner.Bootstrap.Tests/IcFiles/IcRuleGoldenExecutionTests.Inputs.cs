// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Reuses canonical artifact identities and established authoring recipes for Golden execution.</summary>
public sealed partial class IcRuleGoldenExecutionTests
{
    private static async Task<List<PreparedGoldenRoute>> PrepareRoutesAsync(
        JsonElement goldenCase, TempWorkspace workspace)
    {
        return goldenCase.GetProperty("workflow").GetString() == ExperienceIds.CtrlRamReplace
            ? await PrepareCtrlRamRoutesAsync(goldenCase, workspace)
            : [await PrepareMergeRouteAsync(goldenCase, workspace)];
    }

    private static async Task<PreparedGoldenRoute> PrepareMergeRouteAsync(
        JsonElement goldenCase, TempWorkspace workspace)
    {
        string workflow = goldenCase.GetProperty("workflow").GetString()!;
        string ic = goldenCase.GetProperty("ic").GetString()!;
        var paths = goldenCase.GetProperty("artifacts").EnumerateArray()
            .Where(static artifact => artifact.GetProperty("role").GetString() == "input")
            .ToDictionary(static artifact => artifact.GetProperty("artifactId").GetString()!,
                CanonicalGoldenTestData.ArtifactPath, StringComparer.Ordinal);
        CompiledAuthoringSessionPreparation prepared;
        string? formatId = null;
        if (workflow == ExperienceIds.StandardMerge)
        {
            prepared = BootstrapTestHost.Services.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), ic,
                [.. paths.Select(pair => new CompiledAuthoringSelectedInput(pair.Key, pair.Value,
                    ReadArtifact(goldenCase, pair.Key)))]);
        }
        else
        {
            Assert.Equal(ExperienceIds.AbMerge, workflow);
            CompositionHostServices host = await CompositionTestHost.CreateFormatHostAsync(workspace);
            // Reuse the existing certified AB runner's explicit single-IC request.
            // topology-unscoped evidence does not become an inferred runtime IC Count.
            TopologySelection? topology = ic == "NT51950"
                ? new TopologySelection(1, "single", TopologySelectionSource.Requested, "certified-ab-runner")
                : null;
            prepared = await AbMergeTestSupport.PrepareAsync(host, ic, paths,
                TestContext.Current.CancellationToken, topology);
            Assert.True(prepared.Succeeded, IssueCodes(prepared.Issues));
            AbMergeAuthoringExperience authoring = Assert.IsType<AbMergeAuthoringExperience>(host.AbMergeAuthoring);
            (AbMergeFormatSelection? format, IReadOnlyList<CompositionIssue> issues) =
                await authoring.AssessAcceptedFormatAsync(Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot),
                    TestContext.Current.CancellationToken);
            Assert.Empty(issues);
            formatId = format?.FormatId;
        }

        Assert.True(prepared.Succeeded, IssueCodes(prepared.Issues));
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(
            Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot).ExactCapability);
        Assert.Equal(ic, capability.Identity.IcId);
        Assert.Equal(workflow, capability.Identity.WorkflowId);
        AssertCaseRoute(goldenCase, capability);
        if (workflow == ExperienceIds.AbMerge)
        {
            Assert.Equal(goldenCase.GetProperty("mapCapacity").GetInt64(),
                capability.CompiledComposition.V2Details.Provenance.PhysicalContext.CapacityBytes);
        }
        return Prepared(capability, paths, null, formatId);
    }

    private static async Task<List<PreparedGoldenRoute>> PrepareCtrlRamRoutesAsync(
        JsonElement goldenCase, TempWorkspace workspace)
    {
        string ic = goldenCase.GetProperty("ic").GetString()!;
        JsonElement[] evidence = RouteEvidence(goldenCase);
        List<PreparedGoldenRoute> routes = [];
        JsonElement?[] requests = evidence.Length == 0 ? [null] : [.. evidence.Select(static row => (JsonElement?)row)];
        foreach (JsonElement? routeEvidence in requests)
        {
            string? routeId = routeEvidence?.GetProperty("routeId").GetString();
            CapabilityRouteIdentity? identity = routeId is null ? null : Assert.Single(
                BuiltInCanonicalCapabilityPolicy.Load().Routes, row => row.Identity.RouteId == routeId).Identity;
            JsonElement? view = routeEvidence is { } row && row.TryGetProperty("expectedView", out JsonElement expectedView)
                ? expectedView : null;
            Dictionary<string, string> paths = ReplacementPaths(goldenCase);
            paths.Add(CompositionSlotIds.ReplaceBase, await ReferencePathAsync(goldenCase, view, workspace));
            string number = identity?.IcCountVariant == "2-8-ic" || (identity is null && ic == "NT51932")
                ? IcNumberSelectionTokens.CascadeTwoToEight
                : goldenCase.GetProperty("icCount").GetInt32() == 1 ? "single" : "cascade";
            (ActiveSessionSnapshot? snapshot, IReadOnlyList<CompositionIssue> issues) =
                CtrlRamReplaceTestSupport.Prepare(BootstrapTestHost.Canonical, ic, number, paths, null);
            Assert.True(snapshot is not null, IssueCodes(issues));
            ResolvedCapability capability = Assert.IsType<ResolvedCapability>(
                Assert.IsType<ActiveSessionSnapshot>(snapshot).ExactCapability);
            Assert.Equal(ic, capability.Identity.IcId);
            Assert.Equal(ExperienceIds.CtrlRamReplace, capability.Identity.WorkflowId);
            AssertCaseRoute(goldenCase, capability);
            if (routeId is not null)
            {
                Assert.Equal(routeId, capability.Identity.RouteId);
                Assert.Equal(routeEvidence!.Value.GetProperty("capabilityFingerprint").GetString(),
                    capability.CapabilityFingerprint);
            }

            routes.Add(Prepared(capability, paths, view));
        }

        return routes;
    }

    private static PreparedGoldenRoute Prepared(
        ResolvedCapability capability, Dictionary<string, string> paths, JsonElement? expectedView, string? abFormatId = null)
    {
        var inputs = capability.CompiledComposition.V2Details.InputContract.SpaceBindings
            .ToDictionary(static binding => binding.AddressSpaceId, binding =>
                ReadPath(paths[binding.AddressSpaceId == CompositionAddressSpaceIds.ReferenceBase
                    ? CompositionSlotIds.ReplaceBase : binding.AddressSpaceId]), StringComparer.Ordinal);
        return new PreparedGoldenRoute(capability, inputs, expectedView, abFormatId);
    }

    private static JsonElement[] RouteEvidence(JsonElement goldenCase)
    {
        using FileStream stream = File.OpenRead(RepositoryPaths.FromTestData("golden", "canonical", "manifest.json"));
        using var manifest = JsonDocument.Parse(stream);
        return [.. manifest.RootElement.GetProperty("routeEvidence").EnumerateArray().Where(row =>
            row.GetProperty("kind").GetString() == "direct-golden" &&
            row.TryGetProperty("caseId", out JsonElement id) && id.GetString() == CaseId(goldenCase))
            .Select(static row => row.Clone())];
    }

    private static JsonElement? ExecutionRecipe(JsonElement goldenCase)
    {
        using FileStream stream = File.OpenRead(RepositoryPaths.FromRepositoryRoot(
            "docs", "contracts", "v0916-parity-certification-v1.json"));
        using var document = JsonDocument.Parse(stream);
        JsonElement[] rows = [.. document.RootElement.GetProperty("canonicalInputAuthority")
            .GetProperty("ctrlRamExecutionBindings").EnumerateArray()
            .Where(row => row.GetProperty("caseId").GetString() == CaseId(goldenCase))];
        return rows.Length == 0 ? null : Assert.Single(rows).Clone();
    }

    internal static Dictionary<string, string> ReplacementPaths(JsonElement goldenCase)
    {
        JsonElement? recipe = ExecutionRecipe(goldenCase);
        if (recipe is { } declared)
        {
            return declared.GetProperty("replacements").EnumerateArray().ToDictionary(
                static binding => binding.GetProperty("slotId").GetString()!,
                binding => ArtifactPath(goldenCase, binding.GetProperty("artifactId").GetString()!), StringComparer.Ordinal);
        }

        // These two certified cross-replacements have explicit immutable bases rather than
        // Standard Merge recipes. Bind the artifact identities used by their existing runners.
        string[] crossReplacementCases =
        [
            "nt51932-diffdlm-nf-mask-cascade4-20260727",
            "nt51929-andes-normal-cross-110us-to-115us-20260724",
        ];
        Assert.Contains(CaseId(goldenCase), crossReplacementCases);
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            ["replace-ctrlram-normal"] = ArtifactPath(goldenCase, "normal-ctrlram-input"),
        };
        if (goldenCase.GetProperty("icCount").GetInt32() > 1)
        {
            paths.Add("replace-ctrlram-diff", ArtifactPath(goldenCase, "diffdlm-input"));
        }

        return paths;
    }

    private static async Task<string> ReferencePathAsync(
        JsonElement goldenCase, JsonElement? expectedView, TempWorkspace workspace)
    {
        JsonElement? recipe = ExecutionRecipe(goldenCase);
        if (expectedView is not null)
        {
            return ArtifactPath(goldenCase, recipe!.Value.GetProperty("tpBaseArtifactId").GetString()!);
        }
        if (recipe is null)
        {
            return ArtifactPath(goldenCase, "reference-base");
        }

        JsonElement fullBase = recipe.Value.GetProperty("fullBaseRecipe");
        Assert.Equal(ExperienceIds.StandardMerge, fullBase.GetProperty("workflowId").GetString());
        string reference = workspace.PathFor("standard-merge-base.bin");
        CompositionRunResult result = await StandardMergeTestSupport.RunAsync(BootstrapTestHost.Services,
            goldenCase.GetProperty("ic").GetString()!, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [CompositionAddressSpaceIds.DpInput] = ArtifactPath(goldenCase, fullBase.GetProperty("dpArtifactId").GetString()!),
                [CompositionAddressSpaceIds.TpInput] = ArtifactPath(goldenCase, fullBase.GetProperty("tpArtifactId").GetString()!),
            }, true, TestContext.Current.CancellationToken, reference);
        Assert.True(result.Succeeded, IssueCodes(result.Report.Issues));
        File.WriteAllBytes(reference, StandardMergeTestSupport.PreviousBlankFill(
            goldenCase.GetProperty("ic").GetString()!, File.ReadAllBytes(reference)));
        return reference;
    }

    private static string ArtifactPath(JsonElement goldenCase, string artifactId)
    {
        return CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(goldenCase, artifactId), CaseId(goldenCase));
    }

    private static byte[] ReadArtifact(JsonElement goldenCase, string artifactId)
    {
        return V2StandardMergeGoldenTestSupport.ReadManifestFile(CanonicalGoldenTestData.Artifact(goldenCase, artifactId));
    }

    internal static byte[] ReadPath(string path)
    {
        using FileStream stream = File.OpenRead(path);
        using MemoryStream bytes = new();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }

    private static string IssueCodes(IEnumerable<CompositionIssue> issues)
    {
        return string.Join("; ", issues.Select(static issue => issue.Code));
    }

    private static void AssertCaseRoute(JsonElement goldenCase, ResolvedCapability capability)
    {
        _ = Assert.Single(BuiltInCanonicalCapabilityPolicy.Load().Routes,
            row => row.Identity.RouteId == capability.Identity.RouteId);
        JsonElement[] declaredRoutes = RouteEvidence(goldenCase);
        if (declaredRoutes.Length != 0)
        {
            JsonElement declared = Assert.Single(declaredRoutes,
                row => row.GetProperty("routeId").GetString() == capability.Identity.RouteId);
            Assert.Equal(declared.GetProperty("capabilityFingerprint").GetString(), capability.CapabilityFingerprint);
        }
        else
        {
            Assert.Equal(goldenCase.GetProperty("profileId").GetString(), capability.CompiledComposition.V2Details.ProfileId);
        }
    }

    private sealed record PreparedGoldenRoute(
        ResolvedCapability Capability, Dictionary<string, byte[]> Inputs, JsonElement? ExpectedView, string? AbFormatId);
}
