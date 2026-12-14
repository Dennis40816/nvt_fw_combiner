using System.Text.Json.Nodes;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Bootstrap.Tests;
using NvtFwCombiner.Bootstrap.Tests.IcFiles;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class FirmwareInspectionSlotTests
{
    /// <summary>Discover each shared selection independently, including refusals.</summary>
    public static TheoryData<string> FixedEntryIds => [.. FixedEntryCase.Cases.Keys];

    /// <summary>Both entries must refuse the same inputs or commit the same plan, bytes and delivery.</summary>
    [AvaloniaTheory]
    [MemberData(nameof(FixedEntryIds))]
    public async Task FixedEntryAdmissionParity(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        using var workspace = TempWorkspace.CreateShort();
        using var cliWorkspace = TempWorkspace.CreateShort();
        Func<TempWorkspace, FixedEntryCase> create = FixedEntryCase.Cases[id];
        FixedEntryCase selection = create(workspace);
        bool includeA = id == "AB-29";
        string cliParent = Directory.CreateDirectory(cliWorkspace.PathFor("delivery")).FullName;
        string guiParent = Directory.CreateDirectory(workspace.PathFor("delivery")).FullName;
        string reportPath = cliWorkspace.PathFor("cli.json");
        CompositionHostServices cliHost = await CompositionTestHost.CreateFormatHostAsync(cliWorkspace);
        CliChoiceRecordingExecution cliExecution = new(cliHost.CompositionExecution, selection.BeforeBuild);
        (int exit, _, string stderr) = await CliTestHarness.RunFixedEntryAsync(
            cliHost, cliExecution, selection, cliParent, includeA, reportPath, TestContext.Current.CancellationToken);

        // Before a run there is no CLI JSON report. The blocking rows carry the code on stderr.
        string[] printed = [.. stderr.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.StartsWith("  ", StringComparison.Ordinal))
            .Select(line => line.TrimStart(' ', '-').Split(": ", 2)[0])];
        JsonObject? cliReport = File.Exists(reportPath)
            ? JsonNode.Parse(await File.ReadAllTextAsync(reportPath, TestContext.Current.CancellationToken))!.AsObject()
            : null;
        (string Code, string Severity)[] cli = cliReport is null
            ? [.. printed.Select(row => (row.Split(' ')[0], CompositionIssueSeverity.Error))]
            : ReportIssues(cliReport);

        // Recreate the original selection before replaying a file change at the GUI confirmation.
        if (selection.BeforeBuild is not null) { selection = create(workspace); }
        CompositionHostServices guiHost = await CompositionTestHost.CreateFormatHostAsync(workspace);
        CliChoiceRecordingExecution guiExecution = new(guiHost.CompositionExecution);
        PresentationHostServices services = PresentationTestHost.CreateServices(
            ApplicationVersionProvider.InformationalVersion, guiHost, static authoring => authoring, execution: guiExecution);
        MainWindowViewModel shell = PresentationTestHost.PublishCanonicalCatalog(
            services, ShellViewModelFactory.Create(services, ShellLanguage.English));
        await SelectInputsAsync(shell, selection);
        bool replace = selection.Workflow == ExperienceIds.CtrlRamReplace;
        bool canBuild = replace ? shell.Replace.CanBuildReplace : shell.Merge.CanBuildMerge;
        Assert.True((exit is 0 or 1 or 70) && exit == 0 == canBuild, $"CLI exit {exit}: {stderr} GUI Build {canBuild}");
        Assert.Equal(selection.Error is null, canBuild);
        (string Code, string Severity)[] gui;
        if (canBuild)
        {
            await OpenDeliveryAsync();
            shell.OutputDelivery.CancelCommand.Execute(null);
            Assert.False(shell.OutputDelivery.IsOpen);
            Assert.Empty(guiExecution.Requests);
            Assert.Empty(Directory.EnumerateFileSystemEntries(guiParent));

            await OpenDeliveryAsync();
            selection.BeforeBuild?.Invoke();
            await shell.OutputDelivery.ConfirmBundleAsync();
            UiRunResultViewModel run = shell.RunSession.LastRunResult;
            Assert.True(run.Succeeded, $"{run.Title}, {run.Output}: {run.Detail} " +
                string.Join(", ", shell.Reports.LoadedReport.Issues.Select(issue => (issue.Title, issue.Severity))));
            JsonObject guiReport = JsonNode.Parse(shell.Reports.LoadedReportJson)!.AsObject();
            gui = ReportIssues(guiReport);
            Assert.NotNull(cliReport);
            AssertDeliveryParity(cliReport, guiReport, cliExecution, guiExecution, includeA);
        }
        else if (selection.Workflow == ExperienceIds.GeneralMerge)
        {
            // Rejected mapping edits retain their typed admission outside the session issue list.
            var issue = Assert.Single(shell.Merge.GeneralMergeAdmission!.Issues).ToCompositionIssue();
            Assert.Equal($"{issue.Code} [{issue.OperationId}]", Assert.Single(printed));
            gui = [(issue.Code, issue.Severity)];
        }
        else
        {
            // The issue list also includes pre-compilation findings without a session snapshot.
            MergeIssueProjection projection = replace ? shell.Replace.Issues.Projection : shell.Merge.Issues.Projection;
            gui = [.. (projection.Model?.Issues ?? []).SelectMany(row => Enumerable.Repeat(
                (row.DetailLines[0], row.Severity == IssueListSeverity.Error
                    ? CompositionIssueSeverity.Error : CompositionIssueSeverity.Warning), row.OccurrenceCount))];
            string[] refusal = Assert.Single(printed).Split(" [", 2);
            if (refusal.Length == 2)
            {
                string location = refusal[1].TrimEnd(']');
                IEnumerable<FirmwareSlotViewModel> slots = replace
                    ? shell.Replace.ReplaceSlots.Append(shell.Replace.ReplaceBaseSlot)
                    : shell.Merge.IsAbCodeMergeModeSelected ? shell.Merge.AbMergeSlots : shell.Merge.MergeSlots;
                Assert.Contains(slots, slot =>
                    slot.CurrentInspectionProjection?.AuthoringCompilationIssues.Any(issue =>
                        issue.Code == refusal[0] && issue.OperationId == location) == true ||
                    (slot.InputIssueStatus?.InspectionIssueCode == refusal[0] && slot.InspectedSlotId == location));
            }
        }

        Assert.Equal(cli.Select(issue => issue.Code), printed.Select(row => row.Split(' ')[0]));
        Assert.Equal(cli, gui);
        (string, string)[] expected = selection.Error is { } error ? [(error, CompositionIssueSeverity.Error)]
            : selection.Warning is { } warning ? [(warning, CompositionIssueSeverity.Warning)] : [];
        Assert.Equal(expected, gui);
        if (!canBuild)
        {
            Assert.Empty(guiExecution.Requests);
            Assert.Empty(Directory.EnumerateFileSystemEntries(cliParent));
            Assert.Empty(Directory.EnumerateFileSystemEntries(guiParent));
            Assert.Empty(cliExecution.Requests);
            Assert.Null(cliReport);
        }

        async Task OpenDeliveryAsync()
        {
            if (replace) { Assert.True(await shell.Replace.RequestCtrlRamBuildSettingsAsync()); }
            else { await shell.Merge.RequestBuildOutputDeliveryAsync(); }
            Assert.True(shell.OutputDelivery.IsOpen);
            shell.OutputDelivery.SetBundleEnabled(true);
            shell.OutputDelivery.SetParentDirectory(guiParent);
            shell.OutputDelivery.SetAdditionalDeliveryEnabled(includeA);
            Assert.True(shell.OutputDelivery.CanConfirm, shell.OutputDelivery.ValidationMessage);
        }
    }

    private static void AssertDeliveryParity(JsonObject cli, JsonObject gui,
        CliChoiceRecordingExecution cliExecution, CliChoiceRecordingExecution guiExecution, bool includeA)
    {
        ResolvedCapability left = Assert.Single(cliExecution.Requests).AcceptedSession.ExactCapability!;
        ResolvedCapability right = Assert.Single(guiExecution.Requests).AcceptedSession.ExactCapability!;
        Assert.Empty(NeutralPlanComparison.Compare(left.CompiledComposition.Plan, right.CompiledComposition.Plan));
        JsonObject expected = DeliveredReportComparison.NormalizeDeliveredReport(cli, left);
        JsonObject actual = DeliveredReportComparison.NormalizeDeliveredReport(gui, right);
        foreach (string field in new[] { "MapId", "Inputs", "Validations", "GeneralAdmission", "ImageInitialization",
            "OutputNaming", "AbMergeFormat", "Operations", "Mutations", "Output", "DeliveryArtifacts", "InputDiagnostics" })
        {
            DeliveredReportComparison.AssertEqual(expected[field], actual[field], "Report." + field);
        }
        Assert.True(cli["Output"]!["Committed"]!.GetValue<bool>());
        Assert.Equal(includeA ? 1 : 0, cli["DeliveryArtifacts"]?.AsArray().Count ?? 0);
        if (includeA) { Assert.True(cli["DeliveryArtifacts"]![0]!["Committed"]!.GetValue<bool>()); }
        Assert.Equal(Path.GetFileName(cli["BundleDelivery"]!["ResolvedDirectory"]!.GetValue<string>()),
            Path.GetFileName(gui["BundleDelivery"]!["ResolvedDirectory"]!.GetValue<string>()));
        DeliveredReportComparison.AssertDeliveredBundlesEqual(cli, gui);
    }

    private static async Task SelectInputsAsync(MainWindowViewModel shell, FixedEntryCase selection)
    {
        if (selection.Workflow == ExperienceIds.CtrlRamReplace)
        {
            OpenReplace(shell, selection.Workflow);
            shell.WorkflowSession.SelectedIc = selection.Ic;
        }
        else
        {
            shell.ShowMergeCommand.Execute(null);
            shell.WorkflowSession.SelectedIc = selection.Ic;
            shell.Merge.SelectedMergeMode = selection.Workflow;
        }
        if (selection.Number is { } number) { shell.WorkflowSession.SelectedNumber = number; }
        foreach ((string slot, string path) in selection.Inputs)
        {
            string id = slot;
            if (selection.Mapping is { } m)
            {
                shell.Merge.GeneralMergeOutputLength = $"0x{m.Size:X}";
                shell.Merge.GeneralMergeOutputFillByte = $"0x{m.Fill:X2}";
                GeneralMergeMappingViewModel row = Assert.Single(shell.Merge.GeneralMergeMappings);
                row.SourceStartAddress = $"0x{m.Source:X}";
                row.TargetStartAddress = $"0x{m.Target:X}";
                row.Length = $"0x{m.Length:X}";
                id = row.MappingId;
            }
            await shell.WorkflowSession.SetSlotFileAsync(id, path, TestContext.Current.CancellationToken);
        }
    }

    private static (string Code, string Severity)[] ReportIssues(JsonObject report)
    {
        return [.. report["Issues"]!.AsArray()
            .Select(issue => (issue!["Code"]!.GetValue<string>(), issue["Severity"]!.GetValue<string>()))];
    }
}
