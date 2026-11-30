// Copyright (c) 2026 MSP/FW3. All rights reserved.

namespace NvtFwCombiner.Infrastructure.IcFiles;

internal sealed partial class BuiltInIcTreeSource
{
    private static void VerifyReceiptFiles(
        BuiltInIcTreeReceipt receipt, Dictionary<string, (int Length, string Sha256)> rawFiles)
    {
        string? previous = null;
        foreach (BuiltInIcTreeReceiptFile file in receipt.Files)
        {
            if (previous is not null && CompareH3Paths(previous, file.Path) >= 0)
            {
                throw Refuse(BuiltInIcTreeRefusalCode.ReceiptOrderMismatch, file.Path);
            }

            previous = file.Path;
            (int length, string sha256) = rawFiles[file.Path];
            if (!StringComparer.Ordinal.Equals(file.RawSha256, sha256))
            {
                throw Refuse(BuiltInIcTreeRefusalCode.HashMismatch, file.Path);
            }

            if (file.Length != length)
            {
                throw Refuse(BuiltInIcTreeRefusalCode.ReceiptLengthMismatch, file.Path);
            }
        }
    }
}
