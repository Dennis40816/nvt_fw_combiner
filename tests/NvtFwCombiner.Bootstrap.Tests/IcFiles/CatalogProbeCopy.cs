// Copyright (c) 2026. All rights reserved.

using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal sealed class CatalogProbeCopy : IDisposable
{
    private readonly TempWorkspace _workspace = TempWorkspace.Create("catalog-evidence-child");
    private readonly string _root;

    internal CatalogProbeCopy()
    {
        string source = Path.Combine(AppContext.BaseDirectory, "ceh");
        Assert.True(Directory.Exists(source), "The CatalogProbe child must be built and copied.");
        _root = _workspace.PathFor("host");
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(_root, Path.GetRelativePath(source, file));
            _ = Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    internal async Task<JsonNode> RunAsync(string mode)
    {
        ProcessStartInfo start = new(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = _root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add(Path.Combine(_root, "NvtFwCombiner.CatalogProbe.dll"));
        start.ArgumentList.Add(mode);
        using Process process = Process.Start(start)!;
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        Task<string> output = ReadBoundedAsync(process.StandardOutput, timeout.Token);
        Task<string> error = ReadBoundedAsync(process.StandardError, timeout.Token);
        try
        {
            await Task.WhenAll(process.WaitForExitAsync(timeout.Token), output, error);
            Assert.Equal(string.Empty, await error);
            Assert.True(process.ExitCode == 0, await output);
            return JsonNode.Parse(await output)!;
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None);
            }
        }
    }

    private static async Task<string> ReadBoundedAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        StringBuilder output = new();
        char[] buffer = new char[8192];
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory(), cancellationToken)) != 0)
        {
            if (output.Length + count > 16 * 1024 * 1024)
            {
                throw new InvalidDataException("Child evidence exceeds 16 MiB.");
            }
            _ = output.Append(buffer, 0, count);
        }
        return output.ToString();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _workspace.Dispose();
    }
}
