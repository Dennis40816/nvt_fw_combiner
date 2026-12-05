// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Infrastructure.UserScripts;

internal sealed partial class UserScriptUserFolder
{
    private bool HasRevisionedContent()
    {
        // The lock and empty import directories can exist before the first reservation.
        // Legacy approval-file presence prevents revision reset after an upgrade; its contents grant no consent.
        string[] documents = ["script-approvals.json", UserScriptCatalog.GlobalsFileName, UserScriptCatalog.InterpretersFileName];
        foreach (string name in documents)
        {
            string path = Path.Combine(Root, name);
            RejectLinkedAncestors(path);
            try
            {
                _ = File.GetAttributes(path);
                return true;
            }
            catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
            {
                // This optional document supplies no evidence of a previous reservation.
            }
        }

        string scripts = Path.Combine(Root, "scripts");
        RejectLinkedAncestors(scripts);
        FileAttributes attributes;
        try
        {
            attributes = File.GetAttributes(scripts);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }

        if ((attributes & FileAttributes.Directory) == 0)
        {
            return true;
        }

        foreach (string directory in Directory.EnumerateFileSystemEntries(scripts))
        {
            RejectLinkedAncestors(directory);
            if (!Directory.Exists(directory) || Directory.EnumerateFileSystemEntries(directory).Any())
            {
                return true;
            }
        }

        return false;
    }
}
