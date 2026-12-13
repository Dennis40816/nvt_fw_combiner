// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Contracts.Profiles;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Extends the predecessor's AB template with the independently specified optional LDC windows.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private static CompiledAuthoringSelectionSnapshot WithOptionalAbLdc(CompiledAuthoringSelectionSnapshot expected)
    {
        return expected.Catalog.Routes[0].Identity.IcId != "NT51951" ? expected : expected with
        {
            Slots = [.. expected.Slots, new("ldc-input", false, ResolvedChildReadiness.PendingInput, true, null, null, IsRequired: false)],
            InputBindings = [.. expected.InputBindings, new("ldc-input", "ldc-input", "ldc")],
        };
    }

    private static CompiledComposition CompileAbLdcTemplate(string[] selectedInputs)
    {
        TrustedProfileBundleCatalog original = BuiltInV2BundleRegistry.All["nt51950-ab-merge"].GetLoadedEvidence().Catalog;
        TrustedCompositionProfileCatalogEntry entry = original.Profiles.First(static entry => entry.Profile.ProfileId == "nt51951-ab-merge");
        CompositionProfileDocument document = JsonSerializer.Deserialize(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,
            "profiles/built-in/nt51950-ab-merge/profiles/nt51951-ab-merge.json")), ProfileBundleSemanticJsonContext.Default.CompositionProfileDocument)!;
        document = document with
        {
            InputSlots = [.. document.InputSlots, new CompositionProfileInputSlotDocument("ldc-input", "ldc", "auxiliary", false,
                "zero-or-one", [".bin"], new(new("source-view-coverage"), new("none")))],
            InputSelectionGroups = [.. document.InputSelectionGroups!, new("ldc-selection", ["ldc-input"], 0, 1)],
            Spaces = [.. document.Spaces, new CompositionProfileSpaceDocument("ldc-input", "input-artifact", "ldc-input", "singleton")],
            Views = [.. document.Views, new CompositionProfileViewDocument("ldc-source", "ldc-input", new("space-range",
                Range: new(JsonSerializer.SerializeToElement(0), JsonSerializer.SerializeToElement(0xE1000))))],
        };
        TrustedCompositionProfileCatalogEntry extended = new(entry.Identity, CompositionProfileNormalizer.Normalize(document), entry.Family);
        TrustedProfileBundleCatalog catalog = new(original.BundleIdentity, original.ManifestSha256, original.Families,
            original.Profiles.Select(candidate => candidate == entry ? extended : candidate));
        V2CompositionPlanCompileResult compiled = catalog.Compile(document.ProfileId, document.ProfileVersion, "NT51951",
            ExperienceIds.AbMerge, 0x100000, null, [], selectedInputs);
        Assert.True(compiled.Issues.Count == 0, string.Join("; ", compiled.Issues.Select(static issue => issue.Message)));
        CompiledComposition baseline = Assert.IsType<CompiledComposition>(compiled.CompiledComposition);
        string[] ids = ["ldc-1ic-lsgn", "ldc-1ic-main", "ldc-bk-main", "ldc-bk-lsgn"];
        // V2 predates operation-origin regions. Extend only the test oracle with the accepted map windows;
        // production admission and the predecessor's entire access contract remain independently compared.
        CompositionOperation[] pastes = [.. LdcAbWindows1Ic.Select((window, index) => CompositionOperation.CopyRange(
            "copy-" + ids[index], 410 + index, "ldc-input", window, "output-image", window,
            selectedInputs.Contains("dp-ab-input", StringComparer.Ordinal) ? OverlapPolicy.ReplaceExisting : OverlapPolicy.Reject,
            "Paste the owner-declared AB LDC window."))];
        CompositionPlan plan = new(baseline.Plan.Initializations, baseline.Plan.OutputSpaceId,
            baseline.Plan.AddressSpaces, [.. baseline.Plan.OrderedOperations, .. pastes]);
        return CompiledComposition.CreateV2(plan, baseline.V2Details);
    }
}

