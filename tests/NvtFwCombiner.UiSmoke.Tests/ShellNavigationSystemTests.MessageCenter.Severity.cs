// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ShellNavigationSystemTests
{
    /// <summary>Each current diagnostic is shown and filtered by its own severity, including its history record.</summary>
    [Fact]
    public async Task MessageCenterRowsAndFiltersFollowEachDiagnosticSeverity()
    {
        SequencedCatalog catalog = new(Result(CanonicalSupportMatrixCatalogState.ColdStartBlocked, null));
        var loader = new ExternalProcessorEnvironmentLoader(static (_, _) =>
            ValueTask.FromException<ExternalProcessorRuntimeEnvironment>(
                new InvalidDataException("invalid manifest")));
        var diagnostics = new SystemInformationService(
            "test", catalog, catalog, loader, new StubRuntimeProbe(), new StubClock());
        var text = ShellTextResources.For(ShellLanguage.English);
        var viewModel = new MessageCenterViewModel(
            () => text,
            diagnostics,
            loader,
            new CapturingDiagnosticsExporter(),
            new ReportPresentationViewModel(() => text, static () => { }),
            static _ => { });
        await viewModel.RefreshCommand.ExecuteAsync(null);
        const string Blocking = SystemDiagnosticCodes.CapabilityCatalogUnavailable;
        const string Warning = SystemDiagnosticCodes.ExternalProcessorEnvironmentUnavailable;

        Assert.True(Assert.Single(Rows(viewModel, Blocking)).IsError);
        Assert.True(Assert.Single(Rows(viewModel, Warning)).IsWarning);

        viewModel.ShowErrorActivityCommand.Execute(null);
        Assert.All(viewModel.ActivityItems, static row => Assert.True(row.IsError));
        _ = Assert.Single(Rows(viewModel, Blocking));
        Assert.Empty(Rows(viewModel, Warning));

        viewModel.ShowWarningActivityCommand.Execute(null);
        Assert.All(viewModel.ActivityItems, static row => Assert.True(row.IsWarning));
        _ = Assert.Single(Rows(viewModel, Warning));
        Assert.Empty(Rows(viewModel, Blocking));

        // Debug activity adds each activation record beside its current row; both keep the same severity.
        viewModel.ToggleDebugActivityCommand.Execute(null);
        viewModel.ShowErrorActivityCommand.Execute(null);
        Assert.Equal(2, Rows(viewModel, Blocking).Length);
        Assert.Empty(Rows(viewModel, Warning));
        viewModel.ShowWarningActivityCommand.Execute(null);
        Assert.Equal(2, Rows(viewModel, Warning).Length);
        Assert.Empty(Rows(viewModel, Blocking));

        static MessageCenterActivityItem[] Rows(MessageCenterViewModel viewModel, string code)
        {
            return [.. viewModel.ActivityItems.Where(row => row.ToolTip.StartsWith(code + ":", StringComparison.Ordinal))];
        }
    }
}
