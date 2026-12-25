using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks persisted copies and their logical compiler inputs independently of the editable row shape.</summary>
public sealed class GeneralMergeMappingCompatibilityTests(BuiltInFirmwareSourceFixture fixture)
    : IClassFixture<BuiltInFirmwareSourceFixture>
{
    private const string V3 = """
        {
          "schemaVersion": "3.0",
          "name": "Tail first",
          "ic": "NT51950",
          "mode": "customized-merge",
          "output": {
            "size": "0x00008",
            "fill": "0xA5"
          },
          "copies": [
            {
              "from": "tail",
              "at": "0x00004",
              "to": "0x00006",
              "length": "0x00002"
            },
            {
              "from": "body",
              "at": "0x00000",
              "to": "0x00001",
              "length": "0x00003"
            }
          ],
          "scripts": []
        }
        """;

    /// <summary>Earlier workflow names resolve against the current parent without changing the rule identity.</summary>
    [Theory]
    [InlineData(true, (byte)0xFF)]
    [InlineData(false, (byte)0xA5)]
    public void V2KeepsInitializerFragmentOrderAndSavedProvenance(bool omitFill, byte fill)
    {
        IcBuiltInFirmwareSource source = Assert.IsType<IcBuiltInFirmwareSource>(fixture.Ic);
        JsonObject rule = SavedRuleCliCommandTests.WithCurrentGeneralMergeParent(
            SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject(), source);
        rule["sourceExperienceId"] = "general-merge";
        rule["parentBinding"]!["profileId"] = "nt51950-general-merge-logical-candidate";
        if (omitFill)
        {
            _ = rule["imageInitialization"]!.AsObject().Remove("fillByte");
        }

        JsonArray fragments = rule["mappingFragments"]!.AsArray();
        JsonNode last = fragments[0]!.DeepClone();
        last["fragmentId"] = "last-byte";
        last["sourceRange"]!["start"] = 3;
        last["targetOffset"] = 3;
        last["reason"] = "Copy the last byte.";
        fragments.Insert(0, last);
        rule["accessEnvelope"]!["maximumMappingCount"] = 2;
        rule["accessEnvelope"]!["maximumTotalWriteBytes"] = 2;
        JsonElement document = JsonSerializer.SerializeToElement(rule);

        SavedCompositionRuleV2AdmissionResult admission = SavedCompositionRuleV2Admission.ValidateGeneralMerge(
            document, source.ReadGeneralMergeParent("NT51950").Require());
        Assert.Empty(admission.Issues);
        Assert.Equal(new GeneralMergeOutputInitializer(4, fill), admission.Initializer);
        SavedRuleV2InspectionResult inspection = Assert.IsType<SavedRuleV2InspectionResult>(
            SavedRuleSchemaVersionGate.Inspect(document, source).V2);
        Assert.Empty(inspection.Issues);
        Assert.Equal(SavedCompositionRuleV2ContentHasher.Calculate(document), inspection.Identity!.ContentHash);
        IReadOnlyList<GeneralMappingDraftRow> rows = inspection.Mappings!.Rows;
        Assert.Equal(["last-byte", "reviewed-copy-operation"], rows.Select(row => row.MappingId));
        Assert.Equal([new ByteRange(3, 1), new ByteRange(0, 1)], rows.Select(row => row.SourceRange));
        Assert.Equal([new ByteRange(3, 1), new ByteRange(1, 1)], rows.Select(row => row.TargetRange));
        Assert.Equal(["Copy the last byte.", "Reviewed Customized Merge v2 mapping."], rows.Select(row => row.Reason));
        Assert.All(rows, static (row, index) =>
        {
            Assert.Equal(GeneralMappingFileRangePreset.SourceSlice, row.FileRangePreset);
            ExplicitMapping copy = row.ToGeneralMergeMapping(index, "source-bin");
            Assert.Equal(row.MappingId, copy.MappingId);
            Assert.Equal(index == 0 ? 100 : 110, copy.Sequence);
            Assert.Equal(ExplicitMappingOperationKind.CopyRange, copy.OperationKind);
            Assert.Equal(OverlapPolicy.Reject, copy.OverlapPolicy);
            Assert.Equal("output-image", copy.TargetSpaceId);
            Assert.Null(copy.TargetRegionId);
            Assert.Equal(1, copy.Alignment);
            Assert.Equal("saved-rule", copy.Provenance.Kind);
            Assert.Equal("copy-display-window", copy.Provenance.SourceId);
            Assert.Equal("1.0.0", copy.Provenance.SourceVersion);
        });
    }

    /// <summary>Saved copies use file order, one-based IDs and the full length of each selected file.</summary>
    [Fact]
    public void V3KeepsCanonicalBytesAndCompilesTheExactOrderedCopies()
    {
        IcBuiltInFirmwareSource source = Assert.IsType<IcBuiltInFirmwareSource>(fixture.Ic);
        SavedRuleV3 rule = Assert.IsType<SavedRuleV3>(SavedRuleSchemaVersionGate.Inspect(JsonElement.Parse(V3), source).V3);
        Assert.Null(SavedRuleV3Codec.Write(rule, source, out byte[]? bytes));
        Assert.NotNull(bytes);
        Assert.Equal(Encoding.UTF8.GetBytes(V3.ReplaceLineEndings("\n") + "\n"), bytes);
        Assert.Equal(["tail", "body"], rule.Slots);
        Assert.Null(rule.ToDraft(new Dictionary<string, string> { ["body"] = "b.bin", ["tail"] = "t.bin" },
            out GeneralMergeDraftState? draft));
        Assert.NotNull(draft);
        Assert.Equal(new GeneralMergeOutputInitializer(8, 0xA5), draft.OutputInitializer);
        const string first = "customized-merge-map-1";
        const string second = "customized-merge-map-2";
        GeneralMergeAuthoringPlanResult result = fixture.IcGeneral.PlanGeneralMerge("NT51950", draft,
            new Dictionary<string, long> { [second] = 5, [first] = 6 }, null);
        Assert.Empty(result.Issues);
        ResolvedCapability planned = Assert.IsType<GeneralMergeAuthoringPlan>(result.Plan).Capability;
        Assert.Equal(
            [(first, first + "-input", Path.GetFullPath("t.bin")), (second, second + "-input", Path.GetFullPath("b.bin"))],
            planned.GeneralExecutionPlan!.InputBindings.Select(input => (input.BindingId, input.AddressSpaceId, input.ArtifactId)));
        CompiledComposition actual = planned.CompiledComposition;
        Assert.Equal(ImageInitializationKind.Blank, actual.Plan.OutputInitialization.Kind);
        Assert.Equal(8, actual.Plan.OutputInitialization.Capacity);
        Assert.Equal(0xA5, actual.Plan.OutputInitialization.FillByte);
        Assert.Equal([first, second], actual.Plan.OrderedOperations.Select(copy => copy.OperationId));
        Assert.Equal([100, 110], actual.Plan.OrderedOperations.Select(copy => copy.Sequence));
        Assert.All(actual.Plan.OrderedOperations, static copy =>
        {
            Assert.Equal("runtime-general-mapping", copy.Provenance.Kind);
            Assert.Equal(copy.OperationId, copy.Provenance.SourceId);
            Assert.Null(copy.Provenance.SourceVersion);
        });

        const string reason = "Copy explicit Customized Merge mapping.";
        V2LogicalOutputCompileRequest expected = new(new GeneralMergeOutputInitializer(8, 0xA5),
            [new(first + "-input", "source", 6), new(second + "-input", "source", 5)],
            [
                new(first, 100, ExplicitMappingOperationKind.CopyRange, first + "-input", new ByteRange(4, 2),
                    "output-image", new ByteRange(6, 2), OverlapPolicy.Reject, 1, reason),
                new(second, 110, ExplicitMappingOperationKind.CopyRange, second + "-input", new ByteRange(0, 3),
                    "output-image", new ByteRange(1, 3), OverlapPolicy.Reject, 1, reason),
            ]);
        CapabilityRouteIdentity identity = new("NT51950", "customized-merge", "not-applicable", "generic");
        IcPublishedRoute route = Assert.Single(source.Catalog.Require().PublishedRoutes, row => row.RouteId == identity.RouteId);
        string capability = source.ReadDynamicRoute(identity).Require().CapabilityFingerprint;
        CompiledComposition reference = source.Compilation.CompileLogicalOutput(identity, Assert.Single(route.Publication.Selections),
            expected, specializeLogicalOutput: true).Require().BindCapabilityFingerprint(capability);
        Assert.Equal(capability, actual.CapabilityFingerprint);
        Assert.Equal(CompiledComposition.FingerprintRulePlan(reference.Plan), CompiledComposition.FingerprintRulePlan(actual.Plan));
        Assert.Equal(reference.CompilationFingerprint, actual.CompilationFingerprint);

        CompositionExecutionResult execution = CompositionEngine.Execute(actual.Plan,
            new CompositionExecutionInput(new Dictionary<string, byte[]>(StringComparer.Ordinal)
            {
                [first + "-input"] = [10, 11, 12, 13, 14, 15],
                [second + "-input"] = [20, 21, 22, 23, 24],
            }));
        Assert.Equal(CompositionExecutionStatus.Succeeded, execution.Status);
        Assert.Empty(execution.Issues);
        Assert.Equal([0xA5, 20, 21, 22, 0xA5, 0xA5, 14, 15], execution.OutputBytes.ToArray());
    }

    /// <summary>Both file readers retain the original location and complete refusal text.</summary>
    [Fact]
    public void SavedRulesKeepMappingRefusals()
    {
        IcBuiltInFirmwareSource source = Assert.IsType<IcBuiltInFirmwareSource>(fixture.Ic);
        JsonObject v2 = SavedRuleCliCommandTests.WithCurrentGeneralMergeParent(
            SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject(), source);
        v2["mappingFragments"]![0]!["overlapPolicy"] = "allow-declared";
        SavedRuleInspection rejected = SavedRuleSchemaVersionGate.Inspect(JsonSerializer.SerializeToElement(v2), source);
        Assert.Null(rejected.V2!.Mappings);
        Assert.Equal(new SavedRuleValidationIssue("saved-rule.mapping-row.overlap-policy-unsupported",
            "Customized Merge Saved Rule v2 mappings must reject overlap.", "$.mappingFragments[0].overlapPolicy"),
            Assert.Single(rejected.Issues));

        JsonObject v3 = JsonNode.Parse(V3)!.AsObject();
        v3["copies"]![1]!["length"] = "0x0";
        rejected = SavedRuleSchemaVersionGate.Inspect(JsonSerializer.SerializeToElement(v3), source);
        Assert.Null(rejected.V3);
        Assert.Equal(new SavedRuleValidationIssue("authoring.general.mapping.range-invalid",
            "Range length must be a positive hexadecimal or decimal byte count.", "$.copies[1]"),
            Assert.Single(rejected.Issues));
    }
}
