using System.Reflection;
using DiskInfoToolkit.Enums.Interop;
using DiskInfoToolkit.Interop.Enums;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Hardware.Storage;
using LibreHardwareMonitor.PawnIo;
using PcPanel.Core;
using SensorValue = PcPanel.Core.SensorValue;

namespace PcPanel.Sensors;

/// <summary>Reads processor, board and disks. One part that fails does not stop the others.</summary>
internal sealed class SensorReader(Action<string> log) : IDisposable
{
    private const long DiskInterval = 30_000, DiskRetry = 5_000, DiskMemory = 120_000, Pause = 10 * 60_000;
    private static readonly string Version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "";

    private readonly Dictionary<string, (int Failures, long Next)> parts = [];
    /// <param name="Thresholds">Those of the first reading: the library puts something else in their place later.</param>
    private sealed record Record(StorageDevice Disk, Dictionary<byte, byte> Thresholds)
    {
        public object? Last;
    }
    private sealed class DiskState(Record record) { public readonly Record Record = record; public List<SensorValue> Values = []; public long Next, Good; public int Misses; public bool Ever; public readonly HealthReadings Health = new(); public readonly SectorReadings Sectors = new(); public string? Unit; }
    private readonly Dictionary<string, DiskState> disks = [];
    private readonly DiskSearch search = new();
    private Computer? computer;

    public SensorMessage Read()
    {
        computer ??= Open();
        long now = Environment.TickCount64;
        if (search.Due(now)) FindMissing(now);
        var values = new List<SensorValue>();
        IHardware[] all = [.. computer.Hardware];
        foreach (IHardware h in all)
        {
            string id = h.Identifier.ToString();
            (int failures, long next) = parts.GetValueOrDefault(id);
            if (h is StorageDevice disk)
            {
                // The same place can get another disk.
                if (!disks.TryGetValue(id, out DiskState? state) || !ReferenceEquals(state.Record.Disk, disk)) disks[id] = state = new DiskState(Open(disk));
                if (now >= next && now >= state.Next) ReadDisk(disk, id, state, failures, now);
                values.Add(new SensorValue(id, "disk", "present", "Disk", 1, SensorMessage.Clean(h.Name), disk.Storage.DriveNumber));
                values.AddRange(state.Values);
                values.AddRange(state.Sectors.Settled.Select(s => new SensorValue($"{id}/sectors/{s.Key:x2}", "disk", "sectors", s.Key switch { DriveRecord.Reallocated => "Reallocated sectors", DriveRecord.Pending => "Pending sectors", _ => "Uncorrectable sectors" }, s.Value, SensorMessage.Clean(h.Name), disk.Storage.DriveNumber)));
                if (state.Health.Settled != DriveHealth.Unknown)
                    values.Add(new SensorValue(id + ServicePicker.HealthPart + (state.Unit ??= HealthReadings.Unit(disk.Storage.SerialNumber, disk.Storage.Model ?? h.Name)), "disk", "health", "Health", (int)state.Health.Settled, SensorMessage.Clean(h.Name), disk.Storage.DriveNumber));
            }
            else if (now >= next && Update(h, id, failures, now)) values.AddRange(Values(h, h.HardwareType == HardwareType.Cpu ? "cpu" : "board", null));
        }
        foreach (string gone in disks.Keys.Except(all.Select(h => h.Identifier.ToString())).ToList()) disks.Remove(gone);
        return new SensorMessage(Version, PawnIo.Version?.ToString(3), values);
    }

    /// <summary>A disk that did not answer when the library looked for disks gets another chance.</summary>
    private void FindMissing(long now)
    {
        try
        {
            int[] found = [.. computer!.Hardware.OfType<StorageDevice>().Select(d => d.Storage.DriveNumber)];
            (IReadOnlyList<int> missing, IReadOnlyList<int> fresh, IReadOnlyList<int> back) = search.Compare(now, WindowsDisks.Inside(), found);
            if (back.Count > 0) log($"found on another look: disk {string.Join(", ", back)}");
            if (fresh.Count > 0) log($"Windows has disk {string.Join(", ", fresh)}, the sensor library left it out: asked again");
            // The library then asks every disk it does not have, also one in a USB case: not while one of them sleeps.
            if (missing.Count > 0 && WindowsDisks.All().Except(found).All(WindowsDisks.Awake)) WindowsDisks.LookAgain();
        }
        catch (Exception e) { log("no other look for disks: " + e.Message); }
    }

    private void ReadDisk(StorageDevice disk, string id, DiskState state, int failures, long now)
    {
        int number = disk.Storage.DriveNumber;
        // Asking a sleeping hard disk for its temperature would wake it. An SSD has nothing to spin up.
        if (!disk.Storage.IsSSD && !disk.Storage.IsNVMe && !WindowsDisks.Awake(number))
        {
            (state.Values, state.Next) = ([.. state.Values.Where(v => v.Kind == "life")], now + DiskInterval);
            return;
        }
        bool answered = Update(disk, id, failures, now);
        List<SensorValue> read = answered ? [.. Values(disk, "disk", number).Where(v => v.Kind != "life" || disk.Storage.IsNVMe || DriveRecord.Knows(v.Value, Lines(state.Record)))] : [];
        if (answered)
        {
            DriveHealth before = state.Health.Settled;
            DriveHealth reading = Health(state.Record);
            state.Health.Add(reading);
            // An unknown one is no new reading of the record, or no record at all.
            if (reading != DriveHealth.Unknown && !disk.Storage.IsNVMe && !disk.Storage.IsSSD && state.Sectors.Add(DriveRecord.Sectors(Lines(state.Record))))
                log($"{SensorMessage.Clean(disk.Name)}: more bad sectors{Counted(state.Record)}");
            if (state.Health.Settled != before) log($"{SensorMessage.Clean(disk.Name)}: health {state.Health.Settled}{Counted(state.Record)}");
        }
        if (read.Any(v => v is { Kind: "temperature", Value: > 0, Name: "Composite Temperature" or "Temperature" }))
        {
            if (state is { Misses: > 0, Ever: true }) log($"{SensorMessage.Clean(disk.Name)}: temperature is back after {state.Misses} tries");
            (state.Values, state.Next, state.Good, state.Misses, state.Ever) = (read, now + DiskInterval, now, 0, true);
            return;
        }
        // One failed answer is common when several programs ask at once: keep the last value for a while and ask again soon.
        if (++state.Misses == 1 && state.Ever) log($"{SensorMessage.Clean(disk.Name)}: no temperature, asked again in 5 s");
        state.Next = now + (state.Ever && state.Misses < 24 ? DiskRetry : DiskInterval);
        if (!state.Ever || now - state.Good > DiskMemory) state.Values = read;
    }

    private static RecordLine[] Lines(Record record) =>
        [.. (record.Disk.Storage.Smart?.SmartAttributes.ToArray() ?? []).Select(a => new RecordLine(a.Info.ID, a.Attribute.CurrentValue, record.Thresholds.GetValueOrDefault(a.Info.ID), a.Attribute.RawValueUInt))];

    /// <summary>The numbers behind the health of a hard disk, for the log.</summary>
    private static string Counted(Record record)
    {
        if (record.Disk.Storage.IsNVMe || record.Disk.Storage.IsSSD) return "";
        IReadOnlyDictionary<byte, uint> sectors = DriveRecord.Sectors(Lines(record));
        string Of(byte id) => sectors.TryGetValue(id, out uint count) ? count.ToString() : "not counted";
        return $" (sectors reallocated: {Of(DriveRecord.Reallocated)}, pending: {Of(DriveRecord.Pending)}, uncorrectable: {Of(DriveRecord.Uncorrectable)})";
    }

    private static Record Open(StorageDevice disk)
    {
        var thresholds = new Dictionary<byte, byte>();
        DiskInfoToolkit.SmartAttribute[] lines = disk.Storage.Smart?.SmartAttributes.ToArray() ?? [];
        if (!disk.Storage.IsNVMe) foreach (DiskInfoToolkit.SmartAttribute a in lines) thresholds[a.Info.ID] = a.Attribute.Threshold;
        // These lines are the only ones with thresholds; the first reading after them is the first that is judged.
        return new Record(disk, thresholds) { Last = lines.FirstOrDefault() };
    }

    /// <summary>The library reads the record of the disk together with its temperature. Unknown when it is still the one of the last time.</summary>
    private static DriveHealth Health(Record record)
    {
        DiskInfoToolkit.Storage s = record.Disk.Storage;
        DiskInfoToolkit.SmartAttribute[] lines = s.Smart?.SmartAttributes.ToArray() ?? [];
        // Each reading makes new lines; after a failed one the old ones stand there.
        if (lines.Length == 0 || ReferenceEquals(lines[0], record.Last)) return DriveHealth.Unknown;
        record.Last = lines[0];
        if (!s.IsNVMe) DriveRecord.Trust(record.Thresholds, lines.Select(a => (a.Info.ID, a.Attribute.Threshold)));
        // Two old kinds of SSD write their record in another way.
        if (s.SmartKey is SmartKey.Indilinx or SmartKey.JMicron60x) return DriveHealth.Unknown;
        if (!s.IsNVMe) return DriveRecord.Judge(Lines(record), s.IsSSD);
        return s.Smart!.DiskStatus switch { DiskStatus.Good => DriveHealth.Good, DiskStatus.Caution => DriveHealth.Caution, DiskStatus.Bad => DriveHealth.Bad, _ => DriveHealth.Unknown };
    }

    private Computer Open()
    {
        log($"PC Panel sensor service {Version}, PawnIO {PawnIo.Version?.ToString(3) ?? "is not installed: no processor and board values"}");
        var c = new Computer();
        c.Open();
        foreach ((string name, Action start) in ((string, Action)[])[("processor", () => c.IsCpuEnabled = true), ("board", () => c.IsMotherboardEnabled = true), ("disks", () => c.IsStorageEnabled = true)])
        {
            try { start(); }
            catch (Exception e) { log($"{name} not readable: {e}"); }
        }
        return c;
    }

    private bool Update(IHardware h, string id, int failures, long now)
    {
        try
        {
            h.Update();
            foreach (IHardware sub in h.SubHardware) sub.Update();
            KeepNoHistory(h);
            parts[id] = (0, 0);
            return true;
        }
        catch (Exception e)
        {
            // Five times in a row: leave it alone for ten minutes.
            bool rest = failures + 1 >= 5;
            if (rest) log($"{h.Name} not readable, next try in 10 minutes: {e}");
            parts[id] = (rest ? 0 : failures + 1, rest ? now + Pause : 0);
            return false;
        }
    }

    /// <summary>
    /// The library keeps every value of the last 24 hours for each sensor, tens of megabytes after a day. Nobody reads
    /// them here. Done after each update, because hardware can add sensors later.
    /// </summary>
    private static void KeepNoHistory(IHardware h)
    {
        foreach (ISensor s in h.Sensors) if (s.ValuesTimeWindow != TimeSpan.Zero) s.ValuesTimeWindow = TimeSpan.Zero;
        foreach (IHardware sub in h.SubHardware) KeepNoHistory(sub);
    }

    private static IEnumerable<SensorValue> Values(IHardware h, string part, int? disk)
    {
        foreach (ISensor s in h.Sensors)
        {
            string? kind = s.SensorType switch { SensorType.Temperature => "temperature", SensorType.Fan => "fan", SensorType.Voltage when part == "board" => "voltage", SensorType.Power when part == "cpu" && s.Name is ServicePicker.PowerIntel or ServicePicker.PowerAmd => "power", SensorType.Level when part == "disk" && s.Name == "Life" => "life", _ => null };
            if (kind is not null && s.Value is float v && float.IsFinite(v)) yield return new SensorValue(s.Identifier.ToString(), part, kind, s.Name, Math.Round(v, 3), SensorMessage.Clean(h.Name), disk);
        }
        foreach (IHardware sub in h.SubHardware) foreach (SensorValue v in Values(sub, part, disk)) yield return v;
    }

    public void Dispose()
    {
        try { computer?.Close(); } catch (Exception e) { log("not closed: " + e.Message); }
    }
}
