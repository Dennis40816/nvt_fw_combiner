using System.Xml.Linq;

namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class PresentationBoundaryTests
{
    /// <summary>Standard slots and customized sources cannot fork the input-card chrome.</summary>
    [Fact]
    public void StandardAndCustomizedSourcesHaveOneInputCardDefinition()
    {
        (string Path, XDocument Document)[] markup = WorkflowMarkup();
        string[] tokens = ["firmwareSlot", "firmwareSlotTitle", "slotStateAction"];
        foreach (string token in tokens)
        {
            (string Path, XElement Element)[] definitions = [.. markup.SelectMany(file => file.Document.Descendants()
                .Where(element => ((string?)element.Attribute("Classes") ?? string.Empty)
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(token, StringComparer.Ordinal))
                .Select(element => (file.Path, element)))];
            Assert.Equal("Views/FirmwareSlotCard.axaml", Assert.Single(definitions).Path);
        }
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        foreach (string name in (string[])["SlotLayout", "SlotActions", "SlotFileName", "BrowseButton", "ClearButton"])
        {
            // Other picker surfaces may use BrowseButton, so pin the input-card definitions by title/drop-zone.
            IEnumerable<(string Path, XDocument Document)> cards = markup.Where(file =>
                file.Document.Descendants().Any(element => ((string?)element.Attribute("Classes"))?.Contains(
                    "firmwareSlotTitle", StringComparison.Ordinal) == true));
            Assert.Equal("Views/FirmwareSlotCard.axaml", Assert.Single(cards, file =>
                file.Document.Descendants().Any(element => (string?)element.Attribute(x + "Name") == name)).Path);
        }
        XElement source = markup.Single(file => file.Path == "Views/GeneralMergeSources.axaml").Document.Root!;
        _ = Assert.Single(source.Descendants(), element => element.Name.LocalName == "FirmwareSlotCard");
        Assert.DoesNotContain(source.Descendants(), element => element.Name.LocalName == "GeneralMappingRow");
        Assert.DoesNotContain(markup.Single(file => file.Path == "Views/GeneralMappingRow.axaml").Document.Descendants(),
            element => ((string?)element.Attribute("DataType"))?.Contains("GeneralMergeMappingViewModel", StringComparison.Ordinal) == true);
        Assert.Contains(markup.Where(file => file.Path.StartsWith("Resources/", StringComparison.Ordinal))
            .SelectMany(file => file.Document.Descendants()), element => element.Name.LocalName == "FirmwareSlotCard");
        Assert.DoesNotContain(markup.Single(file => file.Path == "Views/GeneralMergeSourceFields.axaml").Document.Descendants(),
            element => element.Name.LocalName == "Button");
    }
}
