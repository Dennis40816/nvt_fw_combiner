using Avalonia.Headless.XUnit;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class OutputConfirmationTests
{
    /// <summary>Build settings and Saved Rule diagnostics use headlines and name the available action.</summary>
    [Fact]
    public void LocalizedMessageHeadlinesAndNextStepsMatchTheControls()
    {
        string[] keys =
        [
            "InitializerCapacityInvalid", "InitializerCapacityUnsupported", "InitializerFillByteInvalid",
            "OutputDeliveryDestinationInvalid", "OutputDeliveryFolderNameInvalid", "OutputDeliveryNameInvalid",
            "OutputDeliveryNameReserved", "OutputDeliveryNameFixed", "OutputDeliveryParentInvalid", "OutputDeliveryPathTooLong",
            "OutputDeliveryProtectedAlias", "OutputDeliveryAdditionalUnavailable", "OutputDeliveryDestinationRequired",
            "OutputDeliveryNameRestored", "OutputDeliveryStaleAcceptedSession", "OutputFillByteValidation",
            "OutputFillByteFix", "ScriptOutputLengthWarning", "RuleVersionTwo", "RuleScriptsUnsupported",
            "RuleSelectIc", "RuleDestinationInput", "RuleWriteFailed", "RuleInvalid", "RuleMissingBin",
            "RuleRangesRequired", "RuleActionFailed",
        ];
        foreach (ShellLanguage language in Enum.GetValues<ShellLanguage>())
        {
            ShellTextResources text = ShellTextResources.For(language);
            foreach (string key in keys)
            {
                string headline = text.Get(key).Split('\n')[0];
                Assert.True(headline.EndsWith('.') || headline.EndsWith('。'), key);
            }
            Assert.Contains(text.OutputDeliveryConfirmLabel, text.FormatScriptOutputLengthWarning(8, 9), StringComparison.Ordinal);
            Assert.Contains("IC", text.Get("RuleSelectIc"), StringComparison.Ordinal);
        }
    }

    /// <summary>Typed destination refusals show current facts without leaking adapter messages or codes.</summary>
    [AvaloniaTheory]
    [InlineData("bundle-destination.name.invalid", "OutputDeliveryNameInvalid")]
    [InlineData("bundle-destination.name.reserved", "OutputDeliveryNameReserved")]
    [InlineData("bundle-destination.parent.invalid", "OutputDeliveryParentInvalid")]
    [InlineData("bundle-destination.path.too-long", "OutputDeliveryPathTooLong")]
    [InlineData("bundle-destination.protected-alias", "OutputDeliveryProtectedAlias")]
    [InlineData("destination-unavailable", "OutputDeliveryDestinationInvalid")]
    public async Task DestinationRefusalUsesPlainResourceAndCurrentFacts(string code, string key)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionHostServices host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        CompositionOutputBundleProposal proposal = await PrepareLegacyProposalAsync(host, workspace);
        DelayedConfirmationNaming naming = new(host.CompositionOutputNaming) { DestinationIssueCode = code };
        foreach (ShellLanguage language in new[] { ShellLanguage.English, ShellLanguage.ChineseTraditional })
        {
            bool chinese = language == ShellLanguage.ChineseTraditional;
            ShellTextResources text = ShellTextResources.For(language);
            OutputDeliveryConfirmationViewModel vm = new(naming, () => text);
            vm.Open(new(proposal, false, null, () => true, null, null, null, _ => Task.CompletedTask));
            vm.SetParentDirectory(workspace.Root);
            vm.SetBundleEnabled(true);
            vm.SetBundleFolderName("release");

            Assert.False(vm.CanConfirm);
            Assert.Equal(chinese ? "組合資料夾名稱" : "Bundle folder name", text.OutputDeliveryFolderNameLabel);
            Assert.DoesNotContain(workspace.Root, vm.ValidationMessage, StringComparison.Ordinal);
            Assert.Equal(text.Format(key, Path.GetFileName(workspace.Root), "release", chinese
                ? $"「{vm.DeliveryOutputFileName}」，「release」"
                : $"“{vm.DeliveryOutputFileName}”, “release”"),
                vm.ValidationMessage);
            Assert.Equal(3, vm.ValidationMessage.Split('\n').Length);
            Assert.DoesNotContain(code, vm.ValidationMessage, StringComparison.Ordinal);
            Assert.DoesNotContain("Unstructured detail", vm.ValidationMessage, StringComparison.Ordinal);
        }
    }

    /// <summary>Empty destination fields remain visible, and additional-name recovery retains the rejected draft.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DestinationAndRecoveredAdditionalNameKeepEnteredValues(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionHostServices host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        CompositionOutputBundleProposal proposal = await PrepareLegacyProposalAsync(host, workspace);
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        OutputDeliveryConfirmationViewModel vm = new(host.CompositionOutputNaming, () => text);
        vm.Open(new(proposal, false, proposal.OutputPreparation.AdditionalDeliveries.Single(), () => true,
            null, null, null, _ => Task.CompletedTask));
        vm.SetBundleEnabled(true);
        vm.SetParentDirectory(string.Empty);
        vm.SetBundleFolderName(string.Empty);
        Assert.Equal(text.Format("OutputDeliveryDestinationRequired", "", ""), vm.ValidationMessage);
        Assert.False(vm.CanConfirm);

        vm.SetParentDirectory(workspace.Root);
        vm.SetBundleFolderName("release/output");
        Assert.Equal(text.Format("OutputDeliveryFolderNameInvalid", workspace.Root, "release/output"), vm.ValidationMessage);
        vm.SetBundleFolderName("release");
        vm.SetAdditionalDeliveryEnabled(true);
        string accepted = vm.AdditionalOutputFileName;
        vm.BeginAdditionalOutputFileNameEdit();
        vm.SetAdditionalOutputFileName("CON.bin");
        vm.CompleteAdditionalOutputFileNameEdit();
        Assert.Equal(accepted, vm.AdditionalOutputFileName);
        Assert.Equal(text.Format("OutputDeliveryNameRestored", text.OutputDeliveryAdditionalLabel, "CON.bin", accepted),
            vm.ValidationMessage);
        Assert.True(vm.CanConfirm, vm.ValidationMessage);
    }

    /// <summary>A refused file name is named with its field; the accepted name is left out.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RefusedFileNameIsNamedWithItsField(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionHostServices host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        CompositionOutputBundleProposal proposal = await PrepareLegacyProposalAsync(host, workspace);
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        OutputDeliveryConfirmationViewModel vm = new(host.CompositionOutputNaming, () => text);
        vm.Open(new(proposal, false, proposal.OutputPreparation.AdditionalDeliveries.Single(), () => true,
            null, null, null, _ => Task.CompletedTask));
        vm.SetAdditionalDeliveryEnabled(true);
        string acceptedAdditional = vm.AdditionalOutputFileName;

        vm.BeginAdditionalOutputFileNameEdit();
        vm.SetAdditionalOutputFileName("a-only?.bin");
        Assert.False(vm.CanConfirm);
        Assert.Equal(chinese ? "輸入的名稱：「a-only?.bin」（同時匯出純 A code）" : "Entered: “a-only?.bin” (Also export A code only)",
            vm.ValidationMessage.Split('\n')[1]);
        vm.SetAdditionalOutputFileName("CON.bin");
        Assert.Equal(chinese ? "輸入的名稱：「CON.bin」（同時匯出純 A code）" : "Entered: “CON.bin” (Also export A code only)",
            vm.ValidationMessage.Split('\n')[1]);
        vm.SetAdditionalOutputFileName(acceptedAdditional);
        vm.CompleteAdditionalOutputFileNameEdit();

        vm.BeginOutputFileNameEdit();
        vm.SetOutputFileName("main?.bin");
        Assert.Equal(chinese ? "輸入的名稱：「main?.bin」（輸出）" : "Entered: “main?.bin” (Output)",
            vm.ValidationMessage.Split('\n')[1]);
    }
}
