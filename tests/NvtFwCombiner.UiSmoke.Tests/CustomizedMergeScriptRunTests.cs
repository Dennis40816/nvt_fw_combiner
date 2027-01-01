using System.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises Customized Merge consent through the existing dialog and production script host.</summary>
public sealed partial class CustomizedMergeScriptRunTests
{
    /// <summary>Three expanded script rows leave the entire Vendor section above consent at 1280 by 900.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ThreeExpandedScriptsKeepVendorAboveConsent(bool dark, bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-vendor-layout");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace, scriptCount: 3);
        shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            width: 1280, height: 900, dark: dark, chinese: chinese);
        ContentControl container = host.Window.FindControl<ContentControl>("OutputDeliveryConfirmationModalHost")!;
        container.Content = shell.OutputDelivery;
        container.IsVisible = true;
        shell.OutputDelivery.AreScriptDetailsExpanded = true;
        host.Render();
        OutputDeliveryConfirmationModal modal = Assert.Single(container.GetVisualDescendants().OfType<OutputDeliveryConfirmationModal>());
        ScrollViewer viewport = modal.FindControl<ScrollViewer>("BuildSettingsViewport")!;
        Control vendor = modal.FindControl<VendorOptionsSection>("VendorSection")!;
        Control consent = modal.FindControl<Control>("ScriptConsentSection")!;
        Assert.True(vendor.IsEffectivelyVisible);
        Assert.True(host.Bounds(vendor).Bottom <= host.Bounds(viewport).Bottom,
            $"Vendor bottom {host.Bounds(vendor).Bottom} exceeds settings viewport {host.Bounds(viewport).Bottom}");
        Assert.True(host.Bounds(vendor).Bottom <= host.Bounds(consent).Top);
        Assert.Equal(0, viewport.Offset.Y);
    }

    /// <summary>Explicit dialog consent runs the configured script after mappings and publishes its complete output.</summary>
    [AvaloniaFact]
    public async Task SameLengthScriptPublishesWithoutLengthConfirmation()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-build-consent");
        (MainWindowViewModel shell, CompositionHostServices host) = await CreateAsync(workspace);
        int lengthConfirmations = 0;
        shell.OutputDelivery.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(OutputDeliveryConfirmationViewModel.IsScriptLengthConfirmation) &&
                shell.OutputDelivery.IsScriptLengthConfirmation) { lengthConfirmations++; }
        };
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputDeliveryConfirmationModal modal = new() { DataContext = shell.OutputDelivery };
        Assert.True(shell.OutputDelivery.HasScripts);
        Assert.Equal("example.ps1", Assert.Single(shell.OutputDelivery.ScriptRows).Identity.Name);
        modal.FindControl<CheckBox>("ScriptConsentToggle")!.IsChecked = true;
        Assert.True(shell.OutputDelivery.ScriptsConsented);

        await shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));

        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.Reports.LoadedReportJson);
        Assert.True(File.Exists(workspace.PathFor("ran")));
        Assert.Equal<byte>([0xFF, 0xFF, 0xFF, 0xFF, 0x55, 2, 3, 4], File.ReadAllBytes(workspace.PathFor("output.bin")));
        Assert.Equal<byte>([1, 2, 3, 4], File.ReadAllBytes(workspace.PathFor("source.bin")));
        Assert.False(Assert.Single((await SnapshotAsync(host)).Entries).Approved);
        Assert.Equal(0, lengthConfirmations);
    }

    /// <summary>Only the checked global runs after consent.</summary>
    [AvaloniaFact]
    public async Task SkippingOneGlobalRunsOnlyTheOther()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-build-partial");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace, scriptCount: 2);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        shell.OutputDelivery.ScriptRows[0].IsRun = false;
        shell.OutputDelivery.ScriptsConsented = true;

        await shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));

        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.Reports.LoadedReportJson);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        Assert.True(File.Exists(workspace.PathFor("ran-2")));
        Assert.Equal<byte>([0xFF, 0xFF, 0xFF, 0xFF, 0x55, 2, 3, 4], File.ReadAllBytes(workspace.PathFor("output.bin")));
    }

    /// <summary>Consent covers only the current selection.</summary>
    [AvaloniaFact]
    public async Task ChangingSelectionRequiresFreshConsent()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-build-reconsent");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace, scriptCount: 2);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputDeliveryConfirmationViewModel dialog = shell.OutputDelivery;
        dialog.ScriptsConsented = true;
        dialog.ScriptRows[0].IsRun = false;
        Assert.False(dialog.ScriptsConsented);
        Assert.False(dialog.CanConfirm);
        dialog.ScriptsConsented = true;
        Assert.True(dialog.CanConfirm);
    }

    /// <summary>Skipping every global publishes the original mapping without consent.</summary>
    [AvaloniaFact]
    public async Task SkippingAllGlobalsPublishesUnmodifiedMapping()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-build-skip-all");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace, scriptCount: 2);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        foreach (ScriptRunRow row in shell.OutputDelivery.ScriptRows) { row.IsRun = false; }
        Assert.False(shell.OutputDelivery.ScriptsConsented);
        Assert.True(shell.OutputDelivery.CanConfirm);

        await shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));

        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.Reports.LoadedReportJson);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        Assert.False(File.Exists(workspace.PathFor("ran-2")));
        Assert.Equal<byte>([0xFF, 0xFF, 0xFF, 0xFF, 1, 2, 3, 4], File.ReadAllBytes(workspace.PathFor("output.bin")));
    }

    /// <summary>Reopening Build after cancellation selects every global again.</summary>
    [AvaloniaFact]
    public async Task NewBuildClearsSkips()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-build-reset");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace, scriptCount: 2);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        shell.OutputDelivery.ScriptRows[0].IsRun = false;
        shell.OutputDelivery.CancelCommand.Execute(null);

        await shell.Merge.RequestBuildOutputDeliveryAsync();

        Assert.Equal(2, shell.OutputDelivery.ScriptRows.Count);
        Assert.All(shell.OutputDelivery.ScriptRows, row => Assert.True(row.IsRun));
        Assert.False(shell.OutputDelivery.ScriptsConsented);
    }

    /// <summary>Repreparing the same Build keeps its exact selection and consent.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FillByteChangeKeepsScriptSelection(bool runSecond)
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-build-fill");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace, scriptCount: 2);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputDeliveryConfirmationViewModel dialog = shell.OutputDelivery;
        dialog.ScriptRows[0].IsRun = false;
        dialog.ScriptRows[1].IsRun = runSecond;
        dialog.ScriptsConsented = runSecond;
        OutputFillByteOptionsViewModel fill = dialog.FillByteOptions!;
        fill.BeginEdit();
        fill.CustomText = "00";
        fill.CompleteEdit();

        Assert.True(await dialog.PrepareModeSpecificAsync());
        Assert.False(dialog.ScriptRows[0].IsRun);
        Assert.Equal(runSecond, dialog.ScriptRows[1].IsRun);
        Assert.Equal(runSecond, dialog.ScriptsConsented);
        Assert.True(dialog.CanConfirm);
    }

    /// <summary>The window language determines every consent summary.</summary>
    [AvaloniaTheory]
    [InlineData("English", "Allow 2 global script(s) to run for this Build (they can access files and the network)",
        "Allow 1 of 2 global script(s) to run for this Build (they can access files and the network)",
        "No global script will run for this Build")]
    [InlineData("Traditional Chinese", "允許這次建置執行 2 支全域指令碼（可存取檔案與網路）",
        "允許這次建置執行 2 支全域指令碼中的 1 支（可存取檔案與網路）", "這次建置不會執行全域指令碼")]
    public async Task SummaryReflectsSelectedGlobals(string language, string all, string some, string none)
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-build-summary");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace, scriptCount: 2);
        shell.SelectedLanguage = language;
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputDeliveryConfirmationViewModel dialog = shell.OutputDelivery;
        Assert.Equal(all, dialog.ScriptConsentSummary);
        dialog.ScriptRows[0].IsRun = false;
        Assert.Equal(some, dialog.ScriptConsentSummary);
        dialog.ScriptRows[1].IsRun = false;
        Assert.Equal(none, dialog.ScriptConsentSummary);
    }

    /// <summary>A Build awaiting consent neither starts the script nor publishes output.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BeforeConsentDoesNotRunScript(bool bundle)
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-build-pending");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace);
        await shell.Merge.RequestBuildOutputDeliveryAsync();

        shell.OutputDelivery.SetBundleEnabled(bundle);
        if (bundle)
        {
            await shell.OutputDelivery.ConfirmBundleAsync();
        }
        else
        {
            await shell.OutputDelivery.ConfirmLooseAsync(new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("output.bin"))));
        }

        Assert.False(shell.OutputDelivery.CanConfirm);
        Assert.True(shell.OutputDelivery.IsOpen);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        Assert.False(File.Exists(workspace.PathFor("output.bin")));
    }

    /// <summary>Declining the shared dialog starts no script and creates no output.</summary>
    [AvaloniaFact]
    public async Task DecliningDoesNotRunScript()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-build-decline");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace);
        await shell.Merge.RequestBuildOutputDeliveryAsync();

        shell.OutputDelivery.CancelCommand.Execute(null);

        Assert.False(shell.OutputDelivery.IsOpen);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        Assert.False(File.Exists(workspace.PathFor("output.bin")));
    }

    /// <summary>An empty global list retains the complete original output without a consent section.</summary>
    [AvaloniaFact]
    public async Task NoScriptsRetainsOriginalOutput()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-build-empty");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace, configure: false);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        Assert.False(shell.OutputDelivery.HasScripts);
        Assert.True(shell.OutputDelivery.CanConfirm);

        await shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));

        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        Assert.Equal<byte>([0xFF, 0xFF, 0xFF, 0xFF, 1, 2, 3, 4], File.ReadAllBytes(workspace.PathFor("output.bin")));
        Assert.False(File.Exists(workspace.PathFor("ran")));
    }

    /// <summary>Each new Build requires consent again, even for unchanged script bytes.</summary>
    [AvaloniaFact]
    public async Task NewBuildRequiresFreshConsent()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-build-repeat");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        shell.OutputDelivery.ScriptsConsented = true;
        await shell.ConfirmLooseBuildAsync(workspace.PathFor("first.bin"));
        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);

        await shell.Merge.RequestBuildOutputDeliveryAsync();
        await shell.OutputDelivery.ConfirmLooseAsync(new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("second.bin"))));

        Assert.False(shell.OutputDelivery.ScriptsConsented);
        Assert.False(shell.OutputDelivery.CanConfirm);
        Assert.False(File.Exists(workspace.PathFor("second.bin")));
    }

    /// <summary>A settings change after the dialog opened refuses execution before any script starts.</summary>
    [AvaloniaFact]
    public async Task ChangedSettingsRefuseRunBeforeScriptStarts()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-build-stale");
        (MainWindowViewModel shell, CompositionHostServices host) = await CreateAsync(workspace);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync(host);
        _ = Assert.IsType<UserScriptCatalogResult.Ready>(await host.UserScriptCatalog.SaveGlobalsAsync(
            new([], snapshot.Revision), TestContext.Current.CancellationToken));
        shell.OutputDelivery.ScriptsConsented = true;

        await shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));

        Assert.False(shell.RunSession.LastRunResult.Succeeded);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        Assert.False(File.Exists(workspace.PathFor("output.bin")));
    }

    /// <summary>A resized output waits for this Build's decision before loose or bundle publication.</summary>
    [AvaloniaTheory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task LongerScriptOutputRequiresConfirmationBeforePublication(bool confirm, bool bundle)
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-build-resize");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace, resize: true);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        shell.OutputDelivery.ScriptsConsented = true;
        shell.OutputDelivery.SetBundleEnabled(bundle);
        shell.OutputDelivery.SetParentDirectory(workspace.Root);
        string bundlePath = Path.Combine(workspace.Root, shell.OutputDelivery.BundleFolderName);
        TaskCompletionSource warning = new(TaskCreationOptions.RunContinuationsAsynchronously);
        shell.OutputDelivery.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(OutputDeliveryConfirmationViewModel.IsScriptLengthConfirmation) &&
                shell.OutputDelivery.IsScriptLengthConfirmation) { _ = warning.TrySetResult(); }
        };
        OutputDeliveryConfirmationModal modal = new() { DataContext = shell.OutputDelivery };
        Assert.True(modal.TryBeginConfirmation());
        modal.FindControl<Button>("ConfirmButton")!.IsEnabled = false;
        Task build = bundle ? shell.OutputDelivery.ConfirmBundleAsync()
            : shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));
        try
        {
            _ = await Task.WhenAny(warning.Task, build).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            Assert.True(shell.OutputDelivery.IsScriptLengthConfirmation, shell.Reports.LoadedReportJson);
            Assert.True(shell.OutputDelivery.IsOpen);
            Assert.True(File.Exists(workspace.PathFor("ran")));
            Assert.False(File.Exists(workspace.PathFor("output.bin")));
            Assert.False(Directory.Exists(bundlePath));
            Assert.False(build.IsCompleted);
            Assert.Equal(shell.Text.FormatScriptOutputLengthWarning(8, 9),
                modal.FindControl<TextBlock>("ScriptOutputLengthWarning")!.Text);
            if (confirm)
            {
                Button button = modal.FindControl<Button>("ConfirmButton")!;
                Assert.True(button.IsEnabled);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }
        finally
        {
            if (!confirm || !build.IsCompleted) { shell.OutputDelivery.CancelCommand.Execute(null); }
            await build;
            modal.EndConfirmation();
        }

        Assert.Equal(confirm, shell.RunSession.LastRunResult.Succeeded);
        Assert.False(shell.OutputDelivery.IsOpen);
        Assert.False(shell.OutputDelivery.IsScriptLengthConfirmation);
        if (confirm)
        {
            string output = bundle ? Path.Combine(bundlePath, shell.OutputDelivery.OutputFileName)
                : workspace.PathFor("output.bin");
            Assert.Equal<byte>([0xFF, 0xFF, 0xFF, 0xFF, 0x55, 2, 3, 4, 0], File.ReadAllBytes(output));
        }
        else
        {
            Assert.False(File.Exists(workspace.PathFor("output.bin")));
            Assert.False(Directory.Exists(bundlePath));
            Assert.Contains("composition.script.output-length-changed", shell.Reports.LoadedReportJson, StringComparison.Ordinal);
        }
        Assert.Equal<byte>([1, 2, 3, 4], File.ReadAllBytes(workspace.PathFor("source.bin")));
    }

    /// <summary>Consent stays visible outside the settings viewport while twelve script details scroll independently.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConsentRemainsVisibleWithTwelveScriptsAndResetsDetailsOnOpen(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-consent-layout");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace, scriptCount: 12);
        shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            width: 980, height: 640, chinese: chinese);
        ContentControl container = host.Window.FindControl<ContentControl>("OutputDeliveryConfirmationModalHost")!;
        container.Content = shell.OutputDelivery;
        container.IsVisible = true;
        host.Render();
        OutputDeliveryConfirmationModal modal = Assert.Single(container.GetVisualDescendants().OfType<OutputDeliveryConfirmationModal>());
        ScrollViewer viewport = modal.FindControl<ScrollViewer>("BuildSettingsViewport")!;
        Control section = modal.FindControl<Control>("ScriptConsentSection")!;
        CheckBox consent = modal.FindControl<CheckBox>("ScriptConsentToggle")!;
        Button confirm = modal.FindControl<Button>("ConfirmButton")!;
        ScrollViewer details = modal.FindControl<ScrollViewer>("ScriptConsentDetails")!;
        ToggleButton disclosure = modal.FindControl<ToggleButton>("ScriptDetailsDisclosure")!;
        Assert.DoesNotContain(viewport, section.GetVisualAncestors());
        Assert.False(disclosure.IsChecked);
        Assert.False(details.IsEffectivelyVisible);
        Assert.Equal(12, shell.OutputDelivery.ScriptRows.Count);
        Assert.Equal(chinese ? "允許這次建置執行 12 支全域指令碼（可存取檔案與網路）"
            : "Allow 12 global script(s) to run for this Build (they can access files and the network)", consent.Content);
        Assert.False(confirm.IsEnabled);

        disclosure.IsChecked = true;
        host.Render();
        Rect surface = host.Bounds(modal.FindControl<Border>("BuildSettingsSurface")!);
        Assert.True(details.IsEffectivelyVisible);
        Assert.True(details.Extent.Height > details.Viewport.Height);
        Assert.True(viewport.Extent.Height > viewport.Viewport.Height);
        Assert.InRange(details.Bounds.Height, 1, 160);
        Assert.True(surface.Contains(host.Bounds(consent)));
        Assert.True(new Rect(host.Window.Bounds.Size).Contains(host.Bounds(consent)));
        Assert.True(host.Bounds(consent).Bottom <= host.Bounds(confirm).Top);
        TextBlock label = Assert.Single(consent.GetVisualDescendants().OfType<TextBlock>(), text => Equals(text.Text, consent.Content));
        Assert.True(host.Bounds(disclosure).Left >= host.Bounds(label).Right);
        Assert.True(surface.Contains(host.Bounds(label)));
        CheckBox[] toggles = [.. details.GetVisualDescendants().OfType<CheckBox>()];
        Assert.Equal(shell.OutputDelivery.ScriptRows.Select(row => row.Identity.Name),
            toggles.Select(AutomationProperties.GetName));
        double sectionHeight = section.Bounds.Height;
        foreach (CheckBox toggle in toggles) { toggle.IsChecked = false; }
        host.Render();
        Assert.False(consent.IsEffectivelyVisible);
        Assert.True(confirm.IsEnabled);
        Assert.True(details.IsEffectivelyVisible);
        Assert.Equal(sectionHeight, section.Bounds.Height, 1);
        toggles[0].IsChecked = true;
        host.Render();
        Assert.True(consent.IsEffectivelyVisible);
        Assert.False(confirm.IsEnabled);
        Vector settingsOffset = viewport.Offset;
        details.Offset = new Vector(0, details.Extent.Height);
        host.Render();
        Assert.Equal(settingsOffset, viewport.Offset);
        Vector detailsOffset = details.Offset;
        viewport.Offset = new Vector(0, viewport.Extent.Height);
        host.Render();
        Assert.Equal(detailsOffset, details.Offset);
        Assert.True(surface.Contains(host.Bounds(consent)));
        consent.IsChecked = true;
        Assert.True(confirm.IsEnabled);
        shell.OutputDelivery.CancelCommand.Execute(null);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        host.Render();
        Assert.False(disclosure.IsChecked);
        Assert.False(details.IsEffectivelyVisible);
        Assert.False(consent.IsChecked);
        Assert.False(confirm.IsEnabled);
        shell.OutputDelivery.CancelCommand.Execute(null);
    }

    /// <summary>A Build that cannot prepare its scripts says why instead of doing nothing.</summary>
    [AvaloniaFact]
    public async Task RefusedScriptPreparationShowsItsReason()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-build-refused");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace);
        foreach (string file in Directory.EnumerateFiles(workspace.PathFor("state"), "*.json", SearchOption.AllDirectories))
        {
            File.WriteAllText(file, "{");
        }

        await shell.Merge.RequestBuildOutputDeliveryAsync();

        Assert.False(shell.OutputDelivery.IsOpen);
        Assert.False(shell.RunSession.LastRunResult.Succeeded);
        Assert.Equal(shell.Text.BuildBlockedTitle, shell.Reports.ShellToastTitle);
        Assert.Equal(shell.RunSession.LastRunResult.Detail, shell.Reports.ReportToastText);
    }

    private static async Task<(MainWindowViewModel Shell, CompositionHostServices Host)> CreateAsync(
        TempWorkspace workspace, bool configure = true, bool resize = false, int scriptCount = 1)
    {
        CompositionHostServices host = CompositionHostServices.Create(workspace.PathFor("state"));
        if (configure)
        {
            List<UserScriptGlobalEntry> entries = [];
            for (int index = 0; index < scriptCount; index++)
            {
                string marker = workspace.PathFor(index == 0 ? "ran" : $"ran-{index + 1}").Replace("'", "''", StringComparison.Ordinal);
                string script = $$"""
                    param([string]$requestPath)
                    $ErrorActionPreference = 'Stop'
                    $request = Get-Content -LiteralPath $requestPath -Raw | ConvertFrom-Json
                    $inputArtifact = @($request.inputs | Where-Object { $_.slot -ceq 'customized-merge-map-1' })[0]
                    [byte[]]$original = [IO.File]::ReadAllBytes($inputArtifact.path)
                    [byte[]]$work = [IO.File]::ReadAllBytes('work.bin')
                    $work[4] = $original[0] -bxor 0x54
                    {{(resize ? "$work = [byte[]]($work + 0)" : "")}}
                    [IO.File]::WriteAllBytes('work.bin', $work)
                    [IO.File]::WriteAllText('{{marker}}', 'ran')
                    """;
                string name = index == 0 ? "example.ps1" : $"example-{index + 1}.ps1";
                string path = workspace.Write(name, Encoding.UTF8.GetBytes(script));
                UserScriptLibraryResult imported = await host.UserScriptCatalog.ImportAsync(
                    name, path, TestContext.Current.CancellationToken);
                Assert.Null(imported.Failure);
                entries.Add(new(imported.Identity!));
            }
            UserScriptCatalogSnapshot snapshot = await SnapshotAsync(host);
            _ = Assert.IsType<UserScriptCatalogResult.Ready>(await host.UserScriptCatalog.SaveGlobalsAsync(
                new([.. entries], snapshot.Revision), TestContext.Current.CancellationToken));
        }
        MainWindowViewModel shell = await PresentationTestHost.CreateViewModelAsync(host, TestContext.Current.CancellationToken);
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51926";
        shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        shell.Merge.GeneralMergeOutputLength = "8";
        GeneralMergeMappingViewModel mapping = Assert.Single(shell.Merge.GeneralMergeMappings);
        mapping.SourceStartAddress = "0";
        mapping.TargetStartAddress = "4";
        mapping.Length = "4";
        await shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.Write("source.bin", [1, 2, 3, 4]), TestContext.Current.CancellationToken);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        return (shell, host);
    }

    private static async Task<UserScriptCatalogSnapshot> SnapshotAsync(CompositionHostServices host)
    {
        return Assert.IsType<UserScriptCatalogResult.Ready>(await host.UserScriptCatalog.ReadCatalogAsync(
            [], TestContext.Current.CancellationToken)).Snapshot;
    }
}
