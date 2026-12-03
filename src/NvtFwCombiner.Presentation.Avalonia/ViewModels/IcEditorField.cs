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
        Draft = FormatDraft(source.Value);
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
    // A number is compared by value, so retyping it without padding is not a change.
    public bool IsChanged => Source.Value is RuleValue.Number number ? ParsedValue != number : Draft != Format(Source.Value);
    // The box shows a fixed "0x" before the digits. It steps aside for a typed "0x" and for a negative number.
    public string FixedPrefix => HasHexPrefix(Draft) || IsNegativeText(Draft) ? string.Empty : HexPrefix;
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
                Draft = FormatDraft(value.Value);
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
                // Digits are hexadecimal, with or without "0x". Only a leading minus is read as decimal.
                string text = Draft.Trim();
                bool read = IsNegativeText(text)
                    ? long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long number)
                    : AuthoringByteRangeCodec.TryParseNonNegativeLong(HasHexPrefix(text) ? text : HexPrefix + text, out number);
                return read ? new RuleValue.Number(number) : null;
            }
            return Source.Kind == IcFileFieldKind.Flag ? new RuleValue.Flag(Flag) : new RuleValue.Text(Draft);
        }
    }

    partial void OnDraftChanged(string value)
    {
        OnPropertyChanged(nameof(FixedPrefix));
        OnPropertyChanged(nameof(IsChanged));
        OnPropertyChanged(nameof(HasMark));
        OnPropertyChanged(nameof(AccessibleName));
        OnPropertyChanged(nameof(Choice));
        OnPropertyChanged(nameof(Flag));
        if (!_respelling)
        {
            _edited();
        }
    }

    private const string HexPrefix = "0x";
    private bool _respelling;

    /// <summary>Hands a typed "0x" back to the fixed prefix. Text that is not a number stays as typed.</summary>
    public void AbsorbTypedPrefix()
    {
        if (Source.Kind == IcFileFieldKind.Numeric && HasHexPrefix(Draft) && ParsedValue is not null)
        {
            // The number is the same, so a finished or pending validation stands. This runs when the field
            // loses focus, which a click on Save causes.
            _respelling = true;
            Draft = Draft.Trim()[HexPrefix.Length..];
            _respelling = false;
        }
    }

    private static bool HasHexPrefix(string text)
    {
        return text.TrimStart().StartsWith(HexPrefix, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsNegativeText(string text)
    {
        return text.TrimStart().StartsWith('-');
    }

    private static string FormatDraft(RuleValue? value)
    {
        string text = Format(value);
        return value is RuleValue.Number { Value: >= 0 } ? text[HexPrefix.Length..] : text;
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
