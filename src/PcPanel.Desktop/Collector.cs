using System.Diagnostics;
using System.Globalization;
using PcPanel.Core;

namespace PcPanel.Desktop;

/// <summary>Reads all sources once per refresh and puts the values together.</summary>
public sealed class Collector : IDisposable
{
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly AidaFeed aida = new();
    private readonly SystemInfo system = new();
    private readonly Adapters adapters = new();
    private readonly Drives drives = new();
    private readonly DiskCounters counters = new();
    private readonly ProgramRanking ranking = new(Environment.ProcessorCount);
    private readonly History cpu = new(), gpu = new();
    // Kept while AIDA64 is closed, so the panel does not change its shape then.
    private readonly Dictionary<string, (string Disk, string Identity)> diskOf = [];
    private readonly HashSet<string> seen = [];
    private string gpuSecondName = "SoC";
    private string? secondSensorDisk;
    private bool everLive;
    private int shownGpu;
    private TimeSpan last, programsAt = TimeSpan.MinValue;
    private (IReadOnlyList<ProgramUse> Cpu, IReadOnlyList<ProgramUse> Memory) programs = ([], []);

    public TimeSpan Elapsed => clock.Elapsed;
    /// <summary>Names of the disks with a temperature, for the settings.</summary>
    public IReadOnlyCollection<string> DiskNames => sample?.Disks ?? [.. SensorPicker.Disks(aida.Values).Keys];
    public IReadOnlyList<(string Id, string Label)> TemperatureSensors => sample is null ? SensorPicker.Temperatures(aida.Values) : [("TCPUPKG", "CPU Package"), ("TMOBO", "Motherboard")];
    public IReadOnlyList<int> GraphicsCards => sample is null ? SensorPicker.Gpus(aida.Values) : [1, 2];
    /// <summary>What the automatic choice found, for the settings.</summary>
    public string? FoundCpuSensor => sample is null ? (SensorPicker.CpuTemperature(aida.Values, "") is string id ? aida.Values[id].Label : null) : "CPU Package";
    public string? FoundDisk(string letter) => diskOf.TryGetValue(letter, out var known) ? known.Disk : null;
    public FeedState Feed => sample is null ? aida.State : FeedState.Live;
    public IReadOnlyList<Drives.Volume> Volumes => sample?.Volumes ?? drives.Volumes;

    public IReadOnlyList<string> AdapterChoices => sample?.Adapters ?? adapters.Choices;

    private (IReadOnlyList<Drives.Volume> Volumes, string[] Disks, string[] Adapters)? sample;

    /// <summary>Fixed drives and adapters for pictures of the settings window.</summary>
    public void UseSample(IReadOnlyList<Drives.Volume> volumes, string[] disks, string[] adapterNames) => sample = (volumes, disks, adapterNames);

    public Snapshot Read(Settings settings)
    {
        TimeSpan now = clock.Elapsed;
        int seconds = last == default ? 1 : Math.Max(1, (int)Math.Round((now - last).TotalSeconds));
        last = now;

        FeedState feed = aida.Refresh(now);
        everLive |= feed == FeedState.Live;
        IReadOnlyDictionary<string, Sensor> all = aida.Values;
        // 0: no card, or the chosen one is missing. Never show another card in its place.
        int gpuNumber = SensorPicker.Gpu(all, settings.GpuNumber) ?? 0;
        if (gpuNumber > 0 && gpuNumber != shownGpu) { if (shownGpu > 0) gpu.Clear(); shownGpu = gpuNumber; }
        (string Id, string Name)? second = SensorPicker.GpuSecond(all, gpuNumber);
        if (second is not null) gpuSecondName = second.Value.Name;
        secondSensorDisk = SensorPicker.DiskOfSecond(all, SensorPicker.SecondDriveTemperature(all)) ?? secondSensorDisk;
        double? load = system.CpuLoad(), gpuLoad = aida.Number(SensorPicker.GpuUse(all, gpuNumber));
        cpu.Add(load, seconds);
        gpu.Add(gpuLoad, seconds);
        (long used, long total, double commit) = SystemInfo.Memory();

        bool wantPrograms = (settings.Shows("cpu") && settings.Shows("cpuapps")) || (settings.Shows("mem") && settings.Shows("memapps"));
        if (wantPrograms && (programsAt == TimeSpan.MinValue || now - programsAt >= TimeSpan.FromSeconds(3)))
        {
            programsAt = now;
            programs = ranking.Update(system.Processes(), now, 10);
        }

        drives.Refresh(now);
        IReadOnlyList<AdapterInfo> nics = adapters.Read(now, seconds, settings);
        const long MB = 1L << 20;
        long? Video(string? id) => aida.Number(id) is double mb ? (long)(mb * MB) : null;
        string? Unit(string? id, string unit, string format = "0") => aida.Number(id) is double v ? v.ToString(format, CultureInfo.CurrentCulture) + unit : null;
        string? Temp(string? id) => aida.Number(id) is double c ? Format.Temperature(c, settings.Fahrenheit) : null;

        IReadOnlyDictionary<string, string> disks = SensorPicker.Disks(all);
        IReadOnlyDictionary<string, History> busy = counters.Read(settings.Shows("disk") && settings.Shows("diskactive") ? drives.Volumes.Where(v => v.Kind != DriveKind.Cloud).Select(v => v.Letter) : [], seconds);
        var shot = new Snapshot
        {
            Now = DateTime.Now,
            Uptime = TimeSpan.FromMilliseconds(Environment.TickCount64),
            Sensors = feed,
            CpuLoad = load,
            CpuTemperature = aida.Number(SensorPicker.CpuTemperature(all, settings.CpuSensor)),
            CpuClock = aida.Number("SCPUCLK"),
            CpuPower = aida.Number("PCPUPKG"),
            CpuFan = aida.Number(SensorPicker.CpuFan(all)),
            GpuLoad = gpuLoad,
            GpuTemperature = aida.Number(SensorPicker.GpuTemperature(all, gpuNumber)),
            GpuClock = aida.Number(SensorPicker.GpuClock(all, gpuNumber)),
            GpuSecondTemperature = aida.Number(second?.Id),
            GpuSecondName = gpuSecondName,
            SecondSensorDisk = secondSensorDisk,
            MemoryUsed = used,
            MemoryTotal = total,
            VideoUsed = Video(SensorPicker.VideoUsed(all, gpuNumber)),
            VideoTotal = SystemInfo.VideoTotal,
            CpuHistory = cpu,
            GpuHistory = gpu,
            TopCpu = programs.Cpu,
            TopMemory = programs.Memory,
            Adapters = nics,
            Drives = [.. drives.Volumes.Select(v => new DriveInfoLine(v.Letter, v.Label, settings.DriveKinds.GetValueOrDefault(v.Letter) is var k && k != DriveKind.Auto ? k : v.Kind,
                100.0 * (v.Total - v.Free) / v.Total, v.Free, AidaFeed.Parse(DiskFor(v) is { Length: > 0 } disk ? disks.GetValueOrDefault(disk) : null), DiskFor(v) is { Length: > 0 }, busy.GetValueOrDefault(v.Letter)))],
            Details = new Dictionary<string, string?>
            {
                ["cpuboard"] = Temp("TCPU"), ["mult"] = Unit("SCPUMUL", "x", "0.0"), ["fsb"] = Unit("SCPUFSB", " MHz"), ["vcore"] = Unit("VCPU", " V", "0.000"), ["vid"] = Unit("VCPUVID", " V", "0.000"),
                ["gpupw"] = Unit(SensorPicker.GpuPower(all, gpuNumber), " W", "0.0"), ["gpudyn"] = Video(SensorPicker.VideoShared(all, gpuNumber)) is long d ? Format.Gigabytes(d) + " GB" : null,
                ["free"] = Format.Gigabytes(total - used) + " GB", ["virt"] = Format.Percent(commit), ["mclk"] = Unit("SMEMCLK", " MHz"), ["mspd"] = aida["SMEMSPEED"], ["ratio"] = aida["SDRAMFSB"], ["tim"] = aida["SMEMTIM"],
                ["link"] = nics.FirstOrDefault(n => n.Id == "eth")?.LinkSpeed is long s && s > 0 ? (s / 1_000_000) + " Mbps" : null, ["extip"] = aida["SEXTIPADDR"],
                ["d2"] = Temp(SensorPicker.SecondDriveTemperature(all)), ["board"] = Temp("TMOBO"), ["aux"] = Temp("TAUX"),
            },
        };
        // What this PC never had is left out; what it had once shows a dash while it is missing.
        (string Id, bool Has)[] facts = [("cpuclock", shot.CpuClock is not null), ("cpupower", shot.CpuPower is not null), ("cpufan", shot.CpuFan is not null), ("gpuclock", shot.GpuClock is not null), ("gpusoc", shot.GpuSecondTemperature is not null), ("vram", shot.VideoUsed is not null), .. shot.Details.Select(d => (d.Key, d.Value is not null))];
        foreach ((string id, bool has) in facts) if (has) seen.Add(id);
        return everLive ? shot with { Absent = facts.Where(f => !seen.Contains(f.Id)).Select(f => f.Id).ToHashSet() } : shot;

        string? DiskFor(Drives.Volume v)
        {
            if (settings.DriveSensors.TryGetValue(v.Letter, out string? own)) return own;
            if (v.Kind == DriveKind.Cloud) return null;
            // The last match is kept only while AIDA64 is away, and only for the same disk.
            string identity = v.Model + v.Label + v.Total;
            if (feed == FeedState.Live)
            {
                if (SensorPicker.MatchDisk(disks, v.Model) is string match) diskOf[v.Letter] = (match, identity); else diskOf.Remove(v.Letter);
            }
            return diskOf.TryGetValue(v.Letter, out var known) && known.Identity == identity ? known.Disk : null;
        }
    }

    public void Dispose()
    {
        adapters.Dispose();
        counters.Dispose();
    }
}
