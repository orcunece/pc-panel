namespace PcPanel.Core;

/// <summary>One line of the record (SMART) of a disk with a SATA inside, also over USB.</summary>
/// <param name="Value">The maker's own scale: high is good.</param>
/// <param name="Threshold">Below this the maker calls the disk failing; 0 means that it says nothing.</param>
/// <param name="Raw">The counted number, such as sectors.</param>
public readonly record struct RecordLine(byte Id, byte Value, byte Threshold, uint Raw);

/// <summary>
/// Judges the record of a disk as CrystalDiskInfo does by default. The sensor library cannot: for hard disks it asks for one
/// line with three numbers at once and never finds it (DiskInfoToolkit 1.1.2), and it loses the thresholds after its first
/// reading. SSDs with NVMe have another record, which the library judges well.
/// </summary>
public static class DriveRecord
{
    public const byte Reallocated = 0x05, Pending = 0xC5, Uncorrectable = 0xC6;

    /// <summary>The bad sectors of a hard disk by the line that counts them. What the disk does not count (all bits set) is missing.</summary>
    public static IReadOnlyDictionary<byte, uint> Sectors(IEnumerable<RecordLine> lines) =>
        lines.Where(l => l.Id is Reallocated or Pending or Uncorrectable && l.Raw != uint.MaxValue).DistinctBy(l => l.Id).ToDictionary(l => l.Id, Count);

    /// <summary>Some makers pack two numbers into the line of the replaced sectors: the sectors below, and above them how often it happened.</summary>
    private static uint Count(RecordLine l) => l.Id == Reallocated && (l.Raw & 0xFFFF) is > 0 and uint sectors ? sectors : l.Raw;

    /// <summary>Lines of a hard disk whose threshold means a failure. Temperatures are not among them: they have a warning of their own.</summary>
    private static bool Tells(byte id) => id is (>= 0x01 and <= 0x0D) or 0x16 or (>= 0xBB and <= 0xBD) or (>= 0xBF and <= 0xC1) or (>= 0xC3 and <= 0xD1) or 0xD3 or 0xD4 or (>= 0xDC and <= 0xE4) or 0xE6 or 0xE7 or 0xF0 or 0xFA or 0xFE;

    /// <summary>
    /// The thresholds that surely came from the maker's table. The library first fills their place with a reserved byte of the
    /// record, and each later reading shows that byte again. Only where it is 0, another number at the beginning was a threshold.
    /// </summary>
    /// <param name="first">What stood there at the first reading. What cannot be trusted is taken out for good.</param>
    public static void Trust(Dictionary<byte, byte> first, IEnumerable<(byte Id, byte Reserved)> later)
    {
        foreach ((byte id, byte reserved) in later) if (reserved != 0) first.Remove(id);
    }

    /// <summary>The library also says 0 for the life of an SSD it knows nothing about. A real 0 stands in one of the lines that count the life.</summary>
    public static bool Knows(double life, IEnumerable<RecordLine> lines) => life > 0 || lines.Any(l => l is { Id: 0xA9 or 0xB1 or 0xCA or 0xE6 or 0xE7 or 0xE8 or 0xE9, Value: 0 });

    public static DriveHealth Judge(IReadOnlyCollection<RecordLine> lines, bool ssd)
    {
        // An SSD has more lines that tell of its end, such as its spare room (0xE8). Temperatures (0xBE, 0xC2) never do.
        RecordLine[] judged = [.. lines.Where(l => l.Threshold > 0 && (ssd ? l.Id is not (0xBE or 0xC2) : Tells(l.Id)))];
        if (judged.Any(l => l.Value < l.Threshold)) return DriveHealth.Bad;
        // What an SSD counts there differs from maker to maker: only its thresholds are clear.
        if (ssd) return judged.Length > 0 ? DriveHealth.Good : DriveHealth.Unknown;
        IReadOnlyDictionary<byte, uint> sectors = Sectors(lines);
        return sectors.Count == 0 ? DriveHealth.Unknown : sectors.Values.Any(n => n > 0) ? DriveHealth.Caution : DriveHealth.Good;
    }
}

/// <summary>Settles the counts of bad sectors in the service: another number counts after two new readings in a row on the same side of the old one, so one wrong reading, too high or too low, warns nobody.</summary>
public sealed class SectorReadings
{
    private IReadOnlyDictionary<byte, uint> last = new Dictionary<byte, uint>();

    public IReadOnlyDictionary<byte, uint> Settled { get; private set; } = new Dictionary<byte, uint>();

    /// <returns>Whether a count that was known before is higher now.</returns>
    public bool Add(IReadOnlyDictionary<byte, uint> reading)
    {
        var now = new Dictionary<byte, uint>(Settled);
        bool more = false;
        foreach ((byte id, uint count) in reading)
        {
            if (!last.TryGetValue(id, out uint one)) continue;
            (uint low, uint high) = (Math.Min(one, count), Math.Max(one, count));
            if (!now.TryGetValue(id, out uint before)) now[id] = low;
            else if (low > before) (now[id], more) = (low, true);
            else if (high < before) now[id] = high;
        }
        (last, Settled) = (reading, now);
        return more;
    }
}
