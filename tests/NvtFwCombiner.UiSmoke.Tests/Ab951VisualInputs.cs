using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Synthetic inputs shared by the release example and layout reference scene.</summary>
internal static class Ab951VisualInputs
{
    internal static string[] Arguments(TempWorkspace inputs)
    {
        byte[] tp = new byte[0x37000];
        tp[0x22200] = 0x31;
        tp[0x22201] = 0xCE;
        tp[0x2220C] = 0x84;
        tp[0x36017] = 1;
        NvtEndFlagTestData.WriteBackup(tp, 0x36FFC);
        return ["--workflow", "ab-merge", "--ic", "NT51951", "--ic-num", "single",
            "--dp", inputs.Write("dp.bin", new byte[0x100000]),
            "--tp-a", inputs.Write("tp-a.bin", tp), "--tp-b", inputs.Write("tp-b.bin", tp)];
    }

    internal static string Ldc(TempWorkspace inputs)
    {
        byte[] ldc = new byte[0xE1000];
        ldc[0x4320A] = 0x80;
        return inputs.Write("ldc.bin", ldc);
    }
}
