namespace MineGold.Core.Services;

public static class SystemRam
{
    /// <summary>Total physical RAM in MB, rounded down to nearest 512 MB.</summary>
    public static readonly int TotalMb = DetectTotalMb();

    /// <summary>Sensible default: half of total RAM, min 2 GB, max 16 GB.</summary>
    public static readonly int DefaultMb = Math.Clamp(
        RoundTo512(TotalMb / 2), 2048, 16384);

    private static int DetectTotalMb()
    {
        try
        {
            // GCMemoryInfo reflects physical RAM available to the process / OS
            long bytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
            if (bytes > 0)
                return (int)(bytes / 1024 / 1024);
        }
        catch { }
        return 8192; // safe fallback
    }

    private static int RoundTo512(int mb) => (mb / 512) * 512;
}
