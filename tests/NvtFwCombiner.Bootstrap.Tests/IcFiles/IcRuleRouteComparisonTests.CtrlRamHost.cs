// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Runs CtrlRAM through the public host authoring, readiness and execution entry points.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs comparison cases through the existing shared helper owner.</summary>
    public sealed partial class Group01
    {

    }

    private Task<CompositionHostServices> CtrlRamHostAsync()
    {
        return products.GetOrCompile("ctrlram-public-host", "ic", CreateCtrlRamHostAsync);
    }

    private Task<CompositionHostServices> CreateCtrlRamHostAsync()
    {
        return BuiltInFirmwareComparisonTestSupport.CreateHostAsync(TestContext.Current.CancellationToken);
    }

    private static Dictionary<string, byte[]> CtrlRamHostInputs(string caseId, int referenceLength)
    {
        JsonElement golden = CanonicalGoldenTestData.LoadDirectCase(ExperienceIds.CtrlRamReplace, caseId);
        JsonElement reference = Assert.Single(golden.GetProperty("artifacts").EnumerateArray(),
            static artifact => artifact.GetProperty("artifactId").GetString() == "expected-output");
        JsonElement[] normal = [.. golden.GetProperty("artifacts").EnumerateArray()
            .Where(static artifact => artifact.GetProperty("artifactId").GetString() == "normal-ctrlram-input")];
        byte[] original = IcMetadataComparisonFixture.ReadArtifact(reference, caseId);
        byte[] bytes = new byte[referenceLength];
        original.AsSpan(0, Math.Min(original.Length, referenceLength)).CopyTo(bytes);
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = bytes,
        };
        if (normal.Length != 0)
        {
            inputs.Add("replace-ctrlram-normal", IcMetadataComparisonFixture.ReadArtifact(Assert.Single(normal), caseId));
        }
        else
        {
            foreach ((string slot, string path) in IcRuleGoldenExecutionTests.ReplacementPaths(golden))
            {
                inputs.Add(slot, IcRuleGoldenExecutionTests.ReadPath(path));
            }
        }
        return inputs;
    }

}
