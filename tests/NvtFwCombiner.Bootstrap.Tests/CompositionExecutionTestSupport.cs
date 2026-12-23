using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.Time;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

internal static class CompositionExecutionTestSupport
{
    internal static Dictionary<string, string> WriteInputFiles(
        TempWorkspace workspace,
        IReadOnlyDictionary<string, byte[]> inputs)
    {
        return inputs.ToDictionary(
            static pair => pair.Key,
            pair => workspace.Write($"inputs/{pair.Key}.bin", pair.Value),
            StringComparer.Ordinal);
    }

    internal static ICompositionExecution Create(
        CanonicalTestContext canonical)
    {
        return Create(
            canonical,
            () =>
            {
                ExternalProcessorEnvironmentLease lease =
                    ExternalProcessorEnvironmentTestSupport.AcquireCurrent();
                return new CompositionExternalProcessorLease(
                    lease.Generation,
                    lease.Processor);
            },
            ExternalProcessorEnvironmentTestSupport.IsCurrent);
    }

    internal static ICompositionExecution Create(
        CanonicalTestContext canonical,
        Func<CompositionExternalProcessorLease> acquireExternalProcessor,
        Func<long, bool> generationIsCurrent)
    {
        return new CompositionExecutionExperience(
            canonical.Catalog,
            new ProtectedCompositionDestinationProvider(),
            acquireExternalProcessor,
            generationIsCurrent,
            new SystemClock(),
            canonical.AbMergeAuthoring,
            new FileContentSnapshotInspector());
    }

    /// <summary>A Preview or loose Build; a Build without a path uses its automatic name beside the first input.</summary>
    internal static RunDestination Destination(bool build, string? outputPath, ActiveSessionSnapshot session)
    {
        return !build ? new RunDestination.Preview()
            : new RunDestination.Loose(outputPath is null
                ? new OutputTarget.Automatic(Path.GetDirectoryName(session.Slots.First(static slot => slot.SelectedPath is not null).SelectedPath)!)
                : OutputTarget.FromPath(outputPath));
    }

    internal static string FormatIssues(IEnumerable<CompositionIssue> issues)
    {
        return string.Join(
            Environment.NewLine,
            issues.Select(static issue => $"{issue.Code}: {issue.Message}"));
    }
}
