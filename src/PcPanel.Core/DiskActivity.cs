namespace PcPanel.Core;

/// <summary>Rules for the row of small graphs that shows how busy the drives are.</summary>
public static class DiskActivity
{
    /// <summary>Windows counts idle time. It can be a little over 100% or missing.</summary>
    public static double? FromIdle(double? idlePercent) =>
        idlePercent is double idle && double.IsFinite(idle) ? Math.Clamp(100 - idle, 0, 100) : null;

    /// <summary>Up to four drives share one row; more go to rows of three, so the numbers keep their room.</summary>
    public static int Columns(int drives) => drives <= 4 ? Math.Max(1, drives) : 3;

    /// <summary>With four in a row there is no room for the word beside the letter.</summary>
    public static bool HasWord(int drives) => Columns(drives) <= 3;
}
