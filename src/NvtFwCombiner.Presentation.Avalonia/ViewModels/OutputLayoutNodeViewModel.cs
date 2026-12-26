using System.Globalization;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal enum MemoryCoverageFillRole
{
    Neutral,
    Dp,
    /// <summary>Normal touch firmware.</summary>
    Tp,
    /// <summary>Backup touch firmware.</summary>
    TpBackup,
    /// <summary>LDC firmware.</summary>
    Ldc,
    /// <summary>General source or vector data.</summary>
    Source,
    /// <summary>Reference-owned bytes that remain preserved.</summary>
    Kept,
    Conflict,
    /// <summary>CtrlRAM without a more specific reviewed subtype.</summary>
    CtrlRam,
    /// <summary>NF CtrlRAM.</summary>
    CtrlRamNf,
    /// <summary>Normal CtrlRAM.</summary>
    CtrlRamNormal,
    /// <summary>MP CtrlRAM.</summary>
    CtrlRamMp,
    /// <summary>VN CtrlRAM.</summary>
    CtrlRamVn,
    /// <summary>Vector CtrlRAM.</summary>
    CtrlRamVector,
    DiffDlm,
}

/// <summary>One localized display fact, formatted from an existing typed memory projection.</summary>
internal sealed record MemoryRegionFact(string Label, string Value);

/// <summary>One presentation of a display node, shared by its segment and row.</summary>
internal sealed class OutputLayoutNodeViewModel
{
    private OutputLayoutNodeViewModel(MemoryLayoutNode node, ShellTextResources text,
        Func<MemoryLayoutNode, string> inputTitle, Func<FirmwareRegion, string> regionName,
        IReadOnlyDictionary<string, IReadOnlyList<MemoryRegionFact>>? problems,
        string[] ancestors, string? source, string? fill, int shade, MemoryLayoutSnapshot? layout, Func<MemoryLayoutNode, string?>? fileFill)
    {
        Node = node;
        Id = node.Id;
        Length = node.Length;
        IsHatched = node.Kind == MemoryLayoutNodeKind.Gap;
        DisplayName = node.Kind is MemoryLayoutNodeKind.Input or MemoryLayoutNodeKind.Bank ||
            node is { Kind: MemoryLayoutNodeKind.Region, File: MemoryArtifactKind.Ldc, BankId: not null, Declaration: null } ? inputTitle(node)
            : node.Declaration is { } declaration ? regionName(declaration)
            : node.Kind == MemoryLayoutNodeKind.Gap ? text.Get(ancestors.Length == 0 ? "OutputLayoutUnassigned" : "OutputLayoutUnnamed")
            : inputTitle(node);
        Ranges = [.. node.Ranges.SelectMany(range => SplitAtBanks(range, layout))
            .Select(range => OutputLayoutPanelText.NodeRange(range.Start, range.EndExclusive))];
        AddressText = Ranges.Count == 1 ? Ranges[0] : text.Format("OutputLayoutRangeCount", Ranges.Count);
        HexLength = OutputLayoutPanelText.Address(Length);
        KiBText = OutputLayoutPanelText.KiB(Length);
        FillBrushKey = fileFill?.Invoke(node) ?? (node.File is { } file
            ? $"NfcMemory{UiCompositionRunner.ResolveFileFillRole(file)}FillBrush"
            : fill ?? "NfcMemoryNeutralFillBrush");
        ShadeOpacity = node.Kind == MemoryLayoutNodeKind.Region ? (shade % 3) switch { 1 => 0.12, 2 => 0.24, _ => 0 } : 0;
        source = layout?.WorkflowId == ExperienceIds.CtrlRamReplace ? inputTitle(node)
            : node.Kind == MemoryLayoutNodeKind.Input ? DisplayName : source;
        (bool initialized, string initialization, _) = text.GetMemoryUnassignedSource(IsHatched ? layout?.BlankFillByte : null);
        var facts = new List<MemoryRegionFact>
        {
            new(initialized ? text.MemoryInitializationLabel : text.OutputLayoutFromLabel, initialized ? initialization : source ?? DisplayName),
        };
        string path = string.Join(" › ", ancestors);
        if (path.Length > 0 && path != source && path != ancestors[0]) { facts.Add(new(text.Get("OutputLayoutPath"), path)); }
        facts.Add(new(text.OutputLayoutBytesLabel, Length.ToString("N0", CultureInfo.InvariantCulture)));
        if (!IsHatched && layout?.GeometryKind == MemoryLayoutGeometryKind.PhysicalMap)
        {
            facts.Add(new(text.Get("OutputLayoutDefinedBy"), text.Get(layout.IsProfileDefinition ? "OutputLayoutIcProfile" : "OutputLayoutFlashMap")));
        }
        if (node.Children.Count == 0 && DisplayName.Contains('*', StringComparison.Ordinal))
        {
            facts.Add(new(text.Get("OutputLayoutOta"), text.Get("OutputLayoutNotUpdatable")));
        }
        if (layout?.WorkflowId == ExperienceIds.CtrlRamReplace && node.Children.Count == 0)
        {
            facts.Add(new(text.Get("OutputLayoutResult"), text.Get(node.Coverage.Any(segment => !segment.IsReferenceContent)
                ? "OutputLayoutReplaced" : "OutputLayoutRetained")));
        }
        facts.AddRange(node.EndFlags.Select(flag => new MemoryRegionFact(text.GetMemoryEndFlagTitle(flag),
            text.FormatMemoryEndFlag(flag) + (flag.IsPending ? " · " + OutputLayoutPanelText.NodeRange(
                flag.OutputRange.Range.Start, flag.OutputRange.Range.EndExclusive) : string.Empty))));
        Facts = facts.AsReadOnly();
        Problems = problems?.GetValueOrDefault(node.Id) ?? [];
        int named = 0;
        Children = [.. node.Children.Select(child => new OutputLayoutNodeViewModel(child, text, inputTitle,
            regionName, problems, [.. ancestors, DisplayName], source, FillBrushKey,
            child.Kind == MemoryLayoutNodeKind.Gap ? 0 : named++, layout, fileFill))];
        HasProblem = Problems.Count > 0 || Children.Any(child => child.HasProblem);
        HasWarning = node.EndFlags.Any(flag => flag.IsMismatch) || node.Coverage.Any(segment => segment.DiagnosticSeverity == MemoryDiagnosticSeverity.Warning);
        ProblemLabel = HasProblem ? text.Get("OutputLayoutConflict") : HasWarning ? text.Get("OutputLayoutWarning") : string.Empty;
    }

    // Adjacent content of two banks is one stored range, but the reader places it by bank.
    private static IEnumerable<ByteRange> SplitAtBanks(ByteRange range, MemoryLayoutSnapshot? layout)
    {
        long start = range.Start;
        foreach (long boundary in (layout?.Banks ?? []).Select(bank => bank.Range.Start)
            .Where(boundary => boundary > range.Start && boundary < range.EndExclusive).Order())
        {
            yield return ByteRange.FromStartEndExclusive(start, boundary);
            start = boundary;
        }
        yield return ByteRange.FromStartEndExclusive(start, range.EndExclusive);
    }

    internal MemoryLayoutNode Node { get; }
    internal bool Intersects(IReadOnlyList<OutputLayoutDisplayRange> ranges)
    {
        return ranges.Any(range => range.Space == Node.AddressSpaceId && Node.Ranges.Any(part => part.Start < range.EndExclusive && range.Start < part.EndExclusive));
    }
    public bool HasWarning { get; private set; }
    public string ProblemLabel { get; private set; } = string.Empty;
    public string Id { get; }
    public string DisplayName { get; }
    public string AddressText { get; }
    public string HexLength { get; }
    public string KiBText { get; }
    public long Length { get; }
    public string FillBrushKey { get; }
    public double ShadeOpacity { get; }
    public bool IsHatched { get; }
    public bool HasProblem { get; private set; }
    internal void ApplyProblems(IReadOnlyDictionary<string, MemoryLayoutNodeProblems> problems, ShellTextResources text,
        IReadOnlyDictionary<string, OutputLayoutNodeViewModel>? nodes = null)
    {
        foreach (OutputLayoutNodeViewModel child in Children) { child.ApplyProblems(problems, text, nodes); }
        MemoryLayoutNodeProblems problem = problems[Id];
        if (problem.Conflicts.Count > 0 && nodes is not null)
        {
            Problems = [.. problem.Conflicts.SelectMany(conflict => new MemoryRegionFact[]
            {
                new(text.Get("OutputLayoutOverlap"), OutputLayoutPanelText.NodeRange(conflict.Range.Start, conflict.Range.EndExclusive)
                    + " · " + OutputLayoutPanelText.KiB(conflict.Range.Length)),
                new(text.Get("OutputLayoutWith"), nodes[conflict.OtherNodeId].DisplayName),
            }).Distinct()];
        }
        HasProblem = problem.Severity == MemoryDiagnosticSeverity.Error || problem.Conflicts.Count > 0 || Children.Any(child => child.HasProblem);
        HasWarning = Node.EndFlags.Any(flag => flag.IsMismatch) || problem.Severity == MemoryDiagnosticSeverity.Warning || Children.Any(child => child.HasWarning);
        ProblemLabel = HasProblem ? text.Get("OutputLayoutConflict") : HasWarning ? text.Get("OutputLayoutWarning") : string.Empty;
    }
    public string AccessibleName => string.Join(", ", new[] { $"{DisplayName}, {AddressText}, {KiBText}" }
        .Concat(Facts.Skip(Facts.Count - Node.EndFlags.Count).Select(fact => fact.Label + ": " + fact.Value)));
    public IReadOnlyList<string> Ranges { get; }
    public IReadOnlyList<MemoryRegionFact> Facts { get; }
    public IReadOnlyList<MemoryRegionFact> Problems { get; private set; }
    public IReadOnlyList<OutputLayoutNodeViewModel> Children { get; }

    /// <summary>Name resolvers use the shell input-title helper and the caller's declared-region display source.</summary>
    internal static IReadOnlyList<OutputLayoutNodeViewModel> Create(IReadOnlyList<MemoryLayoutNode> nodes,
        ShellTextResources text, Func<MemoryLayoutNode, string> inputTitle, Func<FirmwareRegion, string> regionName,
        IReadOnlyDictionary<string, IReadOnlyList<MemoryRegionFact>>? problems = null, MemoryLayoutSnapshot? layout = null, Func<MemoryLayoutNode, string?>? fileFill = null)
    {
        return [.. nodes.Select(node => new OutputLayoutNodeViewModel(node, text, inputTitle, regionName, problems, [], null, null, 0, layout, fileFill))];
    }

    /// <summary>Uses existing input-area facts to reuse the canonical shell input-title policy.</summary>
    internal static IReadOnlyList<OutputLayoutNodeViewModel> Create(IReadOnlyList<MemoryLayoutNode> nodes,
        ShellTextResources text, IReadOnlyList<MemoryLayoutInputArea> inputs, bool ab,
        Func<FirmwareRegion, string> regionName,
        IReadOnlyDictionary<string, IReadOnlyList<MemoryRegionFact>>? problems = null)
    {
        return Create(nodes, text, node => OutputLayoutPanelText.InputTitle(
            inputs.First(input => input.SourceSlotId == node.SourceSlotId), ab), regionName, problems);
    }
}
