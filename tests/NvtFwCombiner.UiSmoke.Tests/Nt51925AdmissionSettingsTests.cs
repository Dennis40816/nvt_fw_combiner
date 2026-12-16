using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Settings uses the exact selector admission rather than counting disclosed candidate rows.</summary>
public sealed class Nt51925AdmissionSettingsTests
{
    /// <summary>Disclosure rows cannot override the authorable selector's available-IC counts.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SettingsCountsMatchSelectorsWithAndWithoutNt51925Declarations(bool includeCandidate)
    {
        var catalog = new CanonicalCapabilityCatalog(CompositionHostServices.CreateCanonicalCapabilityCatalogSource());
        Assert.True(catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
        CapabilitySelectorPublication selector = catalog.GetCurrentSnapshot().SelectorPublication;
        CanonicalSupportMatrixSnapshot current = Assert.IsType<CanonicalSupportMatrixSnapshot>(catalog.Query().Matrix);
        CanonicalSupportMatrixRow[] rows = [.. current.Rows.Where(row => includeCandidate || row.Identity.IcId != "NT51925")];
        var matrix = new CanonicalSupportMatrixSnapshot(current.CatalogId, current.CatalogVersion,
            current.SourceSha256, current.ResolutionToken, rows, current.AuthoringSummary);
        var settings = new SettingsViewModel("test", new MatrixQuery(matrix),
            static () => ShellTextResources.For(ShellLanguage.English));

        settings.Refresh(ShellTextResources.For(ShellLanguage.English));

        Assert.Equal(includeCandidate ? 9 : 0, rows.Count(static row => row.Identity.IcId == "NT51925"));
        Assert.Contains("NT51925", selector.IcIds);
        Assert.Equal(new CapabilityCatalogSummary(11, 11, 11), selector.GetCatalogSummary());
        Assert.Equal(selector.GetCatalogSummary(), matrix.AuthoringSummary);
        Assert.Equal("11", settings.OverviewRows.Single(static row => row.Title == "IC catalog").Value);
        Assert.Equal("11 ICs", settings.OverviewRows.Single(static row => row.Title == "Standard Merge").Value);
        Assert.Equal("11 ICs", settings.CapabilityRows.Single().Value);
        Assert.Equal(11, selector.IcIds.Count(ic => selector.IsWorkflowAuthorable(ic, ExperienceIds.StandardMerge)));
        Assert.Equal(11, selector.IcIds.Count(ic => selector.IsWorkflowAuthorable(ic, ExperienceIds.CtrlRamReplace)));
    }

    private sealed class MatrixQuery(CanonicalSupportMatrixSnapshot matrix) : ICanonicalSupportMatrixQuery
    {
        public CanonicalSupportMatrixQueryResult Query()
        {
            return new(CanonicalSupportMatrixCatalogState.Current, matrix);
        }
    }
}

public sealed partial class ReplaceSurfaceCompatibilityTests
{
    /// <summary>Every FW/topology route is authorable without a route blocker and needs inputs before Build; promotion blockers stay in the profiles.</summary>
    [Theory]
    [InlineData("141", IcNumberSelectionTokens.SingleChip, "1-ic")]
    [InlineData("141", IcNumberSelectionTokens.Cascade, "2-plus-ic")]
    [InlineData("200", IcNumberSelectionTokens.SingleChip, "1-ic")]
    [InlineData("200", IcNumberSelectionTokens.Cascade, "2-plus-ic")]
    public void Nt51925CtrlRamReplaceSelectionIsAuthorableAndNeedsInputsBeforeBuild(string fw, string number, string countVariant)
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateProductViewModel();
        viewModel.ShowReplaceCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51925";
        viewModel.WorkflowSession.SelectedNumber = number;

        Assert.Contains("NT51925", viewModel.WorkflowSession.IcChoices);
        Assert.False(viewModel.Replace.CanBuildReplace);
        Assert.False(viewModel.Replace.BuildReplaceCommand.CanExecute(null));
        Assert.False(viewModel.Replace.BuildAvailability.IsAvailable);
        Assert.NotNull(viewModel.Replace.PrimaryBuildBlocker);
        Assert.True(viewModel.HasReplaceBuildBlocker);
        Assert.NotEmpty(viewModel.ReplaceBuildBlockerText);
        Assert.NotNull(viewModel.ReplaceBuildBlockerCard);
        viewModel.OpenSettingsCommand.Execute(null);
        SupportMatrixIcRowViewModel candidate = Assert.Single(viewModel.Settings.SupportMatrix.IcRows,
            static row => row.IcId == "NT51925");
        Assert.Equal(SupportMatrixCellStatus.ContractOnly,
            candidate.Cells.Single(static cell => cell.WorkflowLabel == "DP/CtrlRAM Replace").Status);
        SupportMatrixRowViewModel[] routes = [.. viewModel.Settings.SupportMatrix.Rows.Where(row =>
            row.IcId == "NT51925" && row.WorkflowId == ExperienceIds.CtrlRamReplace &&
            row.IcCountLabel == ShellTextResources.SupportMatrixIcCountValue(countVariant) && row.MapVariant.Contains($"fw{fw}", StringComparison.Ordinal))];
        Assert.Equal(2, routes.Length);
        Assert.All(routes, static row =>
        {
            Assert.True(row.IsAuthoringAvailable);
            // Profile promotion blockers stay in the profiles; the matrix lists only route blockers.
            Assert.False(row.HasBlocker);
            Assert.Equal("Candidate", row.PublicationLabel);
            Assert.Equal(CapabilityEvidenceStatus.ContractOnly, row.EvidenceStatus);
        });
    }
}
