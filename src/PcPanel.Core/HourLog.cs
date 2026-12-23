namespace PcPanel.Core;

/// <summary>
/// One hour of one value: 360 points, each the highest of ten seconds. A point belongs to a time, so a PC that slept has a gap
/// and a slow refresh does not stretch the hour. Only finished points are given out: the picture changes every ten seconds.
/// </summary>
public sealed class HourLog
{
    public const int Points = 360;
    private static readonly long Ticks = TimeSpan.FromSeconds(10).Ticks;

    private readonly float[] values = new float[Points];
    private long open = long.MinValue, shift;
    private float highest = float.NaN;

    public HourLog() => Array.Fill(values, float.NaN);

    /// <summary>Another number whenever the picture changed.</summary>
    public int Version { get; private set; }

    /// <summary>The oldest point is 0. Null: nothing was read then.</summary>
    public double? this[int i] => float.IsNaN(values[i]) ? null : values[i];

    /// <summary>When a point begins, in UTC; <see cref="Points"/> is the end of the newest one. Null before the first reading.</summary>
    public DateTime? TimeOf(int i) => open == long.MinValue ? null : new DateTime((open - shift - Points + i) * Ticks, DateTimeKind.Utc);

    public double? Highest
    {
        get
        {
            float top = float.NaN;
            foreach (float v in values) if (!float.IsNaN(v) && !(v <= top)) top = v;
            return float.IsNaN(top) ? null : top;
        }
    }

    /// <param name="at">A time that goes on while the PC sleeps: the clock in UTC. When someone sets it back, the hour goes on from where it was.</param>
    public void Add(double? value, DateTime at)
    {
        long slot = at.Ticks / Ticks + shift;
        if (open == long.MinValue) open = slot;
        if (slot < open) { shift += open - slot; slot = open; }
        if (slot > open)
        {
            long passed = slot - open;
            Push(highest);
            // Ten seconds without a reading stay empty: nobody knows what was.
            for (long i = 1; i < Math.Min(passed, Points + 1); i++) Push(float.NaN);
            (open, highest) = (slot, float.NaN);
            Version++;
        }
        if (value is double v && double.IsFinite(v) && !(v <= highest)) highest = (float)v;
    }

    private bool Known(int from, int to)
    {
        for (int i = from; i <= to; i++) if (float.IsNaN(values[i])) return false;
        return true;
    }

    private void Push(float value)
    {
        Array.Copy(values, 1, values, 0, Points - 1);
        values[^1] = value;
    }

    public void Clear()
    {
        Array.Fill(values, float.NaN);
        (open, highest) = (long.MinValue, float.NaN);
        Version++;
    }

    /// <summary>The parts of the hour above the first limit. A dip of up to a minute does not cut a part; it is red when it reached the second limit.</summary>
    public IReadOnlyList<(int From, int To, Level Level)> Above(Limit limit)
    {
        const int Dip = 6;
        var parts = new List<(int From, int To, Level Level)>();
        for (int i = 0; i < Points; i++)
        {
            if (!(values[i] >= limit.Amber)) continue;
            Level level = values[i] >= limit.Red ? Level.Red : Level.Amber;
            if (parts.Count > 0 && parts[^1] is var last && i - last.To <= Dip && Known(last.To, i)) parts[^1] = (last.From, i, level > last.Level ? level : last.Level);
            else parts.Add((i, i, level));
        }
        return parts;
    }
}

/// <summary>The last hour of the processor or of the graphics.</summary>
public sealed class Hour
{
    public HourLog Temperature { get; } = new();
    public HourLog Load { get; } = new();

    private string source = "";

    /// <param name="from">The sensor of the temperature. Another one begins anew, because two sensors make no common line; the load goes on.</param>
    public void Add(double? temperature, double? load, DateTime at, string from)
    {
        if (temperature is not null && from != source) { if (source.Length > 0) Temperature.Clear(); source = from; }
        Temperature.Add(temperature, at);
        Load.Add(load, at);
    }

    public void Clear() { Temperature.Clear(); Load.Clear(); }
}
