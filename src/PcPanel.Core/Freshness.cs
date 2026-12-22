namespace PcPanel.Core;

public enum FeedState { Missing, Live, Stale }

/// <summary>
/// Tells live data from frozen data by a value that must keep changing (AIDA64 shares its clock
/// with seconds). Uses elapsed time from a steady clock, so sleep and clock changes do not matter.
/// </summary>
public sealed class Freshness(TimeSpan limit)
{
    /// <summary>
    /// AIDA64 writes its shared values about every 5 s by default (measured:
    /// 4.2 to 5.6 s), so data counts as frozen only after three missed updates.
    /// </summary>
    public static readonly TimeSpan AidaLimit = TimeSpan.FromSeconds(16);

    private string? last;
    private TimeSpan changedAt, askedAt;

    public FeedState State { get; private set; } = FeedState.Missing;

    public FeedState Update(string? heartbeat, TimeSpan now)
    {
        // After a long gap (sleep) the last known value says nothing about now.
        if (now - askedAt >= limit) last = null;
        askedAt = now;
        if (string.IsNullOrEmpty(heartbeat))
        {
            last = null;
            return State = FeedState.Missing;
        }
        if (heartbeat != last)
        {
            // The first value alone proves nothing: it can be left over from a crash.
            bool first = last is null;
            last = heartbeat;
            changedAt = now;
            return State = first ? FeedState.Stale : FeedState.Live;
        }
        if (now - changedAt > limit) State = FeedState.Stale;
        return State;
    }
}
