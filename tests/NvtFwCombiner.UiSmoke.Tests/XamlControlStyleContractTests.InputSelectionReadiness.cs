namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>Projects typed selection readiness through the one visible and accessible slot-state surface.</summary>
    [Fact]
    public void FirmwareSlotSelectionReadinessHasLocalizedVisibleAndAccessibleText()
    {
        string slotCard = ReadPresentationFile("Views/FirmwareSlotCard.axaml");

        Assert.Contains(
            "IsVisible=\"{Binding Display.HasSemanticState, ElementName=Root}\"",
            slotCard,
            StringComparison.Ordinal);
        Assert.Contains(
            "Text=\"{Binding Display.SemanticStateLabel, ElementName=Root}\"",
            slotCard,
            StringComparison.Ordinal);
        Assert.Contains(
            "<views:IssueDetailsCard DataContext=\"{Binding IssueCard}\"",
            slotCard,
            StringComparison.Ordinal);
        Assert.Contains(
            "AutomationProperties.Name=\"{Binding Display.SemanticStateAutomationText, ElementName=Root}\"",
            slotCard,
            StringComparison.Ordinal);
        Assert.Contains(
            "AutomationProperties.LiveSetting=\"Polite\"",
            slotCard,
            StringComparison.Ordinal);
    }
}
