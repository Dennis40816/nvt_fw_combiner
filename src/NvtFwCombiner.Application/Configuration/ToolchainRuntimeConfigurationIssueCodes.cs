namespace NvtFwCombiner.Application.Configuration;

/// <summary>Stable suffixes prefixed by the Toolchain runtime configuration session.</summary>
internal static class ToolchainRuntimeConfigurationIssueCodes
{
    /// <summary>The runtime configuration version, source or format is invalid.</summary>
    internal const string ConfigurationInvalidSuffix = "configuration.invalid";

    /// <summary>The runtime selection has an invalid source, path or hash combination.</summary>
    internal const string SelectionInvalidSuffix = "selection.invalid";
}
