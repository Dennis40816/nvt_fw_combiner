using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Publishes the shared display tree and the host-owned panel chrome.</summary>
internal sealed partial class OutputLayoutPanelPresenter
{
    private readonly OutputLayoutPanel _owner;
    private readonly OutputLayoutRowList _tree;
    private bool _byBank;

    internal OutputLayoutPanelPresenter(OutputLayoutPanel owner)
    {
        _owner = owner;
        _tree = Find<OutputLayoutRowList>("LayoutTree");
        _tree.PropertyChanged += (_, change) =>
        {
            if (change.Property == OutputLayoutRowList.OpenPathProperty || change.Property == OutputLayoutRowList.NodesProperty) { RefreshLegend(); }
        };
        Rebuild();
    }

    private OutputLayoutPanelText Text => OutputLayoutPanelText.From(_owner.Labels ?? _owner.Model?.Text);
    private T Find<T>(string name) where T : Control
    {
        return _owner.FindControl<T>(name)!;
    }

    internal void Rebuild()
    {
        OutputLayoutPanelModel? model = _owner.Model;
        Find<TextBlock>("LayoutTitle").Text = Text.Title;
        TextBlock capacity = Find<TextBlock>("LayoutCapacity");
        capacity.Inlines!.Clear();
        string[] total = (model?.HeaderCapacity ?? string.Empty).Split(" · ", 2, StringSplitOptions.None);
        capacity.Inlines.Add(new Run(total[0]) { FontWeight = FontWeight.SemiBold });
        if (total.Length > 1)
        {
            var size = new Run(" · " + total[1]);
            OutputLayoutVisuals.Resource(size, Run.ForegroundProperty, "NfcMemoryTextSecondaryBrush");
            capacity.Inlines.Add(size);
        }
        TextBlock device = Find<TextBlock>("LayoutDevice");
        if (model?.Layout?.BlankFillByte is { } fill && fill != 0xFF)
        {
            device.Text = null;
            device.Inlines!.Clear();
            device.Inlines.Add(new Run(model.DeviceLabel + " · Fill "));
            var value = new Run(FormattableString.Invariant($"0x{fill:X2}")) { FontSize = 10 };
            OutputLayoutVisuals.Resource(value, Run.FontFamilyProperty, "NfcTechnicalFontFamily");
            device.Inlines.Add(value);
        }
        else
        {
            device.Inlines!.Clear();
            device.Text = model?.DeviceLabel;
        }
        TextBlock issues = Find<TextBlock>("LayoutIssues");
        issues.Text = model is { BlockingInputIssueCount: > 0 }
            ? Text.Shell.FormatBlockedByInputIssues(model.BlockingInputIssueCount)
            : Text.Shell.Format("OutputLayoutProblemsCount", (model?.WarningCount ?? 0) + (model?.ErrorCount ?? 0));
        issues.Classes.Set("error", model is { ErrorCount: > 0 });
        issues.Classes.Set("warning", model is { WarningCount: > 0 });
        BuildInputErrors(model);
        BuildNotice(model?.Notice);
        SharedInputHintRow hint = Find<SharedInputHintRow>("LayoutSharedHint");
        hint.Labels = _owner.Labels ?? model?.Text;
        hint.Hint = model?.SharedInputHint;
        ContentControl bankSlot = Find<ContentControl>("LayoutBank");
        bankSlot.Content = null;
        if (model?.BankNodes.Count > 0)
        {
            var grouping = new OutputLayoutBankSwitch
            {
                CanSwitchBanks = true,
                IsViewingBankB = _byBank,
                BankALabel = Text.Shell.Get("OutputLayoutByFile"),
                BankBLabel = Text.Shell.Get("OutputLayoutByBank"),
                Labels = _owner.Labels ?? model.Text,
            };
            grouping.SetChoiceLabels(grouping.BankALabel, grouping.BankBLabel);
            grouping.PropertyChanged += (_, change) =>
            {
                if (change.Property != OutputLayoutBankSwitch.IsViewingBankBProperty) { return; }
                _byBank = grouping.IsViewingBankB;
                _tree.OpenPath = [];
                Rebuild();
            };
            bankSlot.Content = grouping;
        }
        if (model?.Bank is { } bank)
        {
            var selector = new OutputLayoutBankSwitch
            {
                CanSwitchBanks = true,
                IsViewingBankB = bank.IsViewingBankB,
                BankALabel = bank.BankALabel,
                BankBLabel = bank.BankBLabel,
                Labels = _owner.Labels ?? model.Text,
            };
            selector.PropertyChanged += (_, change) =>
            {
                if (change.Property == OutputLayoutBankSwitch.IsViewingBankBProperty &&
                    selector.IsViewingBankB != bank.IsViewingBankB)
                {
                    bank.SelectBankCommand.Execute(selector.IsViewingBankB);
                }
            };
            bankSlot.Content = selector;
        }
        bankSlot.IsVisible = bankSlot.Content is not null;
        _tree.IsVisible = model is { CanShowMap: true };
        IReadOnlyList<string> path = _tree.OpenPath;
        _tree.Nodes = _byBank && model?.BankNodes.Count > 0 ? model.BankNodes : model?.Nodes ?? [];
        if (!_tree.IsVisible) { _tree.OpenPath = path; }
        RefreshIssueSelection();
        StackPanel problems = Find<StackPanel>("LayoutProblems");
        problems.Children.Clear();
        var listed = new HashSet<string>(StringComparer.Ordinal);
        foreach (OutputLayoutNodeViewModel root in _tree.Nodes)
        {
            foreach (OutputLayoutNodeViewModel node in root.Children.Count > 0 ? root.Children : [root])
            {
                if (!node.HasProblem && !node.HasWarning) { continue; }
                string overlap = node.Problems.FirstOrDefault(fact => fact.Label == Text.Shell.Get("OutputLayoutOverlap"))?.Value ?? string.Empty;
                string other = node.Problems.FirstOrDefault(fact => fact.Label == Text.Shell.Get("OutputLayoutWith"))?.Value ?? string.Empty;
                string[] sides = [node.DisplayName, other];
                Array.Sort(sides, StringComparer.Ordinal);
                if (overlap.Length > 0 && !listed.Add(overlap + string.Join("|", sides))) { continue; }
                string detail = overlap.Length > 0 ? overlap + " · " + Text.Shell.Format("OutputLayoutAnd", sides[0], sides[1])
                    : node.DisplayName + " · " + node.ProblemLabel;
                var button = new Button
                {
                    Classes = { "outputLayoutProblem" },
                    Content = new StackPanel
                    {
                        Children =
                        {
                            new TextBlock { Text = node.ProblemLabel, FontSize = 12, FontWeight = FontWeight.SemiBold },
                            OutputLayoutVisuals.Text(detail, "layoutNodeAddress"),
                        },
                    },
                    HorizontalContentAlignment = global::Avalonia.Layout.HorizontalAlignment.Stretch,
                };
                if (node.HasProblem) { OutputLayoutVisuals.Resource(button, Button.ForegroundProperty, "NfcCriticalBorderBrush"); }
                OutputLayoutVisuals.Name(button, node.AccessibleName, "OutputLayout.Problem." + node.Id);
                button.Click += (_, _) => { _tree.OpenPath = root.Id == node.Id ? [root.Id] : [root.Id, node.Id]; };
                problems.Children.Add(button);
            }
        }
        issues.IsVisible = problems.Children.Count == 0;
        Find<Border>("LayoutProblemSummary").IsVisible = issues.IsVisible;
    }

    // The legend explains the asterisk, so it shows only while a drawn name carries one.
    private void RefreshLegend()
    {
        TextBlock legend = Find<TextBlock>("LayoutLegend");
        legend.Text = Text.Shell.Get("OutputLayoutOtaLegend");
        IReadOnlyList<OutputLayoutNodeViewModel> level = _tree.Nodes;
        bool marked = level.Any(Marked);
        foreach (string id in _tree.OpenPath)
        {
            level = level.FirstOrDefault(node => node.Id == id)?.Children ?? [];
            marked |= level.Any(Marked);
        }
        legend.IsVisible = _tree.IsVisible && marked;

        static bool Marked(OutputLayoutNodeViewModel node)
        {
            return !node.IsHatched && node.DisplayName.Contains('*', StringComparison.Ordinal);
        }
    }

    internal void RefreshIssueSelection()
    {
        _tree.IssueRanges = _owner.SelectedIssueRanges ?? [];
        if (_owner.SelectedIssueRanges is not { Count: > 0 } ranges || _owner.Model is null) { return; }
        foreach (OutputLayoutNodeViewModel root in _tree.Nodes)
        {
            OutputLayoutNodeViewModel? child = root.Children.FirstOrDefault(node => node.Intersects(ranges));
            if (child is not null) { _tree.OpenPath = [root.Id, child.Id]; return; }
            if (root.Intersects(ranges)) { _tree.OpenPath = [root.Id]; return; }
        }
    }

    internal void SelectInput(string slot)
    {
        foreach (OutputLayoutNodeViewModel root in _tree.Nodes)
        {
            OutputLayoutNodeViewModel? child = root.Children.FirstOrDefault(node => node.Node.SourceSlotId == slot);
            if (child is not null) { _tree.OpenPath = [root.Id, child.Id]; return; }
            if (root.Node.SourceSlotId == slot) { _tree.OpenPath = [root.Id]; return; }
        }
    }

}
