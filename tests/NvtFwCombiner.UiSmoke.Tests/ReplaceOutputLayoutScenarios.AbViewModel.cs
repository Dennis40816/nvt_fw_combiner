// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

internal static partial class ReplaceOutputLayoutScenarios
{
    /// <summary>Shares the existing AB input arrangement with callers that provide their own firmware-source host.</summary>
    internal static async Task LoadAbAsync(MainWindowViewModel shell, AbCtrlRamBankSelection banks)
    {
        shell.WorkflowSession.SelectedIc = "NT51929";
        shell.WorkflowSession.SelectedNumber = "single";
        shell.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
        string reference = CanonicalGoldenTestData.ArtifactPath("ab-merge", "NT51929", "expected-output", "t05-d06");
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", "nt51929-fw200-single-auto-prj-594-20260717");
        string nf = CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "postbuild-nf-ctrlram"));
        await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase, reference, TestContext.Current.CancellationToken);
        await shell.Replace.SelectCtrlRamBanksCommand.ExecuteAsync(banks);
        await shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf", nf, TestContext.Current.CancellationToken);
    }
}
