using Avalonia.Headless.XUnit;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class OutputConfirmationTests
{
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
            ShellTextResources text = ShellTextResources.For(language);
            OutputDeliveryConfirmationViewModel vm = new(naming, () => text);
            vm.Open(new(proposal, false, null, () => true, null, null, null, _ => Task.CompletedTask));
            vm.SetParentDirectory(workspace.Root);
            vm.SetBundleEnabled(true);
            vm.SetBundleFolderName("release");

            Assert.False(vm.CanConfirm);
            Assert.Equal(text.Format(key, workspace.Root, "release", $"“{vm.DeliveryOutputFileName}”, “release”"),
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
}
