// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Bundles;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Infrastructure.IcFiles;

// The assembly is the custody boundary. No disk path, old JSON fallback or retry.
internal sealed partial class BuiltInIcTreeSource
{
    internal const string ResourcePrefix = "NvtFwCombiner.Infrastructure.IcFiles/";
    internal const string ReceiptName = "NvtFwCombiner.Infrastructure.IcTreeReceipt.json";
    internal const int MaximumFileBytes = 1024 * 1024;
    internal const int MaximumTreeBytes = 4 * 1024 * 1024;
    internal const int MaximumFileCount = 128;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private readonly BuiltInIcResourceAccess _access;
    // Lazy ExecutionAndPublication protects the sole capture, including refusals.
    private readonly Lazy<BuiltInIcTreeCaptureResult> _capture;

    internal static BuiltInIcTreeSource Instance { get; } = CreateAssemblySource();

    internal BuiltInIcTreeSource(BuiltInIcResourceAccess access)
    {
        ArgumentNullException.ThrowIfNull(access);
        _access = access;
        _capture = new Lazy<BuiltInIcTreeCaptureResult>(CaptureCore, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    internal BuiltInIcTreeCaptureResult Capture()
    {
        return _capture.Value;
    }

    internal static BuiltInIcResourceAccess AssemblyAccess()
    {
        Assembly assembly = typeof(BuiltInIcTreeSource).Assembly;
        return new BuiltInIcResourceAccess(assembly.GetManifestResourceNames, assembly.GetManifestResourceStream);
    }

    private static BuiltInIcTreeSource CreateAssemblySource()
    {
        return new BuiltInIcTreeSource(AssemblyAccess());
    }

    private BuiltInIcTreeCaptureResult CaptureCore()
    {
        try
        {
            (BuiltInIcTreeReceipt receipt, string receiptSha256) = ReadReceipt();
            Dictionary<string, BuiltInIcTreeReceiptFile> expected = AdmitReceipt(receipt);
            string[] names = _access.Names();
            VerifyInventory(names, expected);
            Dictionary<string, string> text = new(StringComparer.Ordinal);
            Dictionary<string, (int Length, string Sha256)> rawFiles = new(StringComparer.Ordinal);
            Dictionary<string, string> hashes = new(StringComparer.Ordinal);
            long total = 0;
            foreach (string path in expected.Keys.Order(StringComparer.Ordinal))
            {
                byte[] raw = ReadResource(ResourcePrefix + path);
                total += raw.Length;
                if (total > MaximumTreeBytes)
                {
                    throw Refuse(BuiltInIcTreeRefusalCode.TreeTooLarge, path);
                }

                string content = Decode(raw, path);
                string rawHash = Convert.ToHexStringLower(SHA256.HashData(raw));
                text.Add(path, content);
                rawFiles.Add(path, (raw.Length, rawHash));
                // H1 is formatter-canonical UTF-8/LF text. Those are the release bytes unless a CRLF was replaced.
                hashes.Add(path, raw.AsSpan().IndexOf("\r\n"u8) < 0
                    ? rawHash
                    : Convert.ToHexStringLower(SHA256.HashData(StrictUtf8.GetBytes(content))));
            }

            VerifyReceiptFiles(receipt, rawFiles);
            foreach ((string path, string hash) in hashes)
            {
                if (!StringComparer.Ordinal.Equals(hash, expected[path].Sha256))
                {
                    throw Refuse(BuiltInIcTreeRefusalCode.HashMismatch, path);
                }
            }

            VerifyLock(text["ic-files.lock.yaml"], expected);
            VerifyTreeDigest(receipt, expected, hashes);
            BuiltInIcTreeCapture capture = new(
                new IcTreeSourceIdentity(receipt.TreeDigest, expected.Count, receipt.SchemaVersion),
                [.. text.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                    .Select(static pair => new IcFileSource(pair.Key, pair.Value))],
                hashes.ToImmutableDictionary(StringComparer.Ordinal),
                expected.Where(static pair => pair.Value.Locked).ToImmutableDictionary(
                    static pair => pair.Key, static pair => pair.Value.Sha256, StringComparer.Ordinal),
                receipt.UnitHashes.ToImmutableDictionary(StringComparer.Ordinal), total, receiptSha256);
            return new BuiltInIcTreeCaptureResult(capture, null);
        }
        catch (BuiltInIcTreeCaptureException error)
        {
            return new BuiltInIcTreeCaptureResult(null, error.Refusal);
        }
        catch (JsonException)
        {
            return Failed(BuiltInIcTreeRefusalCode.InvalidReceipt, ReceiptName);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or BadImageFormatException or NotSupportedException or ObjectDisposedException)
        {
            return Failed(BuiltInIcTreeRefusalCode.ReadFailure, ResourcePrefix);
        }
    }

    private (BuiltInIcTreeReceipt Receipt, string Sha256) ReadReceipt()
    {
        byte[] raw = ReadResource(ReceiptName);
        _ = Decode(raw, ReceiptName);
        using JsonDocument document = StrictJsonDocumentReader.ParseOwnedSnapshot(
            raw, MaximumFileBytes, 16);
        BuiltInIcTreeReceipt receipt = document.RootElement.Deserialize(BuiltInIcTreeJsonContext.Default.BuiltInIcTreeReceipt)
            ?? throw Refuse(BuiltInIcTreeRefusalCode.InvalidReceipt, ReceiptName);
        return (receipt, Convert.ToHexStringLower(SHA256.HashData(raw)));
    }

    private static Dictionary<string, BuiltInIcTreeReceiptFile> AdmitReceipt(BuiltInIcTreeReceipt receipt)
    {
        if (receipt.SchemaVersion != ReceiptSchemaVersion || !CanonicalSha256.IsValid(receipt.TreeDigest) || receipt.Files is null ||
            receipt.Files.Length is 0 or > MaximumFileCount || receipt.UnitHashes is null ||
            receipt.UnitHashes.Count == 0 || receipt.UnitHashes.Any(static pair =>
                string.IsNullOrWhiteSpace(pair.Key) || !CanonicalSha256.IsValid(pair.Value)))
        {
            throw Refuse(BuiltInIcTreeRefusalCode.InvalidReceipt, ReceiptName);
        }

        VerifyLoaderVersion(receipt);
        Dictionary<string, BuiltInIcTreeReceiptFile> expected = new(StringComparer.Ordinal);
        HashSet<string> insensitive = new(StringComparer.OrdinalIgnoreCase);
        foreach (BuiltInIcTreeReceiptFile file in receipt.Files)
        {
            if (file is null || !ValidPath(file.Path) || !CanonicalSha256.IsValid(file.Sha256) || !CanonicalSha256.IsValid(file.RawSha256) ||
                file.Length is < 0 or > MaximumFileBytes)
            {
                throw Refuse(BuiltInIcTreeRefusalCode.InvalidReceipt, ReceiptName);
            }

            if (!expected.TryAdd(file.Path, file))
            {
                throw Refuse(BuiltInIcTreeRefusalCode.DuplicateName, file.Path);
            }

            if (!insensitive.Add(file.Path))
            {
                throw Refuse(BuiltInIcTreeRefusalCode.CaseCollision, file.Path);
            }

            bool schema = SchemaPaths.Contains(file.Path);
            if (file.Locked == (schema || file.Path == "ic-files.lock.yaml") ||
                (file.Locked && !ValidSourcePath(file.Path)))
            {
                throw Refuse(BuiltInIcTreeRefusalCode.InvalidReceipt, file.Path);
            }
        }

        return expected.ContainsKey("ic-files.lock.yaml") && SchemaPaths.All(expected.ContainsKey)
            ? expected
            : throw Refuse(BuiltInIcTreeRefusalCode.InvalidReceipt, ReceiptName);
    }

    private static readonly ImmutableHashSet<string> SchemaPaths = ImmutableHashSet.CreateRange<string>(
        StringComparer.Ordinal,
        [
            "schema/ic.schema.json", "schema/part.schema.json", "schema/rule.schema.json",
            "schema/definition.schema.json", "schema/tool.schema.json", "schema/override.schema.json",
            "schema/routes.schema.json",
        ]);

    private static void VerifyInventory(string[] names, Dictionary<string, BuiltInIcTreeReceiptFile> expected)
    {
        HashSet<string> actual = new(StringComparer.Ordinal);
        HashSet<string> insensitive = new(StringComparer.OrdinalIgnoreCase);
        foreach (string name in names.Where(static name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal)))
        {
            string path = name[ResourcePrefix.Length..];
            if (!ValidPath(path))
            {
                throw Refuse(BuiltInIcTreeRefusalCode.InvalidName, path);
            }

            if (!actual.Add(path))
            {
                throw Refuse(BuiltInIcTreeRefusalCode.DuplicateName, path);
            }

            if (!insensitive.Add(path) || (!expected.ContainsKey(path) &&
                expected.Keys.Contains(path, StringComparer.OrdinalIgnoreCase)))
            {
                throw Refuse(BuiltInIcTreeRefusalCode.CaseCollision, path);
            }

            if (!expected.ContainsKey(path))
            {
                throw Refuse(BuiltInIcTreeRefusalCode.ExtraResource, path);
            }
        }

        string? missing = expected.Keys.Order(StringComparer.Ordinal).FirstOrDefault(path => !actual.Contains(path));
        if (missing is not null)
        {
            throw Refuse(BuiltInIcTreeRefusalCode.MissingResource, missing);
        }
    }

    private byte[] ReadResource(string name)
    {
        using Stream stream = _access.Open(name) ?? throw Refuse(BuiltInIcTreeRefusalCode.MissingResource, name);
        // An embedded resource knows its length, so the bytes go straight into the final array.
        if (stream.Length > MaximumFileBytes)
        {
            throw Refuse(BuiltInIcTreeRefusalCode.FileTooLarge, name);
        }

        byte[] raw = new byte[stream.Length];
        stream.ReadExactly(raw);
        return raw;
    }

    private static string Decode(byte[] raw, string path)
    {
        try
        {
            return StrictUtf8.GetString(raw).Replace("\r\n", "\n", StringComparison.Ordinal);
        }
        catch (DecoderFallbackException)
        {
            throw Refuse(BuiltInIcTreeRefusalCode.InvalidUtf8, path);
        }
    }

    private static void VerifyLock(string text, Dictionary<string, BuiltInIcTreeReceiptFile> expected)
    {
        HashSet<string> paths = Bind(() => ReadLockedPaths(text, expected),
            static _ => throw Refuse(BuiltInIcTreeRefusalCode.InvalidLock, "ic-files.lock.yaml"));
        if (!paths.SetEquals(expected.Values.Where(static file => file.Locked).Select(static file => file.Path)))
        {
            throw Refuse(BuiltInIcTreeRefusalCode.InvalidLock, "ic-files.lock.yaml");
        }
    }

    private static HashSet<string> ReadLockedPaths(string text, Dictionary<string, BuiltInIcTreeReceiptFile> expected)
    {
        ImmutableArray<YamlNode> rows = Items(Value(RestrictedYamlReader.Read(text)));
        HashSet<string> paths = new(StringComparer.Ordinal);
        foreach (YamlNode row in rows)
        {
            string path = Text(row, "path");
            if (Map(row).Entries.Length != 3 || !paths.Add(path) ||
                !expected.TryGetValue(path, out BuiltInIcTreeReceiptFile? file) || !file.Locked ||
                !StringComparer.Ordinal.Equals(Text(row, "sha256"), file.Sha256) ||
                Strings(row, "uses").Any(dependency => !expected.TryGetValue(dependency, out BuiltInIcTreeReceiptFile? target) || !target.Locked))
            {
                throw Refuse(BuiltInIcTreeRefusalCode.InvalidLock, path);
            }
        }

        return paths;
    }

    private static bool ValidPath(string? path)
    {
        return !string.IsNullOrWhiteSpace(path) && !path.Contains('\\') && !path.Contains(':') &&
            path.Split('/').All(static part => part is not "" and not "." and not "..");
    }

    private static bool ValidSourcePath(string path)
    {
        string folder = path.Split('/')[0];
        return (folder is "ic" or "parts" or "definitions" or "rules" or "tools" or "catalog") &&
            (path.EndsWith(".yaml", StringComparison.Ordinal) || path.EndsWith(".yml", StringComparison.Ordinal));
    }

    private static BuiltInIcTreeCaptureException Refuse(BuiltInIcTreeRefusalCode code, string path)
    {
        return new BuiltInIcTreeCaptureException(code, path);
    }

    private static BuiltInIcTreeCaptureResult Failed(BuiltInIcTreeRefusalCode code, string path)
    {
        return new BuiltInIcTreeCaptureResult(null, new BuiltInIcTreeRefusal(code, path));
    }
}
