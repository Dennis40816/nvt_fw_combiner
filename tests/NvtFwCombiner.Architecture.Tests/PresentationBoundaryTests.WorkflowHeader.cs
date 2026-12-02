using System.Xml.Linq;

namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class PresentationBoundaryTests
{
    /// <summary>Workflow titles, mode templates and the evidence trio have one shared markup owner.</summary>
    [Fact]
    public void WorkflowPageHeaderAndEvidenceTrioHaveOneDefinition()
    {
        (string Path, XDocument Document)[] markup = WorkflowMarkup();
        (string Path, XElement Element)[] headers = [.. markup.SelectMany(file =>
            file.Document.Descendants().Where(element => ContainsWorkflowHeader(element) &&
                !element.Elements().Any(ContainsWorkflowHeader)).Select(element => (file.Path, element)))];
        Assert.Equal("Views/WorkflowPageHeader.axaml", Assert.Single(headers).Path);
        string[] states = ["success", "review", "info"];
        (string Path, XElement Element) trio = Assert.Single(markup.SelectMany(file =>
            file.Document.Descendants().Where(element => states.All(state => element.Elements().Any(child =>
                (string?)child.Attribute("Classes") == $"compactBadge neutralBadge reportBadge {state}")))
                .Select(element => (file.Path, element))));
        Assert.Equal("Views/WorkflowPageHeader.axaml", trio.Path);
        foreach (string state in states)
        {
            XElement badge = Assert.Single(trio.Element.Elements(), element =>
                (string?)element.Attribute("Classes") == $"compactBadge neutralBadge reportBadge {state}");
            Assert.NotNull(badge.Attribute("ToolTip.Tip"));
        }
        XElement[] uses = [.. markup.SelectMany(file => file.Document.Descendants())
            .Where(static element => element.Name.LocalName == "WorkflowPageHeader")];
        Assert.Equal(2, uses.Length);
        Assert.All(uses, element => Assert.Equal("{Binding ModeEvidence}", (string?)element.Attribute("Evidence")));
        string viewModels = Path.Combine(Root.FullName, "src", "NvtFwCombiner.Presentation.Avalonia", "ViewModels");
        foreach (string workflow in (string[])["Merge", "Replace"])
        {
            string source = File.ReadAllText(Path.Combine(viewModels, workflow + "PresentationViewModel.State.cs"));
            Assert.Contains("WorkflowEvidenceBadge.From(Selected" + workflow + "WorkflowReadiness, Text)", source, StringComparison.Ordinal);
            Assert.DoesNotContain(".HasReviewedEvidence", source, StringComparison.Ordinal);
            Assert.DoesNotContain(".IsEvidencePending", source, StringComparison.Ordinal);
        }
    }

    /// <summary>Both folder entries delegate to BuildResult; no XAML client may recreate the latest-path reveal.</summary>
    [Fact]
    public void LatestOutputFolderHasOneCommandOwner()
    {
        (string Path, XDocument Document)[] markup = WorkflowMarkup();
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XElement rail = Assert.Single(markup.Single(file => file.Path == "Views/BuildActions.axaml").Document.Descendants(),
            element => (string?)element.Attribute(x + "Name") == "LatestOutputButton");
        XElement notice = Assert.Single(markup.Single(file => file.Path == "Views/BuildCompletedNotice.axaml").Document.Descendants(),
            element => (string?)element.Attribute("Content") == "{Binding Text.BuildCompletedOpenFolderLabel}");
        Assert.All([rail, notice], element =>
        {
            Assert.Equal("{Binding BuildResult.RevealOutputCommand}", (string?)element.Attribute("Command"));
            Assert.Null(element.Attribute("CommandParameter"));
        });
        Assert.DoesNotContain(markup.SelectMany(file => file.Document.Descendants()), element =>
            ((string?)element.Attribute("CommandParameter"))?.Contains("LatestCommittedOutputPath", StringComparison.Ordinal) == true);
        string presentation = Path.Combine(Root.FullName, "src", "NvtFwCombiner.Presentation.Avalonia");
        string[] revealCalls = [.. Directory.EnumerateFiles(Path.Combine(presentation, "ViewModels"), "*.cs")
            .SelectMany(path => RevealCallPattern().Matches(File.ReadAllText(path))
                .Select(match => Path.GetFileName(path) + ":" + match.Groups[1].Value.Trim()))
            .Order(StringComparer.Ordinal)];
        string[] expected = ["BuildResultViewModel.cs:LatestCommittedOutputPath", "MainWindowViewModel.BuildCompleted.cs:filePath"];
        Assert.Equal(expected, revealCalls);
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"TryRevealFile\s*\(([^)]*)\)")]
    private static partial System.Text.RegularExpressions.Regex RevealCallPattern();

    private static bool ContainsWorkflowHeader(XElement element)
    {
        XElement[] content = [.. element.DescendantsAndSelf()];
        return content.Any(child => (string?)child.Attribute("Classes") == "pageTitle") &&
            content.Any(child => (string?)child.Attribute("Classes") == "pageSubtitle") &&
            content.Any(child => ((string?)child.Attribute("Text"))?.Contains(
                "WorkflowModeDisplayConverters.DisplayName", StringComparison.Ordinal) == true);
    }

    private static (string Path, XDocument Document)[] WorkflowMarkup()
    {
        string presentation = Path.Combine(Root.FullName, "src", "NvtFwCombiner.Presentation.Avalonia");
        return [.. Directory.EnumerateFiles(presentation, "*.axaml", SearchOption.AllDirectories)
            .Select(path => (Path: Path.GetRelativePath(presentation, path).Replace('\\', '/'), FullPath: path))
            .Where(static file => !file.Path.StartsWith("bin/", StringComparison.Ordinal) &&
                !file.Path.StartsWith("obj/", StringComparison.Ordinal))
            .Select(static file => (file.Path, XDocument.Load(file.FullPath)))];
    }
}
