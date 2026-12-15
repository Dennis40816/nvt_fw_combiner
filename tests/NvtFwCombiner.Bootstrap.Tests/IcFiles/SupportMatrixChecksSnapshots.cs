using System.Text;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static class SupportMatrixChecksSnapshots
{
    internal static void VerifyOrUpdate(string fileName, string generated)
    {
        string path = RepositoryPaths.FromRepositoryRoot("docs", "specs", "support-matrix-checks", fileName);
        byte[] expected = Encoding.UTF8.GetBytes(generated);
        if (Environment.GetEnvironmentVariable("NFC_UPDATE_CHECK_TABLES") == "1")
        {
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, expected);
            return;
        }

        Assert.True(File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(expected),
            $"{fileName} is out of date. Set NFC_UPDATE_CHECK_TABLES=1 and run dotnet test " +
            "tests/NvtFwCombiner.Bootstrap.Tests/NvtFwCombiner.Bootstrap.Tests.csproj " +
            "--filter FullyQualifiedName~SupportMatrixChecksReportTests; then unset it and rerun.");
    }
}
