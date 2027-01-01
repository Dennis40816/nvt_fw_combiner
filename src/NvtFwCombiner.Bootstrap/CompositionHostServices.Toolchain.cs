using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Infrastructure.ExternalTools;

namespace NvtFwCombiner.Bootstrap;

public sealed partial class CompositionHostServices
{
    /// <summary>Gets the host's shared Toolchain selection session and loads it once on first use.</summary>
    public Task<IToolchainRuntimeConfigurationSession> GetToolchainRuntimeConfigurationAsync(
        CancellationToken cancellationToken = default)
    {
        return GetConfigurationAsync(
            ref _toolchainConfigurationLoad,
            () => LoadToolchainConfigurationAsync(_toolchainConfiguration ??
                throw new InvalidOperationException("Toolchain configuration is unavailable in this host graph.")),
            cancellationToken);
    }

    private static async Task<IToolchainRuntimeConfigurationSession> LoadToolchainConfigurationAsync(
        IToolchainRuntimeConfigurationSession session)
    {
        if (session.Current.Status == ToolchainRuntimeConfigurationStatus.NotLoaded)
        {
            _ = await session.ReloadAsync(CancellationToken.None).ConfigureAwait(false);
        }
        return session;
    }

    /// <summary>Handles only the versioned internal runtime trust probe before ordinary host startup.</summary>
    public static bool TryHandleRuntimeTrustProbe(string[] arguments, TextWriter output, out int exitCode)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(output);
        return RuntimeTrustProbeProcess.TryHandle(arguments, output, out exitCode);
    }
}
