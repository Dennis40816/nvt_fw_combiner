using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Application.Tests.Capabilities;

/// <summary>Auxiliary declarations share the existing AB semantic admission contract.</summary>
public sealed partial class CanonicalCapabilityCatalogTests
{
    /// <summary>Auxiliary membership preserves the same semantic bounds without becoming a DP mode member.</summary>
    [Fact]
    public void AbAuxiliaryDeclarationMatchesTheExistingSemanticContract()
    {
        (CanonicalCapabilityCatalog _, ResolvedCapabilityRoute route) = AbDeclarationCatalog();
        CanonicalAbAuthoringDefinition source = AbDeclaration("none");
        string[] auxiliary = ["input-a"];
        CanonicalAbAuthoringDefinition declaration = new(source.ProfileId, source.ProfileVersion,
            source.BundleContentHash, source.Family, source.InputBindings, null, null, [],
            auxiliaryGroupMemberSlotIds: auxiliary);

        auxiliary[0] = "changed";

        Assert.True(declaration.Matches(route));
        Assert.Empty(declaration.SelectionGroupMemberSlotIds);
        Assert.Equal("input-a", Assert.Single(declaration.AuxiliaryGroupMemberSlotIds));
        Assert.Empty(declaration.UnofferedAuxiliaryGroupMemberSlotIds);
        Assert.Equal(source.InputBindings, declaration.InputBindings);
    }

    /// <summary>An auxiliary declaration cannot add an unadmitted semantic member.</summary>
    [Fact]
    public void AbAuxiliaryDeclarationCannotWidenThePublishedSemanticContract()
    {
        (CanonicalCapabilityCatalog _, ResolvedCapabilityRoute route) = AbDeclarationCatalog();
        CanonicalAbAuthoringDefinition source = AbDeclaration("none");
        CanonicalAbAuthoringDefinition declaration = new(source.ProfileId, source.ProfileVersion,
            source.BundleContentHash, source.Family, source.InputBindings, null, null, ["input-a"],
            auxiliaryGroupMemberSlotIds: ["input-b"]);

        Assert.False(declaration.Matches(route));
    }

    /// <summary>Optional members must be offered bindings and cannot also belong to the DP or unoffered group.</summary>
    [Theory]
    [InlineData("duplicate")]
    [InlineData("dp")]
    [InlineData("unoffered")]
    [InlineData("unknown")]
    public void AbAuxiliaryDeclarationRejectsAmbiguousMembership(string mutation)
    {
        ArgumentNullException.ThrowIfNull(mutation);
        CanonicalAbAuthoringDefinition source = AbDeclaration("none");
        string[] auxiliary = mutation switch
        {
            "duplicate" => ["input-b", "input-b"],
            "dp" => ["input-a"],
            "unoffered" => ["hidden"],
            _ => ["unknown"],
        };
        CompiledAuthoringInputBinding[] bindings = [.. source.InputBindings];
        string[] unoffered = mutation == "unoffered" ? ["hidden"] : [];

        _ = Assert.Throws<ArgumentException>(() => new CanonicalAbAuthoringDefinition(source.ProfileId,
            source.ProfileVersion, source.BundleContentHash, source.Family, bindings, null, null,
            ["input-a"], unoffered, auxiliary));
    }
}
