namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Verifies the test double of the UI thread.</summary>
public sealed class UiThreadTestContextTests
{
    /// <summary>Work that resumes after the context is disposed is dropped without failing the test run.</summary>
    [Fact]
    public void PostAfterDisposeDropsTheWork()
    {
        var context = new UiThreadTestContext();
        context.Dispose();
        bool ran = false;

        context.Post(_ => ran = true, null);

        Assert.False(ran);
        _ = Assert.Throws<ObjectDisposedException>(() => { _ = context.InvokeAsync(() => Task.CompletedTask); });
    }
}
