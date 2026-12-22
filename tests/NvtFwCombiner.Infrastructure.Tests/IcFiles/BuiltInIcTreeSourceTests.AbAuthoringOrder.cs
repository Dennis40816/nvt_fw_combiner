// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Exercises AB declarations through the IC source with reordered publication selections.</summary>
public sealed partial class BuiltInIcTreeSourceTests
{
    /// <summary>A narrower first selection cannot lose the offered optional LDC member from authoring.</summary>
    [Fact]
    public void AbAuthoringKeepsClosedAuxiliaryMemberWhenNarrowSelectionComesFirst()
    {
        IcTreeResourceFixture fixture = new();
        IcBuiltInFirmwareSource baseline = new(fixture.Source());
        CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.AbMerge, "selector-free", "nt51951-ab-merge-1024k");
        CanonicalAbAuthoringDefinition expected = baseline.ReadAbAuthoringDefinition(identity).Require();
        IcFileSource publication = IcTreeResourceFixture.Success(baseline.Capture).Sources.First(file =>
            file.Path.StartsWith("catalog/", StringComparison.Ordinal) && file.Text.Contains(identity.RouteId, StringComparison.Ordinal));
        string text = publication.Text.Replace("\r\n", "\n", StringComparison.Ordinal);
        const string entry = "      -\n        file:";
        int first = text.IndexOf(entry, StringComparison.Ordinal);
        int second = text.IndexOf(entry, first + entry.Length, StringComparison.Ordinal);
        int third = text.IndexOf(entry, second + entry.Length, StringComparison.Ordinal);
        fixture.ReplaceAndResealTree(publication.Path, text[..first] + text[second..third] + text[first..second] + text[third..]);
        IcBuiltInFirmwareSource source = new(fixture.Source());

        CanonicalAbAuthoringDefinition actual = source.ReadAbAuthoringDefinition(identity).Require();

        Assert.EndsWith("@format=desay", source.Publication.FindDynamicPublication(identity)!.Value.Route.Publication.Selections[0].BindingId, StringComparison.Ordinal);
        Assert.Equal(expected.InputBindings, actual.InputBindings);
        Assert.Contains(actual.InputBindings, static binding => binding.SlotId == "ldc-input");
        Assert.Equal(["dp-ab-input", "ldc-input"], actual.SelectionGroupMemberSlotIds);
        Assert.Empty(actual.UnofferedAuxiliaryGroupMemberSlotIds);
        Assert.Equal(expected.TpAInputBinding, actual.TpAInputBinding);
        Assert.Equal(expected.TpBInputBinding, actual.TpBInputBinding);
    }
}
