// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text;

namespace NvtFwCombiner.Infrastructure.IcFiles;

internal sealed partial class BuiltInIcTreeSource
{
    private static void VerifyLoaderVersion(BuiltInIcTreeReceipt receipt)
    {
        if (string.IsNullOrWhiteSpace(receipt.LoaderSemanticVersion) ||
            receipt.LoaderSemanticVersion.Contains('\n') || receipt.LoaderSemanticVersion.Contains('\r'))
        {
            throw Refuse(BuiltInIcTreeRefusalCode.InvalidReceipt, ReceiptName);
        }

        if (!StringComparer.Ordinal.Equals(LoaderSemanticVersion, receipt.LoaderSemanticVersion))
        {
            throw new BuiltInIcTreeCaptureException(BuiltInIcTreeRefusalCode.UnsupportedLoaderVersion,
                ReceiptName, LoaderSemanticVersion, receipt.LoaderSemanticVersion);
        }
    }

    private void VerifyTreeDigest(
        BuiltInIcTreeReceipt receipt, Dictionary<string, BuiltInIcTreeReceiptFile> expected,
        Dictionary<string, string> verifiedHashes)
    {
        // Reuse H1 computed from captured UTF-8/LF bytes; never hash the source bytes a second time.
        Dictionary<string, string> hashes = verifiedHashes.Where(pair => expected[pair.Key].Locked)
            .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
        byte[] payload = TreeDigestPayload(hashes, LoaderSemanticVersion);
        string actual = Convert.ToHexStringLower(_access.HashTree(payload));
        if (!StringComparer.Ordinal.Equals(receipt.TreeDigest, actual))
        {
            throw new BuiltInIcTreeCaptureException(BuiltInIcTreeRefusalCode.TreeDigestMismatch,
                ReceiptName, receipt.TreeDigest, actual);
        }
    }

    internal static byte[] TreeDigestPayload(Dictionary<string, string> hashes, string version)
    {
        ArgumentNullException.ThrowIfNull(hashes);
        ArgumentNullException.ThrowIfNull(version);
        // scripts/ic_files.py:ic_unit_sha256 owns H3. build_receipt.py uses the union of locked paths.
        StringBuilder payload = new();
        foreach ((string path, string hash) in hashes.OrderBy(static pair => pair.Key,
            Comparer<string>.Create(CompareH3Paths)))
        {
            _ = payload.Append(path).Append(' ').Append(hash).Append('\n');
        }

        _ = payload.Append(version).Append('\n');
        return Domain.TextEncodings.StrictUtf8.GetBytes(payload.ToString());
    }

    private static int CompareH3Paths(string left, string right)
    {
        // Python sorts Unicode scalar values; UTF-16 ordinal order differs for supplementary characters.
        StringRuneEnumerator first = left.EnumerateRunes();
        StringRuneEnumerator second = right.EnumerateRunes();
        while (first.MoveNext())
        {
            if (!second.MoveNext())
            {
                return 1;
            }

            int comparison = first.Current.Value.CompareTo(second.Current.Value);
            if (comparison != 0)
            {
                return comparison;
            }
        }

        return second.MoveNext() ? -1 : 0;
    }
}
