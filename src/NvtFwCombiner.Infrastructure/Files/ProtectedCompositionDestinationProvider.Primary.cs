// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Infrastructure.Files;

internal sealed partial class ProtectedCompositionDestinationProvider
{
    private static CompositionRefusal? EnsurePrimaryDoesNotAlias(
        string outputPath,
        IReadOnlyList<ProtectedPathGuard.ProtectedPath> protectedPaths,
        string parameterName)
    {
        try
        {
            ProtectedPathGuard.EnsureDoesNotAlias(
                outputPath,
                "Output path",
                protectedPaths,
                parameterName);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return AtomicFileCompositionOutputWriter.CreateIntermediateRefusal(
                "output.destination-refused",
                "The primary output destination failed protection checks",
                exception);
        }
    }
}
