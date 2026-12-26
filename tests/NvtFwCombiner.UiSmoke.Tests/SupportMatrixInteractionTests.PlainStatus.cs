using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.UiSmoke.Tests.ReportControlTestHost;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class SupportMatrixInteractionTests
{
    /// <summary>Typed routes expose plain localized statuses until keyboard disclosure is enabled.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PlainMatrixHidesInternalDetailsAndRestoresThemWithKeyboard(bool chinese)
    {
        using var workspace = TempWorkspace.Create("support-matrix-plain-status");
        PresentationHostServices services = await CreateMatrixServicesAsync(workspace, PlainMatrixResult());
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            services, ShellPreferenceSnapshot.Default);
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            // The diagnostics stage refreshes an open Settings page and rebuilds the matrix cells.
            await window.StartupWork.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
            var shell = (MainWindowViewModel)window.DataContext!;
            shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
            shell.SelectedTheme = chinese ? "Dark" : "Light";
            shell.OpenSettingsCommand.Execute(null);
            shell.Settings.SelectSectionCommand.Execute(SettingsSection.SupportMatrix);
            Render();
            StackPanel page = MatrixPage(window);
            SupportMatrixPresentationViewModel matrix = shell.Settings.SupportMatrix;
            ToggleSwitch toggle = Assert.Single(page.GetVisualDescendants().OfType<ToggleSwitch>());
            Assert.False(matrix.ShowDeveloperDetails);
            Assert.False(toggle.IsChecked);
            Assert.Equal(chinese ? "開發者資訊" : "Developer details", AutomationProperties.GetName(toggle));
            Assert.Contains(page.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Text == (chinese ? "開發者資訊" : "Developer details"));
            string available = chinese ? "可用" : "Available";
            string experimental = chinese ? "實驗中" : "Experimental";
            Assert.Equal(
                [available, experimental, available, available, experimental, "—", "—", "—", "—", "—", "—", "—"],
                matrix.IcRows.SelectMany(static row => row.Cells).Select(static cell => cell.StatusLabel));
            AssertPlainMatrixSurface(page);
            Assert.DoesNotContain(matrix.SourceHash, SurfaceText(page), StringComparison.Ordinal);

            Border[] cells = [.. page.GetVisualDescendants().OfType<Border>()
                .Where(static control => control.Classes.Contains("supportMatrixCell"))];
            Assert.Equal(12, cells.Length);
            foreach (Border cell in cells)
            {
                SupportMatrixCellViewModel model = Assert.IsType<SupportMatrixCellViewModel>(cell.DataContext);
                Assert.Null(model.DeveloperDetails);
                Assert.Equal($"{model.IcId}, {model.WorkflowLabel}: {model.StatusLabel}.", AutomationProperties.GetName(cell));
                Assert.Equal(AutomationProperties.GetName(cell), AutomationProperties.GetHelpText(cell));
                Assert.Equal(model.StatusLabel,
                    Assert.Single(cell.GetVisualDescendants().OfType<TextBlock>(), static text => text.IsEffectivelyVisible).Text);
                cell.BringIntoView();
                Render();
                Assert.True(cell.Focus(NavigationMethod.Tab));
                Render();
                Assert.True(ToolTip.GetIsOpen(cell));
                ToolTip tooltip = Assert.IsType<ToolTip>(ToolTip.GetTip(cell));
                AssertPlainMatrixSurface(tooltip);
                Assert.Contains(tooltip.GetVisualDescendants().OfType<TextBlock>(),
                    text => text.IsEffectivelyVisible && text.Text == model.AccessibleLabel);
                ToolTip.SetIsOpen(cell, false);
            }

            // This grouped Standard Merge cell has both direct and missing evidence.
            SupportMatrixCellViewModel grouped = matrix.IcRows[1].Cells[0];
            Assert.Equal(2, grouped.Routes.Count);
            Assert.Equal(experimental, grouped.StatusLabel);
            ToggleDeveloperDetails(window, toggle);
            Assert.True(matrix.ShowDeveloperDetails);
            Assert.Equal(chinese ? "部分未驗證" : "Some unverified", grouped.StatusLabel);
            Assert.Contains("policy-id-publication", grouped.AccessibleDetail, StringComparison.Ordinal);
            Assert.Contains("source-reference-evidence", grouped.AccessibleDetail, StringComparison.Ordinal);
            Assert.Contains(matrix.Text.SupportMatrixSubtitle, SurfaceText(page), StringComparison.Ordinal);
            Assert.Contains(matrix.Text.SupportMatrixReviewedEvidenceLabel, SurfaceText(page), StringComparison.Ordinal);
            Assert.Contains(matrix.CatalogVersion, SurfaceText(page), StringComparison.Ordinal);
            Border groupedControl = Assert.Single(cells, cell => ReferenceEquals(cell.DataContext, grouped));
            groupedControl.BringIntoView();
            Render();
            Assert.True(groupedControl.Focus(NavigationMethod.Tab));
            Render();
            ToolTip developerTooltip = Assert.IsType<ToolTip>(ToolTip.GetTip(groupedControl));
            string developerText = SurfaceText(developerTooltip);
            foreach (SupportMatrixRowViewModel route in grouped.Routes)
            {
                Assert.Contains(route.DecisionSummary, developerText, StringComparison.Ordinal);
                Assert.Contains(route.ProvenanceDetail, developerText, StringComparison.Ordinal);
                Assert.Contains(route.MapVariant, developerText, StringComparison.Ordinal);
            }
            Assert.Equal(grouped.AccessibleDetail, AutomationProperties.GetHelpText(groupedControl));
            ToolTip.SetIsOpen(groupedControl, false);
            Expander catalog = Assert.Single(page.GetVisualDescendants().OfType<Expander>());
            catalog.IsExpanded = true;
            Render();
            Assert.Contains(matrix.SourceHash, SurfaceText(page), StringComparison.Ordinal);
            Assert.Contains(matrix.ResolutionToken, SurfaceText(page), StringComparison.Ordinal);

            ToggleDeveloperDetails(window, toggle);
            Assert.False(matrix.ShowDeveloperDetails);
            AssertPlainMatrixSurface(page);
            Assert.DoesNotContain(matrix.SourceHash, SurfaceText(page), StringComparison.Ordinal);
            Assert.Equal(experimental, grouped.StatusLabel);
            groupedControl.BringIntoView();
            Render();
            Assert.True(groupedControl.Focus(NavigationMethod.Tab));
            Render();
            AssertPlainMatrixSurface(Assert.IsType<ToolTip>(ToolTip.GetTip(groupedControl)));
            Assert.DoesNotContain("policy-id-", AutomationProperties.GetHelpText(groupedControl), StringComparison.Ordinal);
            Assert.False(new SupportMatrixPresentationViewModel(new MatrixQuery(PlainMatrixResult())).ShowDeveloperDetails);
        }
        finally
        {
            await CloseAndFlushAsync(window);
        }
    }

    /// <summary>Catalog notices keep reload issue codes on hover in either display mode.</summary>
    [AvaloniaTheory]
    [InlineData(CanonicalSupportMatrixCatalogState.Loading, "Loading Support Matrix")]
    [InlineData(CanonicalSupportMatrixCatalogState.Current, "The Support Matrix is empty.")]
    [InlineData(CanonicalSupportMatrixCatalogState.ColdStartBlocked, "The Support Matrix is unavailable.")]
    [InlineData(CanonicalSupportMatrixCatalogState.LastKnownGood, "The Support Matrix could not be refreshed.")]
    public async Task CatalogNoticeTechnicalCodesStayOnHover(
        CanonicalSupportMatrixCatalogState state, string title)
    {
        using var workspace = TempWorkspace.Create("support-matrix-notices");
        var issue = new CapabilityCatalogIssue(CapabilityCatalogIssueCodes.SourceUnavailable, "Test reload failed.");
        CanonicalSupportMatrixQueryResult result = state switch
        {
            CanonicalSupportMatrixCatalogState.Loading => CanonicalSupportMatrixQueryResult.Loading(),
            CanonicalSupportMatrixCatalogState.ColdStartBlocked => new(state, null, [issue]),
            CanonicalSupportMatrixCatalogState.LastKnownGood => new(state, PlainMatrixResult().Matrix, [issue]),
            CanonicalSupportMatrixCatalogState.Current => new(state, MatrixSnapshot([])),
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
        };
        PresentationHostServices services = await CreateMatrixServicesAsync(workspace, result);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            services, ShellPreferenceSnapshot.Default);
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            var shell = (MainWindowViewModel)window.DataContext!;
            shell.SelectedLanguage = "English";
            shell.OpenSettingsCommand.Execute(null);
            shell.Settings.SelectSectionCommand.Execute(SettingsSection.SupportMatrix);
            Render();
            StackPanel page = MatrixPage(window);
            SupportMatrixPresentationViewModel matrix = shell.Settings.SupportMatrix;
            Assert.Equal(title, matrix.StatusNotice!.Title);
            Assert.False(matrix.StatusNotice.HasTechnicalDetail);
            Assert.Contains(title, SurfaceText(page), StringComparison.Ordinal);
            Assert.DoesNotContain(issue.Code, SurfaceText(page), StringComparison.Ordinal);
            Assert.DoesNotContain(issue.Code, matrix.StatusNotice.AccessibleLabel, StringComparison.Ordinal);
            string detail = matrix.StatusNotice.Detail;
            ToggleSwitch toggle = Assert.Single(page.GetVisualDescendants().OfType<ToggleSwitch>());
            ToggleDeveloperDetails(window, toggle);
            Assert.Equal(title, matrix.StatusNotice.Title);
            Assert.Equal(detail, matrix.StatusNotice.Detail);
            bool hasCode = state is CanonicalSupportMatrixCatalogState.ColdStartBlocked or
                CanonicalSupportMatrixCatalogState.LastKnownGood;
            Assert.False(matrix.StatusNotice.HasTechnicalDetail);
            if (hasCode)
            {
                Assert.Equal(issue.Code, matrix.StatusTechnicalDetail);
                ContentControl noticeControl = Assert.Single(page.GetVisualDescendants().OfType<ContentControl>(),
                    control => ReferenceEquals(control.Content, matrix.StatusNotice));
                Assert.Equal(issue.Code, ToolTip.GetTip(noticeControl));
                Assert.DoesNotContain(issue.Code, SurfaceText(page), StringComparison.Ordinal);
                Assert.DoesNotContain(issue.Code, matrix.StatusNotice.AccessibleLabel, StringComparison.Ordinal);
            }

            ToggleDeveloperDetails(window, toggle);
            Assert.Contains(title, SurfaceText(page), StringComparison.Ordinal);
            Assert.DoesNotContain(issue.Code, SurfaceText(page), StringComparison.Ordinal);
            Assert.DoesNotContain(issue.Code, matrix.StatusNotice.AccessibleLabel, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAndFlushAsync(window);
        }
    }

    private static StackPanel MatrixPage(Window window)
    {
        return Assert.Single(window.GetVisualDescendants().OfType<StackPanel>(), static control => control.Name == "SupportMatrixPage");
    }

    private static void ToggleDeveloperDetails(Window window, ToggleSwitch toggle)
    {
        toggle.BringIntoView();
        Render();
        Assert.True(toggle.Focus(NavigationMethod.Tab));
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        Render();
    }

    private static string SurfaceText(Control root)
    {
        return string.Join(" ", root.GetVisualDescendants().OfType<Control>().Prepend(root).SelectMany(static control => new[]
        {
            (control as TextBlock)?.Text ?? string.Empty,
            (control as ContentControl)?.Content as string ?? string.Empty,
            AutomationProperties.GetName(control) ?? string.Empty,
            AutomationProperties.GetHelpText(control) ?? string.Empty,
        }));
    }

    private static void AssertPlainMatrixSurface(Control root)
    {
        string text = SurfaceText(root);
        foreach (string forbidden in new[]
        {
            "Publication", "Candidate", "Supported", "Execution", "Evidence", "Blocker", "Blocked",
            "fingerprint", "decision", "source-reference", "SHA-256", "resolution", "token",
            "DirectGolden", "ApprovedAlias", "SyntheticOracle", "ContractOnly", "Verified", "Not declared",
            "policy-id-", "source-hash-", "test-resolution", "catalog-version", "×", new string('a', 64),
            "發布", "執行", "證據", "阻擋", "指紋", "未宣告", "未驗證", "已驗證", "識別碼",
        })
        {
            Assert.DoesNotContain(forbidden, text, StringComparison.OrdinalIgnoreCase);
        }
    }
}
