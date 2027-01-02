namespace NvtFwCombiner.Cli;

internal enum CliOptionKind
{
    Value,
    Repeatable,
    Flag,
}

/// <summary>One piece of a command line: the text usage shows and the options the parser accepts for it.</summary>
internal sealed record CliTerm(string Text, IReadOnlyList<(string Name, CliOptionKind Kind)> Options)
{
    internal static CliTerm Word(string text)
    {
        return new(text, []);
    }

    internal static CliTerm Value(string name, string placeholder)
    {
        return new($"{name} {placeholder}", [(name, CliOptionKind.Value)]);
    }

    /// <summary>A value option that may be given again; <paramref name="more"/> is how usage says so.</summary>
    internal static CliTerm Many(string name, string placeholder, string more)
    {
        return new($"{name} {placeholder} {more}", [(name, CliOptionKind.Repeatable)]);
    }

    internal static CliTerm Flag(string name)
    {
        return new(name, [(name, CliOptionKind.Flag)]);
    }

    internal static CliTerm All(params CliTerm[] terms)
    {
        return Join(string.Empty, " ", string.Empty, terms);
    }

    internal static CliTerm Optional(params CliTerm[] terms)
    {
        return Join("[", " ", "]", terms);
    }

    internal static CliTerm Group(params CliTerm[] terms)
    {
        return Join("(", " ", ")", terms);
    }

    internal static CliTerm Either(params CliTerm[] choices)
    {
        return Join(string.Empty, " | ", string.Empty, choices);
    }

    /// <summary>Accepted by the parser but not shown, so the command can answer with a specific error.</summary>
    internal static CliTerm Unlisted(params CliTerm[] terms)
    {
        return new(string.Empty, OptionsOf(terms));
    }

    /// <summary>Shown as one phrase that stands for several options.</summary>
    internal static CliTerm Summary(string text, params CliTerm[] terms)
    {
        return new(text, OptionsOf(terms));
    }

    private static CliTerm Join(string open, string separator, string close, CliTerm[] terms)
    {
        string inner = string.Join(
            separator, terms.Select(static term => term.Text).Where(static text => text.Length > 0));
        return new($"{open}{inner}{close}", OptionsOf(terms));
    }

    private static (string Name, CliOptionKind Kind)[] OptionsOf(CliTerm[] terms)
    {
        return [.. terms.SelectMany(static term => term.Options).Distinct()];
    }
}

/// <summary>One command line: its usage text and the option names its parser accepts.</summary>
internal sealed class CliSyntax
{
    internal CliSyntax(string command, params CliTerm[] terms)
    {
        CliTerm line = CliTerm.All([CliTerm.Word("nvt_fw_combiner"), CliTerm.Word(command), .. terms]);
        Usage = line.Text;
        ValueOptions = Names(line, static kind => kind != CliOptionKind.Flag);
        RepeatableOptions = Names(line, static kind => kind == CliOptionKind.Repeatable);
        FlagOptions = Names(line, static kind => kind == CliOptionKind.Flag);
    }

    internal string Usage { get; }

    /// <summary>Every option that takes a value, repeatable ones included.</summary>
    internal IReadOnlyList<string> ValueOptions { get; }

    internal IReadOnlyList<string> RepeatableOptions { get; }

    internal IReadOnlyList<string> FlagOptions { get; }

    private static string[] Names(CliTerm line, Func<CliOptionKind, bool> include)
    {
        return [.. line.Options.Where(option => include(option.Kind)).Select(static option => option.Name)];
    }
}
