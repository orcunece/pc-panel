namespace PcPanel.Core;

public enum Level { Ok, Amber, Red }

/// <summary>
/// Turns values into warning levels without flicker: a level starts after the value stayed over the
/// limit for 5 s and ends only when the value is clearly below it again.
/// </summary>
public sealed class LevelWatch
{
    private sealed class Entry { public Level Level; public TimeSpan? AmberSince, RedSince; }

    private static readonly TimeSpan Hold = TimeSpan.FromSeconds(5);
    private readonly Dictionary<string, Entry> entries = [];

    public Level Update(string id, double? value, Limit limit, double margin, TimeSpan now)
    {
        if (!entries.TryGetValue(id, out Entry? e)) entries[id] = e = new Entry();
        if (value is not double v)
        {
            entries.Remove(id);
            return Level.Ok;
        }
        e.AmberSince = v >= limit.Amber ? e.AmberSince ?? now : null;
        e.RedSince = v >= limit.Red ? e.RedSince ?? now : null;
        bool Long(TimeSpan? since) => since is TimeSpan t && now - t >= Hold;
        Level keep = e.Level switch
        {
            Level.Red when v > limit.Red - margin => Level.Red,
            Level.Red or Level.Amber when v > limit.Amber - margin => Level.Amber,
            _ => Level.Ok,
        };
        Level start = Long(e.RedSince) ? Level.Red : Long(e.AmberSince) ? Level.Amber : Level.Ok;
        return e.Level = start > keep ? start : keep;
    }
}

public enum IssueKind { Temperature, Space, Vpn, NoSensors }

/// <param name="Subject">cpu, gpu, mem, vram, vpn, sensors, service or a drive letter.</param>
public sealed record Issue(IssueKind Kind, Level Level, string Subject, double Value = 0, long Free = 0)
{
    /// <summary>Red first, then a lost VPN, then amber values, then missing sensor data.</summary>
    public int Rank => Kind switch
    {
        IssueKind.NoSensors => 0,
        IssueKind.Vpn => 15,
        IssueKind.Temperature => (int)Level * 10,
        _ => (int)Level * 10 - 1,
    };
}

public sealed record Assessment(IReadOnlyList<Issue> Issues, IReadOnlyDictionary<string, Level> Levels)
{
    public Level this[string id] => Levels.GetValueOrDefault(id);
}

public sealed class Assessor
{
    private readonly LevelWatch watch = new();
    private bool vpnSeen;

    public Assessment Assess(Snapshot s, Settings settings, TimeSpan now)
    {
        var issues = new List<Issue>();
        var levels = new Dictionary<string, Level>();
        void Check(string id, IssueKind kind, string subject, double? value, string limit, double margin, long free = 0)
        {
            Level level = watch.Update(id, value, settings.Limits[limit], margin, now);
            levels[id] = level;
            if (level != Level.Ok) issues.Add(new Issue(kind, level, subject, value ?? 0, free));
        }

        if (settings.Shows("cpu")) Check("cpu", IssueKind.Temperature, "cpu", s.CpuTemperature, "cpu", 3);
        if (settings.Shows("gpu")) Check("gpu", IssueKind.Temperature, "gpu", s.GpuTemperature, "gpu", 3);
        if (settings.Shows("mem") && settings.Shows("ram")) Check("mem", IssueKind.Space, "mem", Snapshot.Percent(s.MemoryUsed, s.MemoryTotal), "mem", 1);
        if (settings.Shows("gpu") && settings.Shows("vram")) Check("vram", IssueKind.Space, "vram", Snapshot.Percent(s.VideoUsed, s.VideoTotal), "mem", 1);
        if (settings.Shows("disk"))
            foreach (DriveInfoLine d in s.Drives.Where(d => settings.Shows("drv:" + d.Letter)))
            {
                Check("full:" + d.Letter, IssueKind.Space, d.Letter, d.UsedPercent, "full", 1, d.FreeBytes);
                Check("temp:" + d.Letter, IssueKind.Temperature, d.Letter, d.Temperature, "disk", 3);
            }

        AdapterInfo? vpn = s.Adapters.FirstOrDefault(a => a.Id == "vpn");
        vpnSeen |= vpn is { Exists: true } or { Connected: true };
        if (settings.WarnVpn && vpn is { Connected: false } && (vpnSeen || vpn.Exists || settings.VpnAdapter.Length > 0)) issues.Add(new Issue(IssueKind.Vpn, Level.Amber, "vpn"));
        if (s.Sensors != FeedState.Live) issues.Add(new Issue(IssueKind.NoSensors, Level.Ok, s.ServiceMissing ? "service" : "sensors"));
        return new Assessment([.. issues.OrderByDescending(i => i.Rank)], levels);
    }
}
