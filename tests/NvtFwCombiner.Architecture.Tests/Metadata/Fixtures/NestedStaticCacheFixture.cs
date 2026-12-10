namespace NvtFwCombiner.Architecture.Tests.Metadata.Fixtures;

internal static class NestedStaticCacheFixture
{
    internal static class Adapter
    {
        internal static Func<int> Create()
        {
            return static () => 1;
        }
    }
}
