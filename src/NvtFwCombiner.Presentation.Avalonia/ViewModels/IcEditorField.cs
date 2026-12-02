using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class IcEditorField : ObservableObject
{
    private readonly Action _edited;
    private readonly IcEditorText _text;

    public IcEditorField(IcFileField source, IcEditorText text, Action edited, bool storedModified)
    {
        Source = source;
        _text = text;
        _edited = edited;
        Draft = Format(source.Value);
        StoredModified = storedModified;
        Choices = [.. source.AllowedValues.Select(static value => new IcEditorChoice(value, Format(value)))];
    }

    public IcFileField Source { get; }
    public string Id => Source.Id;
    public string Label => _text.Label(Source.LabelKey);
    public string? RowLabel { get; set; }
    public bool IsEditable => Source.IsEditable && Source.Kind is IcFileFieldKind.Text or IcFileFieldKind.Numeric or IcFileFieldKind.Flag;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMark))]
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    public partial bool StoredModified { get; set; }
    public double HeaderWidth { get; set; } = 150;
    public string RestoreLabel => _text.RestoreField;
    // A number is compared by value, so retyping it in decimal or without padding is not a change.
    public bool IsChanged => Source.Value is RuleValue.Number number ? ParsedValue != number : Draft != Format(Source.Value);
    public bool HasMark => IsChanged || StoredModified;
    public bool HasIssue => Issue.Length > 0;
    public string ReadOnlyReason => Source.ReadOnlyReason is { } reason
        ? _text.Message(reason) : _text.Label("ic.field.read-only");
    public string AccessibleName => (RowLabel is null ? Label : RowLabel + " · " + Label) + (IsEditable ? string.Empty : " · " + ReadOnlyReason) +
        (HasMark ? " · " + _text.Changed : string.Empty) + (HasIssue ? " · " + Issue : string.Empty);
    public IReadOnlyList<IcEditorChoice> Choices { get; }

    [ObservableProperty]
    public partial string Draft { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIssue))]
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    public partial string Issue { get; set; } = string.Empty;

    public IcEditorChoice? Choice
    {
        get => Choices.FirstOrDefault(choice => choice.Value == ParsedValue);
        set
        {
            if (value is not null)
            {
                Draft = value.Label;
            }
        }
    }

    public bool Flag
    {
        get => Draft == bool.TrueString;
        set => Draft = value.ToString();
    }

    public RuleValue? ParsedValue
    {
        get
        {
            if (Source.Kind == IcFileFieldKind.Numeric)
            {
                // The shared codec reads "0x" hex and plain decimal; the second parse keeps negative decimals.
                return AuthoringByteRangeCodec.TryParseNonNegativeLong(Draft, out long number) ||
                    long.TryParse(Draft, NumberStyles.Integer, CultureInfo.InvariantCulture, out number)
                    ? new RuleValue.Number(number) : null;
            }
            return Source.Kind == IcFileFieldKind.Flag ? new RuleValue.Flag(Flag) : new RuleValue.Text(Draft);
        }
    }

    partial void OnDraftChanged(string value)
    {
        OnPropertyChanged(nameof(IsChanged));
        OnPropertyChanged(nameof(HasMark));
        OnPropertyChanged(nameof(AccessibleName));
        OnPropertyChanged(nameof(Choice));
        OnPropertyChanged(nameof(Flag));
        _edited();
    }

    internal static string Format(RuleValue? value)
    {
        return value switch
        {
            // Hex by default, padded like the Hex editor's addresses.
            RuleValue.Number { Value: >= 0 } number => AuthoringByteRangeCodec.FormatHex(number.Value, 6),
            RuleValue.Number number => number.Value.ToString(CultureInfo.InvariantCulture),
            RuleValue.Flag flag => flag.Value.ToString(),
            RuleValue.Text text => text.Value,
            _ => string.Empty,
        };
    }
}

internal sealed record IcEditorChoice(RuleValue Value, string Label);
