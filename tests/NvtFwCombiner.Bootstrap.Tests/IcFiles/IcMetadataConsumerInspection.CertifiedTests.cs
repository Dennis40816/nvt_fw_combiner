// Copyright (c) 2026 MSP/FW3. All rights reserved.


namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Reuses all ten certified cases from the existing IC metadata decoder comparison.</summary>
public sealed partial class IcMetadataConsumerInspectionTests
{
    /// <summary>Eight Standard and two AB cases carry their exact source and map pairs.</summary>
    public static TheoryData<string, string, string> CertifiedCases()
    {
        TheoryData<string, string, string> rows = [];
        rows.Add("nt51923-gen-flash", "ic/nt51923.yaml", "nt51923-standard-merge-256k");
        rows.Add("nt51926-gen-flash", "ic/nt51926.yaml", "nt51926-standard-merge-256k");
        rows.Add("nt51927-gen-flash", "ic/nt51927.yaml", "nt51927-standard-merge-256k-nt51927-standard-merge-gen-flash");
        rows.Add("nt51928-gen-flash", "ic/nt51928.yaml", "nt51928-standard-merge-512k");
        rows.Add("nt51929-gen-flash", "ic/nt51929.yaml", "nt51929-standard-merge-256k");
        rows.Add("nt51932-gen-flash", "ic/nt51929.yaml", "nt51932-standard-merge-256k");
        rows.Add("51950-dp-256k", "ic/nt51950.yaml", "nt51950-standard-merge-256k");
        rows.Add("51951-dp-512k", "ic/nt51951.yaml", "nt51951-standard-merge-512k");
        rows.Add("nt51950-ab-osd-d03t02-20260924", "ic/nt51950.yaml", "nt51950-ab-merge-512k-ab-merge-banks");
        rows.Add("nt51929-ab-t05-d06", "ic/nt51929.yaml", "nt51929-ab-merge-512k-ab-merge-ic-count1");
        return rows;
    }

}
