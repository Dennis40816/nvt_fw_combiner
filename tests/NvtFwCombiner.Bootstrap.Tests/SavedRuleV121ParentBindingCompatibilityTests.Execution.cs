// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Invalid earlier-publication registrations cannot reach General Replace compilation.</summary>
public sealed partial class SavedRuleV121ParentBindingCompatibilityTests
{
    /// <summary>Compilation refuses an altered earlier parent without relying on draft admission.</summary>
    [Theory]
    [InlineData("profileContentHash")]
    [InlineData("familyContentHash")]
    public void CompilationRejectsEarlierParentWithChangedFirmwareHash(string field)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        JsonObject rule = EarlierReplaceRule();
        JsonObject parent = Assert.IsType<JsonObject>(rule["parentBinding"]);
        parent[field] = ChangedIdentityValue(field, parent[field]!.GetValue<string>());
        SavedRulePublishedParent[] earlier = [new("1.2.1", ReadIdentity(rule).Parent)];
        GeneralReplaceV2Registration current = ReplaceRegistration;
        GeneralReplaceV2Registration invalid = new(
            current.IcId, current.ProfileId, current.ProfileVersion, current.Bundle, earlier);
        AddressSpace[] sourceSpaces = [new("source-bin", 2, AddressSpaceMutability.Immutable)];
        ExplicitMapping[] mappings =
        [
            new(
                "dp-map",
                sequence: 100,
                ExplicitMappingOperationKind.ReplaceRange,
                "source-bin",
                new ByteRange(0, 2),
                CompositionAddressSpaceIds.OutputImage,
                new ByteRange(0x3E020, 2),
                OverlapPolicy.Reject,
                alignment: 1,
                reason: "Synthetic General Replace registration validation mapping."),
        ];
        V2CompositionPlanCompileResult valid = current.Compile(0x40000, sourceSpaces, mappings);
        Assert.Empty(valid.Issues);
        Assert.NotNull(valid.CompiledComposition);

        SavedRuleParentRegistrationException failure =
            Assert.Throws<SavedRuleParentRegistrationException>(() =>
            {
                _ = invalid.Compile(0x40000, sourceSpaces, mappings);
            });

        Assert.Equal("saved-rule.parent-registration.invalid", failure.Code);
    }
}
