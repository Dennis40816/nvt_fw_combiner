using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ShellNavigationSystemTests
{
    /// <summary>The fallback warning localizes repair/restart guidance without suggesting a re-selection on Reload.</summary>
    [Fact]
    public void PrebuiltFallbackWarningHasLocalizedRepairAndRestartGuidance()
    {
        var diagnostic = new ActionableSystemDiagnostic(SystemDiagnosticCodes.PrebuiltCatalogUnused,
            SystemDiagnosticCategory.CapabilityCatalog, SystemDiagnosticSeverity.Warning,
            "JSON admission is in use.", "Repair the package and restart.");
        ShellTextResources english = ShellTextResources.For(ShellLanguage.English);
        ShellTextResources chinese = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        // Both exact messages fail against the old JSON-heavy copy; the existing action checks still pass.
        Assert.Equal("The prebuilt catalog is unused. Repair or reinstall the package, then restart the app.", english.GetSystemDiagnosticMessage(diagnostic));
        Assert.Empty(ShellTextResources.GetSystemDiagnosticAction(diagnostic));
        Assert.Equal("未使用預建目錄。請修復或重新安裝套件，再重新啟動應用程式。", chinese.GetSystemDiagnosticMessage(diagnostic));
        Assert.Empty(ShellTextResources.GetSystemDiagnosticAction(diagnostic));
    }

    /// <summary>Important events are the default; Debug explicitly reveals user operations.</summary>
    [Fact]
    public void ActivityHistoryUsesTwoDisclosureLevels()
    {
        StubCatalog catalog = new();
        SystemInformationService diagnostics = new(
            "0.10.6-test",
            catalog,
            catalog,
            CreateExternalEnvironmentLoader(),
            new StubRuntimeProbe(),
            new StubClock());
        var text = ShellTextResources.For(ShellLanguage.English);
        var viewModel = new MessageCenterViewModel(
            () => text,
            diagnostics,
            CreateExternalEnvironmentLoader(),
            new CapturingDiagnosticsExporter(),
            new ReportPresentationViewModel(() => text, static () => { }),
            static _ => { });
        diagnostics.RecordActivity(new SystemActivityDraft(
            SystemActivityCodes.UserNavigated,
            SystemActivityImportance.Debug,
            SystemActivityCategory.Navigation,
            SystemActivitySeverity.Information,
            "Merge"));
        diagnostics.RecordActivity(new SystemActivityDraft(
            SystemActivityCodes.StartupReady,
            SystemActivityImportance.Debug,
            SystemActivityCategory.Session,
            SystemActivitySeverity.Success,
            "1250",
            "managed-entry-to-required-ready"));
        viewModel.NotifyActivityChanged();

        Assert.DoesNotContain(viewModel.ActivityItems, item => item.Title == "Page changed");
        Assert.DoesNotContain(viewModel.ActivityItems, item => item.Title == "Application ready");
        Assert.All(viewModel.ActivityItems, item =>
        {
            Assert.Empty(item.Category);
            Assert.Empty(item.Detail);
        });
        Assert.Empty(viewModel.SessionActivitySummary);

        viewModel.ToggleDebugActivityCommand.Execute(null);
        MessageCenterActivityItem startup = Assert.Single(viewModel.ActivityItems,
            item => item.Title == "Application ready");
        Assert.Equal("Startup time: 1,250 ms", startup.Detail);

        Assert.Contains(viewModel.ActivityItems, item => item.Title == "Page changed");
        Assert.Contains("events", viewModel.SessionActivitySummary, StringComparison.Ordinal);

        text = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        viewModel.ApplyLanguageChanged();
        startup = Assert.Single(viewModel.ActivityItems, item => item.Title == "應用程式已就緒");
        Assert.Equal("啟動時間：1,250 毫秒", startup.Detail);
    }
}
