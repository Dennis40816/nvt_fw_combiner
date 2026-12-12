namespace NvtFwCombiner.Domain.Firmware;

/// <summary>Stable logical DPCMI vocabulary shared by declarations and projections.</summary>
public static class DpcmiMetadataContract
{
    /// <summary>One Initial Code structure at CMD1 Page 0 registers 16h-18h.</summary>
    public const string StructureId = "dpcmi";

    /// <summary>First CMD1 Page 0 register in the structure.</summary>
    public const int FirstRegister = 0x16;

    /// <summary>Jira bits 7:0 in register 16h.</summary>
    public const string JiraLowFieldId = "jira-low";

    /// <summary>DP major version byte in register 17h.</summary>
    public const string MajorVersionFieldId = "dp-major";

    /// <summary>DP minor version nibble in register 18h bits 7:4.</summary>
    public const string MinorVersionFieldId = "dp-minor";

    /// <summary>Jira bits 11:8 in register 18h bits 3:0.</summary>
    public const string JiraHighFieldId = "jira-high";
}
