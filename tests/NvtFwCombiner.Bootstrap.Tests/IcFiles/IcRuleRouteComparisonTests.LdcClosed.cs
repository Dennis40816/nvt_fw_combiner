// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks closed publication through the actual IC source and compiler owners.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {

        /// <summary>No-LDC publication retains DP/TP admission and exactly the approved overlay plan differences.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout, 0x80000)]
        [InlineData(LdcStandard1024Layout, 0x100000)]
        public void ClosedLdcStandardPublicationAcceptsTheOriginalInputs(string layout, int length)
        {
            ArgumentNullException.ThrowIfNull(layout);
            CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.StandardMerge, "selector-free", layout);
            IcBuiltInFirmwareRouteCompilation compiler = new(Comparison.Products.DynamicSource);

            CanonicalCompiledRoute published = compiler.CompileMapBoundPublication(identity, length, [],
                ["dp-input", "tp-input"], layout, null, declarationOnly: true).Require();
            (IcRuleSelection _, IcRuleCompileRequest request) = Comparison.LdcCase(layout, false);
            CompiledInputContract contract = published.Composition.V2Details.InputContract;

            Assert.Equal(["dp-input", "tp-input"], contract.Slots.Select(static slot => slot.SlotId).Order(StringComparer.Ordinal));
            Assert.DoesNotContain(contract.SpaceBindings, static binding => binding.SlotId == "ldc-input");
            CompiledInputSelectionGroup group = Assert.Single(contract.SelectionGroups);
            Assert.Equal("ldc-selection", group.GroupId);
            Assert.Equal(0, group.MinimumSelected);
            Assert.Empty(group.SelectedSlotIds);
            Assert.DoesNotContain(request.Inputs, static input => input.SlotId == "ldc-input");
        }

        /// <summary>The closed 1024k AB Merge publication neither offers nor requires an LDC input.</summary>
        [Fact]
        public void ClosedLdcAbMergePublicationKeepsOnlyTheDpAbAndTpInputs()
        {
            const string layout = "nt51951-ab-merge-1024k";
            CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.AbMerge, "selector-free", layout);
            IcBuiltInFirmwareRouteCompilation compiler = new(Comparison.Products.DynamicSource);

            CompiledInputContract contract = compiler.CompileMapBoundPublication(identity, 0x100000, [],
                ["dp-ab-input", "tp-a-input", "tp-b-input"], layout, null, declarationOnly: true).Require()
                .Composition.V2Details.InputContract;

            Assert.Equal(["dp-ab-input", "tp-a-input", "tp-b-input"],
                contract.Slots.Select(static slot => slot.SlotId).Order(StringComparer.Ordinal));
            Assert.DoesNotContain(contract.SpaceBindings, static binding => binding.SlotId == "ldc-input");
            Assert.All(contract.SelectionGroups, static group => Assert.DoesNotContain("ldc-input", group.SelectedSlotIds));
            Assert.All(contract.SelectionGroups.Where(static group => group.GroupId == "ldc-selection"),
                static group => Assert.Equal(0, group.MinimumSelected));
        }

    }
}
