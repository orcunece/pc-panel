namespace PcPanel.Core;

/// <summary>Turns growing byte counters into bytes per second over the time that really passed.</summary>
public sealed class RateMeter
{
    private long? bytes;
    private TimeSpan at;

    /// <returns>The rate, or null when there is no valid earlier sample (start, counter reset, long gap).</returns>
    public double? Update(long? counter, TimeSpan now)
    {
        double? rate = null;
        double seconds = (now - at).TotalSeconds;
        if (counter is long c && bytes is long b && c >= b && seconds > 0 && seconds < 10)
            rate = (c - b) / seconds;
        bytes = counter;
        at = now;
        return rate;
    }
}
