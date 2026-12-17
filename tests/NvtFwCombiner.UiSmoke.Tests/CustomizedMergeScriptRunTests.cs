using System.Text;
using Avalonia;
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
public sealed class CustomizedMergeScriptRunTests
{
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
        Assert.Contains("example.ps1", Assert.Single(shell.OutputDelivery.ScriptIdentities), StringComparison.Ordinal);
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
            await shell.OutputDelivery.ConfirmLooseAsync(workspace.PathFor("output.bin"), null, false, false);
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
        await shell.OutputDelivery.ConfirmLooseAsync(workspace.PathFor("second.bin"), null, false, false);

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
            Assert.Equal("Global scripts changed the output length from 8 bytes (mapping output) to 9 bytes. Confirm to publish this output, or cancel to publish nothing.",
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
        Assert.Equal(12, shell.OutputDelivery.ScriptIdentities.Count);
        Assert.Equal(chinese ? "允許這次執行 12 支全域腳本（可存取檔案與網路）"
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

    private static async Task<(MainWindowViewModel Shell, CompositionHostServices Host)> CreateAsync(
        TempWorkspace workspace, bool configure = true, bool resize = false, int scriptCount = 1)
    {
        CompositionHostServices host = CompositionHostServices.Create(workspace.PathFor("state"));
        if (configure)
        {
            string marker = workspace.PathFor("ran").Replace("'", "''", StringComparison.Ordinal);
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
            List<UserScriptGlobalEntry> entries = [];
            for (int index = 0; index < scriptCount; index++)
            {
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
