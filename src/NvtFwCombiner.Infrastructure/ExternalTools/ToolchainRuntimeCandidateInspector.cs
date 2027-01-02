using System.Collections.Immutable;
using System.Diagnostics;
using System.Security.Cryptography;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain;

namespace NvtFwCombiner.Infrastructure.ExternalTools;

internal sealed class ToolchainRuntimeCandidateInspector(
    ILocalFileStore files,
    RuntimeTrustProbeProcess trustProbe) : IToolchainRuntimeCandidateInspector
{
    private const long MaximumRuntimeBytes = 8 * 1024 * 1024;

    public ValueTask<ToolchainRuntimeCandidateInspection> InspectAsync(string path, CancellationToken cancellationToken)
    {
        return InspectCoreAsync(path, requireTrust: true, cancellationToken);
    }

    public async ValueTask<ToolchainRuntimeCandidateInspection> InspectBundledAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<ResolvedRuntimeTool> tools = await ExternalProcessorEnvironmentLoader.DiscoverRuntimeToolsAsync(cancellationToken).ConfigureAwait(false);
        string? path = tools.Select(static tool => Path.Combine(Path.GetDirectoryName(tool.Path)!, "vcruntime140.dll"))
            .FirstOrDefault(File.Exists);
        return path is null ? Rejected(ToolchainRuntimeIssueCodes.RuntimeBundledMissing, "The bundled runtime is unavailable.")
            : await InspectCoreAsync(path, requireTrust: false, cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask<IReadOnlyList<ToolchainRuntimeCandidateInspection>> DetectAsync(CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows()) { return []; }
        string candidate = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "vcruntime140.dll");
        return File.Exists(candidate) ? [await InspectAsync(candidate, cancellationToken).ConfigureAwait(false)] : [];
    }

    private async ValueTask<ToolchainRuntimeCandidateInspection> InspectCoreAsync(
        string path,
        bool requireTrust,
        CancellationToken cancellationToken)
    {
        try
        {
            string fullPath = Path.GetFullPath(path);
            byte[] runtime = await files.ReadAsync(fullPath, MaximumRuntimeBytes,
                ILocalFileStore.ReadSnapshotBytesAsync, cancellationToken).ConfigureAwait(false);
            string sha256 = CanonicalSha256.Compute(runtime);
            RuntimeCandidateImageFacts? facts = RuntimeCandidateImageInspector.Inspect(ImmutableArray.Create(runtime));
            if (facts is null) { return Rejected(ToolchainRuntimeIssueCodes.RuntimeImageMalformed, "The selected runtime is not a valid PE image."); }

            IReadOnlyList<ResolvedRuntimeTool> tools = await ExternalProcessorEnvironmentLoader.DiscoverRuntimeToolsAsync(cancellationToken).ConfigureAwait(false);
            if (tools.Count == 0) { return Rejected(ToolchainRuntimeIssueCodes.RuntimeToolMissing, "The approved Combiner tool is unavailable."); }
            foreach (ResolvedRuntimeTool tool in tools)
            {
                byte[] executable = await files.ReadAsync(tool.Path, MaximumRuntimeBytes,
                    ILocalFileStore.ReadSnapshotBytesAsync, cancellationToken).ConfigureAwait(false);
                string? issue = CheckToolSnapshot(executable, tool.Sha256, runtime);
                if (issue is not null) { return Rejected(issue, "The runtime does not satisfy the approved tool imports."); }
            }

            if (requireTrust)
            {
                string root = Path.Combine(Path.GetTempPath(), "nvt-fw-combiner", "runtime-probe");
                string stagingPath = Path.Combine(root, Guid.NewGuid().ToString("N"));
                using ExternalStagingDirectory? staging = ExternalStagingDirectory.TryAcquire(stagingPath);
                if (staging is null) { return Rejected(ToolchainRuntimeIssueCodes.RuntimeTrustStagingFailed, "A private trust-probe directory could not be acquired."); }
                string snapshotPath = Path.Combine(stagingPath, "vcruntime140.dll");
                await File.WriteAllBytesAsync(snapshotPath, runtime, cancellationToken).ConfigureAwait(false);
                RuntimeTrustProbeVerdict? verdict = await trustProbe.VerifyAsync(snapshotPath, sha256, cancellationToken).ConfigureAwait(false);
                if (verdict is not null)
                {
                    return Rejected(
                        verdict.IssueCode,
                        verdict.UserMessage ?? "Windows could not verify the selected Microsoft runtime.");
                }
            }

            string version = FileVersionInfo.GetVersionInfo(fullPath).FileVersion ?? "Unknown";
            ToolchainRuntimeCandidateVerification verification = requireTrust
                ? ToolchainRuntimeCandidateVerification.Verified
                : ToolchainRuntimeCandidateVerification.Unknown;
            return new(new(fullPath, sha256, version, facts.Machine.ToString()), verification, []);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or CryptographicException)
        {
            return Rejected(ToolchainRuntimeIssueCodes.RuntimeCandidateInspectFailed, exception.Message);
        }
    }

    private static ToolchainRuntimeCandidateInspection Rejected(string code, string message)
    {
        return new(null, ToolchainRuntimeCandidateVerification.Rejected, [new(code, message)]);
    }

    internal static string? CheckToolSnapshot(byte[] executable, string expectedSha256, byte[] runtime)
    {
        // A null array would convert to an empty span and be hashed as empty content.
        ArgumentNullException.ThrowIfNull(executable);
        return string.Equals(
            CanonicalSha256.Compute(executable),
            expectedSha256,
            StringComparison.OrdinalIgnoreCase)
            ? RuntimeCandidateDependencyInspector.Check(ImmutableArray.Create(executable), ImmutableArray.Create(runtime))
            : "runtime.tool.identity-changed";
    }
}
