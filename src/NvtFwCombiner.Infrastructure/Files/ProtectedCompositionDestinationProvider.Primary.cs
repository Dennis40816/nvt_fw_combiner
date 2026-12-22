// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Infrastructure.Files;

internal sealed partial class ProtectedCompositionDestinationProvider
{
    private static void EnsurePrimaryDoesNotAlias(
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
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw AtomicFileCompositionOutputWriter.CreateIntermediateRefusal(
                "output.destination-refused",
                "The primary output destination failed protection checks",
                exception);
        }
    }
}
