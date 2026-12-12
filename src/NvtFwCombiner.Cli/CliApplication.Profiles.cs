using System.Globalization;
using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Cli;

public static partial class CliApplication
{
    private static async Task<int> RunProfilesAsync(
        ICompositionCapabilityExperience capabilities,
        string[] args,
        TextWriter output,
        TextWriter error)
    {
        if (args.Length > 1 || args is ["--help"])
        {
            await output.WriteLineAsync($"Usage: {ProfilesUsage}").ConfigureAwait(false);
            return args is ["--help"] ? Success : UsageError;
        }

        if (args.Length == 1 && args[0] != "list")
        {
            await error.WriteLineAsync($"error: unknown profiles command '{args[0]}'").ConfigureAwait(false);
            return UsageError;
        }

        await PrintProfilesAsync("standard merge", capabilities.GetStandardMergeProfileSummaries(), output).ConfigureAwait(false);
        await PrintProfilesAsync("AB Merge", capabilities.GetAbMergeProfileSummaries(), output).ConfigureAwait(false);
        return Success;
    }

    private static async Task PrintProfilesAsync(string title, IEnumerable<CapabilityProfileSummary> profiles, TextWriter output)
    {
        await output.WriteLineAsync($"Built-in {title} profiles:").ConfigureAwait(false);
        foreach (CapabilityProfileSummary profile in profiles)
        {
            string inputs = profile.CompileSucceeded || profile.DeclarationReady
                ? string.Join(", ", profile.RequiredInputAddressSpaceIds)
                : "compile-error";
            await output.WriteLineAsync(string.Create(CultureInfo.InvariantCulture,
                $"{profile.ProfileId}  ic={profile.IcId}  inputs={inputs}  default-output={profile.DefaultOutputFileName}{FormatProfileIssues(profile)}"))
                .ConfigureAwait(false);
        }
    }

    internal static CapabilityProfileSummary? FindProfile(IEnumerable<CapabilityProfileSummary> profiles, string selector)
    {
        string id = selector.Trim();
        return profiles.FirstOrDefault(profile =>
            StringComparer.OrdinalIgnoreCase.Equals(profile.ProfileId, id) || MatchesIc(profile.IcId, id));
    }

    internal static string? ResolveIc(IEnumerable<string> ids, string selector)
    {
        string id = selector.Trim();
        return ids.FirstOrDefault(ic => MatchesIc(ic, id));
    }

    private static bool MatchesIc(string ic, string id)
    {
        return StringComparer.OrdinalIgnoreCase.Equals(ic, id) ||
            (ic.StartsWith("NT", StringComparison.OrdinalIgnoreCase) && StringComparer.OrdinalIgnoreCase.Equals(ic[2..], id));
    }

    private static string FormatProfileIssues(CapabilityProfileSummary profile)
    {
        return profile.CompileSucceeded
            ? string.Empty
            : profile.DeclarationReady
            ? "  status=pending-input"
            : $"  issues={string.Join(',', profile.IssueCodes)}";
    }
}
