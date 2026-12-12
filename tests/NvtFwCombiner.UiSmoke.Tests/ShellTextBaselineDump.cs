using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Captures the public bilingual text surface for comparison across the resource migration.</summary>
public sealed partial class ShellTextBaselineDump
{
    private const string OutputVariable = "NFC_TEXT_BASELINE_OUT";

    /// <summary>Enables the dump only when a destination folder was supplied.</summary>
    public static bool Enabled => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(OutputVariable));

    /// <summary>Writes both settings choices in a single, ordinally sorted UTF-8 snapshot.</summary>
    [Fact(Skip = "Set NFC_TEXT_BASELINE_OUT to capture UI text.", SkipUnless = nameof(Enabled))]
    public void WritesBothLanguagesToTheRequestedFolder()
    {
        string folder = Environment.GetEnvironmentVariable(OutputVariable)!;
        var baseline = new SortedDictionary<string, object>(StringComparer.Ordinal);
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            foreach (string preference in new[] { "English", "Traditional Chinese" })
            {
                ShellLanguage language = ShellTextResources.LanguageFromPreference(preference);
                baseline.Add(preference, Capture(ShellTextResources.For(language)));
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        _ = Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "text-baseline.json"), JsonSerializer.Serialize(baseline, JsonOptions) + "\n");
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true,
    };

    private static object Capture(ShellTextResources shell)
    {
        ShellLanguage language = shell.Language;
        var properties = new SortedDictionary<string, string?>(StringComparer.Ordinal);
        var methods = new SortedDictionary<string, object?>(StringComparer.Ordinal);
        var templates = new SortedDictionary<string, object>(StringComparer.Ordinal);
        object[] bundles =
        [
            shell, new IcEditorText(language == ShellLanguage.ChineseTraditional),
            new IcFileTextResources(language), new RecalculationConfirmTextResources(language),
            new ScriptTextResources(language), new SourceCardTextResources(language),
            new SupportMatrixTextResources(language), new VendorOptionsText(language),
        ];

        foreach (object bundle in bundles)
        {
            Type type = bundle.GetType();
            foreach (PropertyInfo property in type.GetProperties().Where(p => p.PropertyType == typeof(string)))
            {
                string key = $"{type.Name}.{property.Name}";
                string? value = (string?)property.GetValue(bundle);
                properties.Add(key, value);
                if (bundle == shell && value is not null && Placeholder().IsMatch(value))
                {
                    templates.Add(key, new
                    {
                        argumentCount = CompositeFormat.Parse(value).MinimumArgumentCount,
                        placeholders = Placeholder().Matches(value).Select(m => new
                        {
                            format = m.Groups[2].Value,
                            index = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                        }),
                    });
                }
            }

            const BindingFlags flags = BindingFlags.Public | BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static;
            foreach (MethodInfo method in type.GetMethods(flags).Where(m => !m.IsSpecialName && m.ReturnType == typeof(string)))
            {
                IEnumerable<object?[]> cases = [[]];
                foreach (ParameterInfo parameter in method.GetParameters())
                {
                    object?[] values = Samples(parameter, language);
                    cases = cases.SelectMany(_ => values, (args, value) => (object?[])[.. args, value]);
                }

                foreach (object?[] args in cases)
                {
                    string arguments = string.Join(", ", args.Select(a => a is string s ? $"\"{s}\"" : a?.ToString() ?? "null"));
                    string key = $"{type.Name}.{method.Name}({arguments})";
                    try
                    {
                        methods.Add(key, method.Invoke(bundle, args));
                    }
                    catch (TargetInvocationException ex) when (ex.InnerException is ArgumentException &&
                        args is [CompiledInputVersionKind.TpReferenceFirmwareConfig] or [MemoryPlanDetailKind.Source])
                    {
                        // These declared enum members require a different UI context.
                        methods.Add(key, new { throws = ex.InnerException.GetType().Name });
                    }
                }
            }
        }

        static object Card(PlanningCardText card)
        {
            return new { card.Rows, card.Status, card.Subtitle, card.Title };
        }

        var planningCards = new
        {
            MergePreview = Card(shell.MergePreview),
            ReplacePreview = Card(shell.ReplacePreview),
            SettingsPreview = Card(shell.SettingsPreview),
        };
        return new { language = language.ToString(), methods, planningCards, properties, templates };
    }

    private static object?[] Samples(ParameterInfo parameter, ShellLanguage language)
    {
        return parameter.ParameterType switch
        {
            var t when t == typeof(ShellLanguage) => [language],
            { IsEnum: true } t => [.. Enum.GetValues(t).Cast<object>()],
            var t when t == typeof(bool) => [false, true],
            var t when t == typeof(byte) => [(byte)2],
            var t when t == typeof(int) => parameter.Name == "count" ? [1, 2] : [parameter.Position + 1],
            var t when t == typeof(long) => parameter.Name == "blockingCount" ? [0L, 1L] : [1L, 2L],
            var t when t == typeof(long?) => [null, 4096L],
            var t when t == typeof(string) => parameter.Name switch
            {
                "role" => ["dp-ab", "ldc", "tp-a", "tp-b"],
                "mode" when parameter.Member.Name.Contains("Merge", StringComparison.Ordinal) =>
                    [ExperienceIds.StandardMerge, ExperienceIds.GeneralMerge],
                "mode" => [ExperienceIds.CtrlRamReplace, ExperienceIds.GeneralReplace],
                "workflowId" => [ExperienceIds.GeneralMerge, ExperienceIds.GeneralReplace],
                "icCountVariant" => ["2-8-ic"],
                "ic" or "icId" => ["NT51950"],
                "kind" => ["BaseChanged"],
                "key" => ["ic.field.size"],
                _ => [$"arg{parameter.Position + 1}"],
            },
            _ => [],
        };
    }

    [GeneratedRegex(@"\{(\d+)(?::([^}]+))?\}")]
    private static partial Regex Placeholder();
}
