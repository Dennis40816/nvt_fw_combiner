// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>N-31: canonical TP Bases retain their Output layout across input selection and language changes.</summary>
public sealed class CtrlRamTpBaseLayoutTests
{
    /// <summary>Targets are selected by loading slots: all three and each pair are covered alongside zero/one input.</summary>
    public static TheoryData<string, string, bool> Cases
    {
        get
        {
            var cases = new TheoryData<string, string, bool>();
            foreach (string ic in new[] { "NT51950", "NT51951" })
            {
                foreach (string topology in new[] { "single", "cascade" })
                {
                    cases.Add(ic, topology, true);
                    cases.Add(ic, topology, false);
                }
            }
            return cases;
        }
    }

    /// <summary>Readable selections never show Unavailable; a missing source retains the typed inspection-only refusal.</summary>
    [AvaloniaTheory]
    [MemberData(nameof(Cases))]
    public async Task TpBaseLayoutTracksReadableAndUnreadableSelections(string ic, string topology, bool baseFirst)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, 1280, 1000);
        string caseId = topology == "cascade" ? "nt51951-fw200-cascade2-auto-prj-599-20260731" : ic == "NT51950"
            ? "nt51950-fw200-single-auto-prj-676-20260717" : "nt51951-fw200-single-auto-prj-695-20260718";
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", caseId);
        string third = topology == "cascade" ? "diff" : "nf";
        foreach (string inputs in new[] { "none", "normal", "normal-vn", "all", "normal-third", "vn-third", "normal-vn-unreadable" })
        {
            await ProbeAsync(inputs);
        }

        async Task ProbeAsync(string inputs)
        {
            // Reuse the real window; navigation confirmation clears each cell's complete input state.
            host.Shell.ShowHomeCommand.Execute(null);
            if (host.Shell.Navigation.IsNavigationClearConfirmationOpen)
            {
                host.Shell.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
            }
            Assert.Equal(ShellPage.Home, host.Shell.SelectedPage);
            Assert.False(host.Shell.HasSelectedFiles);
            host.Shell.ShowReplaceCommand.Execute(null);
            host.Shell.SelectedLanguage = "English";
            host.Shell.WorkflowSession.SelectedIc = ic;
            host.Shell.WorkflowSession.SelectedNumber = topology;
            host.Shell.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
            bool unreadable = inputs == "normal-vn-unreadable";
            string[] selected = inputs switch
            {
                "none" => [],
                "normal" => ["normal"],
                "normal-vn" or "normal-vn-unreadable" => ["normal", "vn"],
                "normal-third" => ["normal", third],
                "vn-third" => ["vn", third],
                _ => ["normal", "vn", third],
            };
            string targets = selected.Length == 0 ? "none" : string.Join('-', selected);
            if (baseFirst) { await SelectAsync(CompositionSlotIds.ReplaceBase, BasePath()); }
            foreach (string input in selected)
            {
                string path = unreadable && input == "vn" ? workspace.PathFor("missing-vn.bin") : InputPath(input);
                await SelectAsync("replace-ctrlram-" + input, path);
            }
            if (!baseFirst) { await SelectAsync(CompositionSlotIds.ReplaceBase, BasePath()); }
            await host.SettleAsync();
            Assert.Equal(ic, host.Shell.WorkflowSession.SelectedIc);
            Assert.Equal(topology, host.Shell.WorkflowSession.SelectedNumber);
            Assert.Equal(ExperienceIds.CtrlRamReplace, host.Shell.Replace.SelectedReplaceMode);
            Assert.Equal($"{selected.Length} / 3 targets selected", host.Shell.Replace.ReplaceSelectionCountLabel);
            Assert.Equal(selected.Select(input => "replace-ctrlram-" + input).Order(),
                host.Shell.Replace.ReplaceSlots.Where(slot => slot.SlotKind == FirmwareSlotKind.CtrlRam && slot.HasFile)
                    .Select(slot => slot.SlotId).Order());
            Assert.Equal(BasePath(), host.Shell.Replace.ReplaceBaseSlot.FilePath);
            Assert.All(host.Shell.Replace.ReplaceSlots.Where(slot => slot.SlotKind == FirmwareSlotKind.CtrlRam && slot.HasFile),
                slot => Assert.Equal(slot.SlotId == "replace-ctrlram-vn" && unreadable,
                    slot.CurrentInspectionProjection?.InputSlotStatus?.InspectionIssueCode == InputArtifactInspectionIssueCodes.SourceUnreadable));

            OutputLayoutNoticeKind? english = Observe("en", inputs, targets);
            host.Shell.SelectedLanguage = "Traditional Chinese";
            await host.SettleAsync();
            OutputLayoutNoticeKind? chinese = Observe("zh-TW", inputs, targets);
            Assert.Equal(english, chinese);
            if (unreadable)
            {
                Assert.Equal(OutputLayoutNoticeKind.Unavailable, english);
                Assert.True(FirmwareInspectionProjection.IsInputInspectionOnly(
                    host.Shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession));
                FirmwareSlotViewModel missing = Assert.Single(host.Shell.Replace.ReplaceSlots,
                    slot => slot.SlotId == "replace-ctrlram-vn");
                Assert.Equal(InputArtifactInspectionIssueCodes.SourceUnreadable,
                    missing.CurrentInspectionProjection!.InputSlotStatus!.InspectionIssueCode);
                Assert.False(host.Shell.Replace.CanBuildReplace);
            }
            else
            {
                Assert.Equal(selected.Length == 0 ? OutputLayoutNoticeKind.Waiting : null, english);
                if (selected.Length > 0) { Assert.NotEmpty(host.Shell.Replace.OutputLayout.Current.CoverageSegments); }
            }
        }

        string BasePath()
        {
            return ArtifactPath(topology == "cascade" ? "tp-firmware-input" : "tp-input");
        }

        string InputPath(string input)
        {
            return ArtifactPath(input == "diff" ? "diffdlm-input" : topology == "single" && ic == "NT51950"
                ? "postbuild-" + input + "-ctrlram" : input + "-ctrlram-input");
        }

        string ArtifactPath(string artifactId)
        {
            return CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, artifactId));
        }

        async Task SelectAsync(string slotId, string path)
        {
            await host.Shell.WorkflowSession.SetSlotFileAsync(slotId, path, TestContext.Current.CancellationToken);
            if (host.Shell.WorkflowSession.IsFirmwareIcMismatchModalOpen)
            {
                Assert.Equal("NT51950", ic);
                Assert.Equal("cascade", topology);
                host.Shell.WorkflowSession.DismissFirmwareIcMismatchCommand.Execute(null);
            }
        }

        OutputLayoutNoticeKind? Observe(string language, string inputs, string targets)
        {
            host.Render();
            Assert.Same(host.Shell.Replace.OutputLayout.Current.Panel, host.Model);
            OutputLayoutNoticeKind? kind = host.Model.Notice?.Kind;
            ActiveSessionSnapshot? session = host.Shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession;
            string setter = kind != OutputLayoutNoticeKind.Unavailable ? "-" :
                FirmwareInspectionProjection.IsInputInspectionOnly(session) ? "1:InputInspectionOnly" :
                "unexpected projection failure";
            string order = baseFirst ? "base-first" : "inputs-first";
            TestContext.Current.TestOutputHelper!.WriteLine(
                $"N31 | {ic} | {topology} | {inputs} | {targets} | {order} | {language} | {kind?.ToString() ?? "None"} | {setter} |");
            if (kind == OutputLayoutNoticeKind.Unavailable)
            {
                host.Panel.BringIntoView();
                host.Render();
                Assert.True(host.Panel.FindControl<StackPanel>("LayoutNotice")!.IsEffectivelyVisible);
                host.Capture($"n31-{ic}-{topology}-{inputs}-{targets}-{order}-{language}");
            }
            return kind;
        }
    }
}
