using System.Security.Cryptography;
using System.Text;

namespace PcPanel.Core;

/// <summary>What a drive says about itself in its own record (SMART). The numbers go through the pipe of the sensor service.</summary>
public enum DriveHealth { Unknown = 0, Good = 1, Caution = 2, Bad = 3 }

/// <summary>
/// Settles the readings of one drive, in the service: only there it is known whether a reading is new. Another state counts
/// after two new readings in a row that are not the old one. While a disk sleeps nothing is added, so nothing is confirmed.
/// </summary>
public sealed class HealthReadings
{
    private bool doubted;

    public DriveHealth Settled { get; private set; }

    public void Add(DriveHealth reading)
    {
        if (reading == DriveHealth.Unknown) return;
        if (reading == Settled) { doubted = false; return; }
        // A drive that is fine at the first look needs no second one.
        if (doubted || (Settled == DriveHealth.Unknown && reading == DriveHealth.Good)) (Settled, doubted) = (reading, false);
        else doubted = true;
    }

    /// <summary>Tells one drive from another of the same model, without giving its serial number away.</summary>
    public static string Unit(string? serial, string model) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"PC Panel|{model.Trim()}|{serial?.Trim()}")).AsSpan(0, 8));
}

/// <summary>Keeps the state of each drive in the panel: worse counts at once, better only after a while, and no answer changes nothing.</summary>
public sealed class HealthWatch
{
    private sealed class Entry { public DriveHealth Shown; public TimeSpan? BetterSince; }

    private readonly Dictionary<string, Entry> entries = [];

    /// <param name="stays">How long a better state must last before a warning goes.</param>
    public DriveHealth Update(string drive, DriveHealth now, TimeSpan at, TimeSpan stays)
    {
        if (!entries.TryGetValue(drive, out Entry? e)) entries[drive] = e = new Entry();
        if (now == DriveHealth.Unknown) { e.BetterSince = null; return e.Shown; }
        e.BetterSince = now < e.Shown ? e.BetterSince ?? at : null;
        if (now > e.Shown || at - e.BetterSince >= stays) (e.Shown, e.BetterSince) = (now, null);
        return e.Shown;
    }
}
