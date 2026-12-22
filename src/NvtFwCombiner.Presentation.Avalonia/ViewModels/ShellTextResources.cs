// Resource bags intentionally expose many concise bindable labels; XML comments on each label add noise.
#pragma warning disable CS1591

using System.Globalization;
using System.Resources;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Supported shell text languages.</summary>
internal enum ShellLanguage
{
    /// <summary>English UI text.</summary>
    English,

    /// <summary>Traditional Chinese UI text.</summary>
    ChineseTraditional,
}

/// <summary>Localized text bundle for the production-backed UI shell.</summary>
internal sealed partial class ShellTextResources
{
    private static readonly ResourceManager Resources = new(
        "NvtFwCombiner.Presentation.Avalonia.Resources.ShellText", typeof(ShellTextResources).Assembly);
    private readonly CultureInfo _culture;

    private static readonly Lazy<ShellTextResources> English = new(
        static () => new ShellTextResources(ShellLanguage.English, CultureInfo.InvariantCulture));
    private static readonly Lazy<ShellTextResources> ChineseTraditional = new(
        static () => new ShellTextResources(ShellLanguage.ChineseTraditional, CultureInfo.GetCultureInfo("zh-Hant")));

    // Defaults and fixed technical labels have no language parameter.
    internal static ShellTextResources Neutral => English.Value;

    // Application descriptions and original blocker details are supplied in English only.
    internal bool UseOriginalEnglishText => Language == ShellLanguage.English;

    internal string Get(string key)
    {
        return Find(key) ?? throw new MissingManifestResourceException(key);
    }

    internal string? Find(string key)
    {
        return Resources.GetString(key, _culture);
    }

    internal string Format(string key, params ReadOnlySpan<object?> arguments)
    {
        return string.Format(CultureInfo.CurrentCulture, Get(key), arguments);
    }

    internal string FormatInvariant(string key, params ReadOnlySpan<object?> arguments)
    {
        return string.Format(CultureInfo.InvariantCulture, Get(key), arguments);
    }

    /// <summary>Gets the resource bundle for a language.</summary>
    public static ShellTextResources For(ShellLanguage language)
    {
        return language switch
        {
            ShellLanguage.English => Neutral,
            ShellLanguage.ChineseTraditional => ChineseTraditional.Value,
            _ => throw new ArgumentOutOfRangeException(nameof(language), language, null),
        };
    }

    /// <summary>Converts the persisted language preference into a resource language.</summary>
    public static ShellLanguage LanguageFromPreference(string? preference)
    {
        return string.Equals(preference, "Traditional Chinese", StringComparison.Ordinal)
            ? ShellLanguage.ChineseTraditional
            : ShellLanguage.English;
    }
}

#pragma warning restore CS1591
