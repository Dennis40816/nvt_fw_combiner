using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace NvtFwCombiner.Presentation.Avalonia.Behaviors;

/// <summary>Canonical hexadecimal text formats used by technical editor inputs.</summary>
public enum HexTextInputMode
{
    /// <summary>No hexadecimal normalization is applied.</summary>
    None,

    /// <summary>Canonical address with a lowercase 0x prefix and uppercase digits.</summary>
    Address,

    /// <summary>One uppercase two-digit byte without a prefix.</summary>
    Byte,

    /// <summary>Uppercase byte text that retains Excel-friendly whitespace and comma separators.</summary>
    ByteSequence,
}

/// <summary>
/// Normalizes hexadecimal TextBox input at one shared presentation boundary. Firmware parsing and
/// byte execution remain owned by the application layer.
/// </summary>
public sealed class HexTextInputBehavior : AvaloniaObject
{
    /// <summary>Identifies the canonical hexadecimal format applied to a TextBox.</summary>
    public static readonly AttachedProperty<HexTextInputMode> ModeProperty =
        AvaloniaProperty.RegisterAttached<HexTextInputBehavior, TextBox, HexTextInputMode>("Mode");

    /// <summary>
    /// Output length text inherited by address inputs. An unfocused input is zero-padded to its hexadecimal
    /// width, at least five digits; without it the digits stay as typed.
    /// </summary>
    public static readonly AttachedProperty<string?> AddressWidthSourceProperty =
        AvaloniaProperty.RegisterAttached<HexTextInputBehavior, Control, string?>("AddressWidthSource", inherits: true);

    private static readonly AttachedProperty<bool> IsNormalizingProperty =
        AvaloniaProperty.RegisterAttached<HexTextInputBehavior, TextBox, bool>("IsNormalizing");

    static HexTextInputBehavior()
    {
        _ = ModeProperty.Changed.AddClassHandler<TextBox>(OnModeChanged);
        _ = AddressWidthSourceProperty.Changed.AddClassHandler<TextBox>(static (textBox, _) => PadAddress(textBox));
    }

    private HexTextInputBehavior()
    {
    }

    /// <summary>Gets the hexadecimal input mode attached to a TextBox.</summary>
    public static HexTextInputMode GetMode(AvaloniaObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return element.GetValue(ModeProperty);
    }

    /// <summary>Sets the hexadecimal input mode attached to a TextBox.</summary>
    public static void SetMode(AvaloniaObject element, HexTextInputMode value)
    {
        ArgumentNullException.ThrowIfNull(element);
        _ = element.SetValue(ModeProperty, value);
    }

    /// <summary>Gets the output length that sets the padded address width.</summary>
    public static string? GetAddressWidthSource(AvaloniaObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return element.GetValue(AddressWidthSourceProperty);
    }

    /// <summary>Sets the output length that sets the padded address width.</summary>
    public static void SetAddressWidthSource(AvaloniaObject element, string? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        _ = element.SetValue(AddressWidthSourceProperty, value);
    }

    /// <summary>True when two address texts differ only in leading zeros, as the padding above rewrites them.</summary>
    internal static bool KeepsAddressValue(string? before, string after)
    {
        return before is { Length: > 2 } && after.Length > 2 &&
            before.StartsWith("0x", StringComparison.Ordinal) && after.StartsWith("0x", StringComparison.Ordinal) &&
            before.AsSpan(2).TrimStart('0').SequenceEqual(after.AsSpan(2).TrimStart('0'));
    }

    private static void OnModeChanged(TextBox textBox, AvaloniaPropertyChangedEventArgs e)
    {
        textBox.TextChanged -= TextBox_OnTextChanged;
        textBox.LostFocus -= TextBox_OnLostFocus;
        if (e.NewValue is HexTextInputMode mode && mode != HexTextInputMode.None)
        {
            textBox.TextChanged += TextBox_OnTextChanged;
            textBox.LostFocus += TextBox_OnLostFocus;
            Normalize(textBox, mode);
            PadAddress(textBox);
        }
    }

    private static void TextBox_OnLostFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            PadAddress(textBox);
        }
    }

    private static void PadAddress(TextBox textBox)
    {
        string text = textBox.Text ?? string.Empty;
        if (textBox.IsFocused || GetMode(textBox) != HexTextInputMode.Address ||
            textBox.GetValue(AddressWidthSourceProperty) is not { } widthSource ||
            text.Length <= 2 || !text.StartsWith("0x", StringComparison.Ordinal))
        {
            return;
        }

        int digits = Math.Max(5, NormalizeAddress(widthSource, 0).Text[2..].TrimStart('0').Length);
        // Trim first: zeros added for a longer output length must go when the length shrinks.
        string padded = "0x" + text[2..].TrimStart('0').PadLeft(digits, '0');
        if (string.Equals(text, padded, StringComparison.Ordinal))
        {
            return;
        }

        _ = textBox.SetValue(IsNormalizingProperty, true);
        try
        {
            textBox.Text = padded;
        }
        finally
        {
            _ = textBox.SetValue(IsNormalizingProperty, false);
        }
    }

    private static void TextBox_OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (sender is TextBox textBox && !textBox.GetValue(IsNormalizingProperty))
        {
            Normalize(textBox, GetMode(textBox));
            PadAddress(textBox);
        }
    }

    private static void Normalize(TextBox textBox, HexTextInputMode mode)
    {
        string source = textBox.Text ?? string.Empty;
        int sourceCaret = Math.Clamp(textBox.CaretIndex, 0, source.Length);
        (string text, int caret) normalized = (source, sourceCaret);
        if (mode == HexTextInputMode.Address)
        {
            normalized = NormalizeAddress(source, sourceCaret);
        }
        else if (mode == HexTextInputMode.Byte)
        {
            normalized = NormalizeByteText(source, sourceCaret, maximumDigits: 2);
        }
        else if (mode == HexTextInputMode.ByteSequence)
        {
            normalized = NormalizeByteSequence(source, sourceCaret);
        }

        (string text, int caret) = normalized;
        if (string.Equals(source, text, StringComparison.Ordinal) && sourceCaret == caret)
        {
            return;
        }

        _ = textBox.SetValue(IsNormalizingProperty, true);
        try
        {
            textBox.Text = text;
            textBox.CaretIndex = Math.Clamp(caret, 0, text.Length);
        }
        finally
        {
            _ = textBox.SetValue(IsNormalizingProperty, false);
        }
    }

    internal static (string Text, int Caret) NormalizeAddress(string source, int caret)
    {
        int bodyStart = source.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? 2 : 0;
        string body = NormalizeHexDigits(source.AsSpan(bodyStart), maximumDigits: 16);
        int bodyCaret = Math.Max(0, caret - bodyStart);
        int digitsBeforeCaret = CountHexDigits(source.AsSpan(bodyStart, Math.Min(bodyCaret, source.Length - bodyStart)));
        return ($"0x{body}", 2 + Math.Min(digitsBeforeCaret, body.Length));
    }

    private static (string Text, int Caret) NormalizeByteText(string source, int caret, int maximumDigits)
    {
        string text = NormalizeHexDigits(source.AsSpan(), maximumDigits);
        int digitsBeforeCaret = CountHexDigits(source.AsSpan(0, caret));
        return (text, Math.Min(digitsBeforeCaret, text.Length));
    }

    private static (string Text, int Caret) NormalizeByteSequence(string source, int caret)
    {
        string text = NormalizeSequence(source.AsSpan());
        int normalizedCaret = NormalizeSequence(source.AsSpan(0, caret)).Length;
        return (text, Math.Min(normalizedCaret, text.Length));
    }

    private static string NormalizeHexDigits(ReadOnlySpan<char> source, int maximumDigits)
    {
        return new string([
            .. source
                .ToArray()
                .Where(Uri.IsHexDigit)
                .Take(maximumDigits)
                .Select(char.ToUpperInvariant),
        ]);
    }

    private static string NormalizeSequence(ReadOnlySpan<char> source)
    {
        return new string([
            .. source
                .ToArray()
                .Where(character => Uri.IsHexDigit(character) || char.IsWhiteSpace(character) || character == ',')
                .Select(character => Uri.IsHexDigit(character) ? char.ToUpperInvariant(character) : character),
        ]);
    }

    private static int CountHexDigits(ReadOnlySpan<char> source)
    {
        int count = 0;
        foreach (char character in source)
        {
            if (Uri.IsHexDigit(character))
            {
                count++;
            }
        }

        return count;
    }
}
