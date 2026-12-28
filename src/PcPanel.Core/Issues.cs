namespace PcPanel.Core;

public enum Level { Ok, Amber, Red }

/// <summary>
/// Turns values into warning levels without flicker: a level starts after the value stayed over the
/// limit for 5 s. The warning ends only when the value was clearly below the limit for a while without a break.
/// A value that goes to and fro around its limit would otherwise move the whole panel each time.
/// </summary>
public sealed class LevelWatch
{
    private sealed class Entry { public Level Level; public TimeSpan? AmberSince, RedSince, Start, CalmSince; public int Limit; }

    private static readonly TimeSpan Hold = TimeSpan.FromSeconds(5);
    private readonly Dictionary<string, Entry> entries = [];

    /// <param name="stays">How long the value must be fine before the warning goes.</param>
    public Level Update(string id, double? value, Limit limit, double margin, TimeSpan now, TimeSpan stays)
    {
        if (!entries.TryGetValue(id, out Entry? e)) entries[id] = e = new Entry();
        if (value is not double v)
        {
            entries.Remove(id);
            return Level.Ok;
        }
        e.AmberSince = v >= limit.Amber ? e.AmberSince ?? now : null;
        e.RedSince = v >= limit.Red ? e.RedSince ?? now : null;
        // Someone who just changed the first limit wants to see at once what it does.
        if (e.Limit != limit.Amber) (e.Limit, stays, margin) = (limit.Amber, TimeSpan.Zero, 0);
        e.CalmSince = e.Level == Level.Ok || v > limit.Amber - margin ? null : e.CalmSince ?? now;
        bool Long(TimeSpan? since) => since is TimeSpan t && now - t >= Hold;
        Level keep = e.Level switch
        {
            Level.Red when v > limit.Red - margin => Level.Red,
            Level.Red or Level.Amber when e.CalmSince is not TimeSpan t || now - t < stays => Level.Amber,
            _ => Level.Ok,
        };
        Level start = Long(e.RedSince) ? Level.Red : Long(e.AmberSince) ? Level.Amber : Level.Ok;
        e.Level = start > keep ? start : keep;
        // The whole time above the first limit, also when the value dips for a moment while the warning lasts.
        e.Start = e.Level == Level.Ok ? null : e.Start ?? e.AmberSince ?? now;
        if (e.Level == Level.Ok) e.CalmSince = null;
        return e.Level;
    }

    /// <summary>How long the value is above its first limit; null without a warning.</summary>
    public TimeSpan? Lasting(string id, TimeSpan now) => entries.TryGetValue(id, out Entry? e) && e.Start is TimeSpan t ? now - t : null;

    /// <summary>The value is fine again; the warning only waits whether it stays so.</summary>
    public bool Calm(string id) => entries.TryGetValue(id, out Entry? e) && e.CalmSince is not null;
}

public enum IssueKind { Temperature, Space, Vpn, NoSensors, Health, Battery }

/// <param name="Subject">cpu, gpu, mem, vram, battery, vpn, sensors, service or a drive letter.</param>
/// <param name="Limit">The first limit.</param>
/// <param name="Lasting">How long it lasts already.</param>
/// <param name="Calm">The value is fine again, the warning goes soon.</param>
public sealed record Issue(IssueKind Kind, Level Level, string Subject, double Value = 0, long Free = 0, int Limit = 0, TimeSpan Lasting = default, bool Calm = false)
{
    /// <summary>Red first, then a lost VPN, then amber values, then what is fine again, then missing sensor data.</summary>
    public int Rank => Kind switch
    {
        _ when Calm => 5,
        IssueKind.NoSensors => 0,
        IssueKind.Vpn => 15,
        // A drive that fails comes before everything, one that wears out before a full or warm one.
        IssueKind.Health => Level == Level.Red ? 25 : 12,
        // Soon the PC goes off: before all that is only hot or full.
        IssueKind.Battery => Level == Level.Red ? 22 : 11,
        IssueKind.Temperature => (int)Level * 10,
        _ => (int)Level * 10 - 1,
    };
}

/// <summary>
/// The warning as its words tell it. A temperature and a time that change every second would have these lines drawn anew
/// every second, which costs a sixth more than a panel without a warning. So the words follow every five seconds,
/// and at once when it becomes another warning, gets worse or better, or its limit changes.
/// </summary>
public sealed class ToldIssue
{
    // A little less than five seconds: a tick that comes a moment early must not wait for the next one.
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(4.5);
    private DateTime at;

    public Issue? Now { get; private set; }

    /// <summary>The next update takes the new words in any case.</summary>
    public void Forget() => Now = null;

    /// <returns>True when the words are new.</returns>
    public bool Update(Issue latest, DateTime now)
    {
        bool same = Now is Issue told && (told.Kind, told.Level, told.Subject, told.Calm, told.Limit) == (latest.Kind, latest.Level, latest.Subject, latest.Calm, latest.Limit);
        // A shorter time means that it ended and came again. A clock that was set back must not hold the words.
        if (same && latest.Lasting >= Now!.Lasting && now >= at && now - at < Every) return false;
        (Now, at) = (latest, now);
        return true;
    }
}

public sealed record Assessment(IReadOnlyList<Issue> Issues, IReadOnlyDictionary<string, Level> Levels, IReadOnlyDictionary<string, TimeSpan> Times)
{
    /// <summary>How long a value is above its first limit; null without a warning.</summary>
    public TimeSpan? Lasting(string id) => Times.TryGetValue(id, out TimeSpan t) ? t : null;
    public Level this[string id] => Levels.GetValueOrDefault(id);
}

public sealed class Assessor
{
    private readonly LevelWatch watch = new();
    private readonly HealthWatch health = new();
    private bool vpnSeen;
    private TimeSpan? vpnLost;

    private readonly Dictionary<string, (string Model, string Unit)> units = [];

    /// <summary>The drive itself, not its letter. While the service is silent the last one stays, as long as the model is the same.</summary>
    public string HealthKey(DriveInfoLine d)
    {
        if (d.Unit.Length > 0) units[d.Letter] = (d.Model, d.Unit);
        return units.TryGetValue(d.Letter, out var last) && last.Model == d.Model ? last.Unit : $"{d.Letter}|{d.Model}";
    }

    public Assessment Assess(Snapshot s, Settings settings, TimeSpan now)
    {
        var issues = new List<Issue>();
        var levels = new Dictionary<string, Level>();
        var times = new Dictionary<string, TimeSpan>();
        TimeSpan stays = TimeSpan.FromSeconds(settings.WarningStays);
        void Check(string id, IssueKind kind, string subject, double? value, Limit limit, double margin, long free = 0)
        {
            Level level = watch.Update(id, value, limit, margin, now, stays);
            levels[id] = level;
            if (level == Level.Ok) return;
            times[id] = watch.Lasting(id, now) ?? default;
            issues.Add(new Issue(kind, level, subject, value ?? 0, free, limit.Amber, times[id], watch.Calm(id)));
        }

        if (settings.Shows("cpu")) Check("cpu", IssueKind.Temperature, "cpu", s.CpuTemperature, settings.Limits["cpu"], 3);
        if (settings.Shows("gpu")) Check("gpu", IssueKind.Temperature, "gpu", s.GpuTemperature, settings.Limits["gpu"], 3);
        if (settings.Shows("mem")) Check("mem", IssueKind.Space, "mem", Snapshot.Percent(s.MemoryUsed, s.MemoryTotal), settings.Limits["mem"], 1);
        if (settings.Shows("gpu") && settings.Shows("vram")) Check("vram", IssueKind.Space, "vram", Snapshot.Percent(s.VideoUsed, s.VideoTotal), settings.Limits["mem"], 1);
        if (settings.Shows("battery") && s.Battery is BatteryInfo battery)
        {
            // It only falls while the PC runs from it, and the plug ends it: nothing to watch for flicker.
            levels["battery"] = battery.Level;
            if (battery.Level != Level.Ok && settings.WarnBattery) issues.Add(new Issue(IssueKind.Battery, battery.Level, "battery", battery.Percent));
        }
        var warned = new HashSet<string>();
        foreach (DriveInfoLine d in s.Drives)
        {
            if (settings.Shows("disk") && settings.Shows("drv:" + d.Letter))
            {
                // A stick with a system to install is full, and that is fine.
                if (d.Kind != DriveKind.Removable) Check("full:" + d.Letter, IssueKind.Space, d.Letter, d.UsedPercent, settings.Limits["full"], 1, d.FreeBytes);
                Check("temp:" + d.Letter, IssueKind.Temperature, d.Letter, d.Temperature, settings.DriveLimit(d), 3);
            }
            // Someone who hides a drive from the panel still wants to know that it fails.
            string key = HealthKey(d);
            DriveHealth settled = health.Update(key, d.Health, now, stays);
            if (settled == DriveHealth.Good) settings.ForgetSeen(key);
            // The number is noted at the first look after the click; an older file has none yet.
            else if (d.Sectors is double sectors && settings.SeenHealth.Contains(key) && sectors > settings.SeenCounts.GetValueOrDefault(key, double.MaxValue)) settings.ForgetSeen(key);
            else if (d.Sectors is double first && settings.SeenHealth.Contains(key)) settings.SeenCounts.TryAdd(key, first);
            Level level = settled switch { DriveHealth.Bad => Level.Red, DriveHealth.Caution => Level.Amber, _ => Level.Ok };
            levels["health:" + d.Letter] = level;
            if (level == Level.Ok || !settings.WarnHealth || (level == Level.Amber && settings.SeenHealth.Contains(key))) continue;
            // Two letters on one drive are one warning.
            if (!warned.Add(key)) continue;
            issues.Add(new Issue(IssueKind.Health, level, d.Letter));
        }

        AdapterInfo? vpn = s.Adapters.FirstOrDefault(a => a.Id == "vpn");
        vpnSeen |= vpn is { Exists: true } or { Connected: true };
        bool lost = settings.WarnVpn && vpn is { Connected: false } && (vpnSeen || vpn.Exists || settings.VpnAdapter.Length > 0);
        vpnLost = lost ? vpnLost ?? now : null;
        if (vpnLost is TimeSpan since) issues.Add(new Issue(IssueKind.Vpn, Level.Amber, "vpn", Lasting: now - since));
        if (s.Sensors != FeedState.Live) issues.Add(new Issue(IssueKind.NoSensors, Level.Ok, s.ServiceMissing ? "service" : "sensors"));
        return new Assessment([.. issues.OrderByDescending(i => i.Rank)], levels, times);
    }
}
