using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class PresentationBoundaryTests
{
    /// <summary>Async UI work goes through UiEvents or the launcher's RunUiEvent, so no handler can end the process.</summary>
    [Fact]
    public void ProductSourceHasNoAsyncVoid()
    {
        Assert.DoesNotContain(
            Directory.EnumerateFiles(
                RepositoryPaths.FromRepositoryRoot("src"), "*.cs", SearchOption.AllDirectories),
            static path => File.ReadAllText(path).Contains("async void", StringComparison.Ordinal));
    }
}
