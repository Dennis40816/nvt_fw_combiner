using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Convergence tests for stable workbench catalog and profile projections.</summary>
public sealed class WorkbenchCatalogProjectionTests
{
    /// <summary>Workbench IC and selector projections preserve catalog order, defaults, and display choices.</summary>
    [Fact]
    public void IcCatalogProjectionPreservesSelectableRowsAndChoices()
    {
        IReadOnlyList<string> icIds = BootstrapTestHost.Canonical.Projection.GetIcIds();

        Assert.Equal(12, icIds.Count);
        Assert.Equal(icIds.Order(StringComparer.Ordinal), icIds);
        Assert.Equal("NT51950", BootstrapTestHost.Canonical.Projection.DefaultIcId);
        Assert.Equal(
            BootstrapTestHost.Canonical.Projection.GetNumberSelectionChoices("NT51926"),
            BootstrapTestHost.Canonical.Projection.GetNumberSelectionChoices("51926"));
        foreach (string icId in icIds)
        {
            IReadOnlyList<LegacyCombinerPostbuildProfile> profiles = LegacyCombinerPostbuildCatalog.GetProfiles(icId);
            Assert.Equal(
                IcNumberChoicePolicy.GetNumberSelectionChoices(profiles).Select(static choice => (
                    choice.Token,
                    choice.DisplayLabel)),
                BootstrapTestHost.Canonical.Projection.GetNumberSelectionChoices(icId).Select(static choice => (
                    choice.Token,
                    choice.DisplayLabel)));
        }
    }

    /// <summary>Public catalog projections cannot mutate the cached selectable IC or number choices.</summary>
    [Fact]
    public void CatalogProjectionsRejectMutation()
    {
        IReadOnlyList<string> supportedIcIds = BootstrapTestHost.Canonical.Projection.GetIcIds();
        IReadOnlyList<CapabilityNumberChoice> numberChoices =
            BootstrapTestHost.Canonical.Projection.GetNumberSelectionChoices("NT51950");
        string originalIcId = supportedIcIds[0];
        CapabilityNumberChoice originalNumberChoice = numberChoices[0];

        var mutableIcIds = (IList<string>)supportedIcIds;
        var mutableNumberChoices = (IList<CapabilityNumberChoice>)numberChoices;
        Assert.True(mutableIcIds.IsReadOnly);
        Assert.True(mutableNumberChoices.IsReadOnly);
        _ = Assert.Throws<NotSupportedException>(() => mutableIcIds[0] = "NT00000");
        _ = Assert.Throws<NotSupportedException>(() =>
            mutableNumberChoices[0] = new CapabilityNumberChoice("invalid", "Invalid"));

        Assert.Equal(originalIcId, BootstrapTestHost.Canonical.Projection.GetIcIds()[0]);
        Assert.Equal(
            originalNumberChoice,
            BootstrapTestHost.Canonical.Projection.GetNumberSelectionChoices("NT51950")[0]);
    }

    /// <summary>Retired ICs are absent from every production selector and compiled profile summary.</summary>
    [Theory]
    [InlineData("NT51920")]
    [InlineData("NT51930")]
    [InlineData("NT51931")]
    public void RetiredIcIdsAreNotProjectedByWorkbenchCatalogs(string icId)
    {
        Assert.DoesNotContain(icId, BootstrapTestHost.Canonical.Projection.GetIcIds());
        Assert.DoesNotContain(
            BootstrapTestHost.Canonical.Projection.GetStandardMergeProfileSummaries(),
            summary => StringComparer.Ordinal.Equals(summary.IcId, icId));
        Assert.DoesNotContain(
            BootstrapTestHost.Canonical.Projection.GetAbMergeProfileSummaries(),
            summary => StringComparer.Ordinal.Equals(summary.IcId, icId));
    }

    /// <summary>Replace summaries expose only manifest-pinned V2 runtime profiles.</summary>
    [Fact]
    public void ProfileSummariesExcludeSyntheticCompilerFixtures()
    {
        IReadOnlyList<CapabilityProfileSummary> standardSummaries =
            BootstrapTestHost.Canonical.Projection.GetStandardMergeProfileSummaries();
        IReadOnlyList<CapabilityProfileSummary> replaceSummaries =
            BootstrapTestHost.Canonical.Projection.GetAbMergeProfileSummaries();
        AssertStandardMergeProfileSummaries(standardSummaries);
        Assert.NotEmpty(replaceSummaries);
        Assert.All(replaceSummaries, static summary => Assert.True(summary.CompileSucceeded));
        Assert.DoesNotContain(replaceSummaries, static summary => summary.IcId == "NT-SYNTHETIC");

        CapabilityCatalogSummary settings = BootstrapTestHost.Canonical.Projection.GetCatalogSummary();
        Assert.Equal(12, settings.CatalogIcCount);
        Assert.Equal(standardSummaries.Count, settings.StandardMergeProfileCount);
        Assert.Equal(11, settings.CtrlRamReplaceAvailableIcCount);
    }

    private static void AssertStandardMergeProfileSummaries(
        IReadOnlyList<CapabilityProfileSummary> summaries)
    {
        Assert.Equal(
            [
                "NT51917", "NT51919", "NT51923", "NT51925", "NT51926", "NT51927", "NT51928",
                "NT51928BT", "NT51929", "NT51932", "NT51950", "NT51951",
            ],
            summaries.Select(static summary => summary.IcId).Order(StringComparer.Ordinal));

        foreach (CapabilityProfileSummary summary in summaries)
        {
            long? dpLength = summary.IcId switch
            {
                "NT51928BT" or "NT51950" => 0x40000,
                "NT51951" => 0x80000,
                _ => null,
            };
            (bool compiled, CompiledComposition? composition, IReadOnlyList<CompositionIssue> issues) =
                CompileSummary(summary.IcId, dpLength);
            Assert.True(compiled,
                string.Join(Environment.NewLine, issues.Select(static issue => $"{issue.Code}: {issue.Message}")));
            Assert.NotNull(composition);

            Assert.True(summary.DeclarationReady);
            Assert.Equal(summary.IcId is not ("NT51925" or "NT51950" or "NT51951"),
                summary.CompileSucceeded);
            Assert.Empty(summary.IssueCodes);
            Assert.Equal(composition.V2Details.ProfileId, summary.ProfileId);
            Assert.Equal(composition.V2Details.CompositionKind, summary.CompositionKind);
            Assert.Equal(composition.Plan.RequiredInputAddressSpaceIds, summary.RequiredInputAddressSpaceIds);
            Assert.Equal(composition.V2Details.OutputNamingRequirement.FileNameTemplate, summary.DefaultOutputFileName);
            Assert.Equal(composition.V2Details.IcNumberInputMode, summary.IcNumberInputMode);
        }
    }

    private static (bool Compiled, CompiledComposition? Composition, IReadOnlyList<CompositionIssue> Issues) CompileSummary(
        string icId, long? dpLength)
    {
        if (icId == "NT51925")
        {
            bool versionCompiled = BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(icId,
                Nt51925VersionSelectionTests.CreateTp(2, 0, 0), ["tp-input", "dp-input"],
                out CompiledComposition? versionComposition, out _, out IReadOnlyList<CompositionIssue> versionIssues);
            return (versionCompiled, versionComposition, versionIssues);
        }

        bool compiled = BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(
            icId, dpLength, selectedInputSlotIds: null, out CompiledComposition? composition, out _, out IReadOnlyList<CompositionIssue> issues);
        return (compiled, composition, issues);
    }

}
