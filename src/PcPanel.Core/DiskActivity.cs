namespace PcPanel.Core;

public static class DiskActivity
{
    /// <summary>Windows counts idle time. It can be a little over 100% or missing.</summary>
    public static double? FromIdle(double? idlePercent) =>
        idlePercent is double idle && double.IsFinite(idle) ? Math.Clamp(100 - idle, 0, 100) : null;
}
