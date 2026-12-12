// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

internal sealed partial class IcTreeResourceFixture
{
    private readonly ConcurrentDictionary<string, int> _reads = new(StringComparer.Ordinal);
    private int _enumerations;

    internal Dictionary<string, byte[]> Resources { get; } = EmbeddedResources();
    internal string[]? NamesOverride { get; set; }
    internal Func<string, Stream?>? OpenOverride { get; set; }
    internal int EnumerationCount => Volatile.Read(ref _enumerations);
    internal int ReadCount => _reads.Values.Sum();
    internal int MaximumReadsPerResource => _reads.Values.DefaultIfEmpty().Max();

    internal BuiltInIcTreeSource Source()
    {
        return new BuiltInIcTreeSource(new BuiltInIcResourceAccess(Names, Open));
    }

    internal static NvtFwCombiner.Infrastructure.Composition.IcBuiltInFirmwareSource Changed(string before, string after, string path = "ic/nt51923.yaml")
    {
        IcTreeResourceFixture fixture = new();
        string original = Encoding.UTF8.GetString(fixture.Resources[BuiltInIcTreeSource.ResourcePrefix + path]);
        string changed = original.Replace(before, after, StringComparison.Ordinal);
        Assert.NotEqual(original, changed);
        fixture.ReplaceAndResealTree(path, changed);
        return new NvtFwCombiner.Infrastructure.Composition.IcBuiltInFirmwareSource(fixture.Source());
    }

    internal void Replace(string path, byte[] bytes)
    {
        Resources[BuiltInIcTreeSource.ResourcePrefix + path] = bytes;
    }

    internal void ReplaceAndReseal(string path, string text)
    {
        byte[] raw = Encoding.UTF8.GetBytes(text);
        Replace(path, raw);
        JsonNode receipt = JsonNode.Parse(Resources[BuiltInIcTreeSource.ReceiptName])!;
        JsonNode entry = receipt["Files"]!.AsArray().First(node => node!["Path"]!.GetValue<string>() == path)!;
        entry["Sha256"] = Convert.ToHexStringLower(SHA256.HashData(raw));
        entry["Length"] = raw.Length;
        entry["RawSha256"] = Convert.ToHexStringLower(SHA256.HashData(raw));
        Resources[BuiltInIcTreeSource.ReceiptName] = Encoding.UTF8.GetBytes(receipt.ToJsonString());
    }

    internal static Dictionary<string, byte[]> EmbeddedResources()
    {
        BuiltInIcResourceAccess access = BuiltInIcTreeSource.AssemblyAccess();
        return access.Names().Where(static name => name.StartsWith(BuiltInIcTreeSource.ResourcePrefix, StringComparison.Ordinal) ||
            name == BuiltInIcTreeSource.ReceiptName).ToDictionary(static name => name,
            name => Read(access.Open(name)!), StringComparer.Ordinal);
    }

    internal static Dictionary<string, byte[]> RepositoryResources()
    {
        string root = RepositoryPaths.FromRepositoryRoot("profiles", "ic-files");
        Dictionary<string, byte[]> resources = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .ToDictionary(path => BuiltInIcTreeSource.ResourcePrefix + Path.GetRelativePath(root, path).Replace('\\', '/'),
                static path =>
                {
                    using FileStream stream = File.OpenRead(path);
                    return Read(stream);
                }, StringComparer.Ordinal);
        BuiltInIcResourceAccess access = BuiltInIcTreeSource.AssemblyAccess();
        resources.Add(BuiltInIcTreeSource.ReceiptName, Read(access.Open(BuiltInIcTreeSource.ReceiptName)!));
        IcTreeResourceFixture fixture = new();
        fixture.Resources.Clear();
        foreach ((string name, byte[] bytes) in resources)
        {
            fixture.Resources.Add(name, bytes);
        }

        fixture.ResealRawFiles();
        return fixture.Resources;
    }

    internal static BuiltInIcTreeCapture Success(BuiltInIcTreeCaptureResult result)
    {
        Assert.Null(result.Refusal);
        return Assert.IsType<BuiltInIcTreeCapture>(result.Capture);
    }

    internal static IcRuleCatalog Catalog(BuiltInIcTreeCapture capture)
    {
        IcFileResult<IcRuleCatalog>.Success loaded = Assert.IsType<IcFileResult<IcRuleCatalog>.Success>(
            IcFileTreeLoader.Load(capture.Sources));
        return loaded.Value;
    }

    private string[] Names()
    {
        _ = Interlocked.Increment(ref _enumerations);
        return NamesOverride ?? [.. Resources.Keys];
    }

    private Stream? Open(string name)
    {
        _ = _reads.AddOrUpdate(name, 1, static (_, count) => count + 1);
        return OpenOverride is { } open ? open(name) : Resources.TryGetValue(name, out byte[]? bytes)
            ? new MemoryStream(bytes, writable: false) : null;
    }

    private static byte[] Read(Stream stream)
    {
        using (stream)
        {
            using MemoryStream buffer = new();
            stream.CopyTo(buffer);
            return buffer.ToArray();
        }
    }
}
