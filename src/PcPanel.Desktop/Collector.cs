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
    private readonly MachineReader machine;
    private readonly SourceChooser sources = new();
    private readonly EnergyDay energy;
    private readonly ProgramRanking ranking = new(Environment.ProcessorCount);
    private readonly History cpu = new(), gpu = new(), chipPower = new(), coresPower = new(), gpuPower = new(), restPower = new();
    // Kept while AIDA64 is closed, so the panel does not change its shape then.
    private readonly Dictionary<string, (string Disk, string Identity)> diskOf = [];
    private readonly HashSet<string> seen = [];
    /// <summary>When each part of the power was there last: another card can have other parts.</summary>
    private readonly Dictionary<string, TimeSpan> seenAt = [];
    private string gpuSecondName = "SoC";
    private string? secondSensorDisk;
    private bool everLive;
    private string shownGpu = "";
    private TimeSpan last, programsAt = TimeSpan.MinValue;
    private (IReadOnlyList<ProgramUse> Cpu, IReadOnlyList<ProgramUse> Memory) programs = ([], []);

    /// <param name="energy">What was counted today before the panel started.</param>
    public Collector(EnergyDay? energy = null, Action<string>? log = null)
    {
        this.energy = energy ?? new EnergyDay();
        machine = new MachineReader(log ?? (_ => { }));
    }

    public EnergyDay Energy => energy;
    public TimeSpan Elapsed => clock.Elapsed;
    /// <summary>Names of the disks with a temperature, for the settings.</summary>
    public IReadOnlyCollection<string> DiskNames => sample?.Disks ?? [.. SensorPicker.Disks(aida.Values).Keys];
    public IReadOnlyList<(string Id, string Label)> TemperatureSensors => sample is null ? SensorPicker.Temperatures(aida.Values) : [("TCPUPKG", "CPU Package"), ("TMOBO", "Motherboard")];
    /// <summary>Names of the cards; without a graphics driver that answers, the numbers of AIDA64.</summary>
    public IReadOnlyList<string> GraphicsCards => sample is null ? [.. machine.Cards.Select(c => c.Name)] : ["Example Graphics"];
    public IReadOnlyList<int> AidaCards => sample is null ? SensorPicker.Gpus(aida.Values) : [];
    public string? FoundCard => sample is null ? shownCard : "Example Graphics";
    private string? shownCard;
    /// <summary>What the automatic choice found, for the settings.</summary>
    public string? FoundCpuSensor => sample is null ? (SensorPicker.CpuTemperature(aida.Values, "") is string id ? aida.Values[id].Label : null) : "CPU Package";
    public string? FoundDisk(string letter) => sources.SourceOf("disk " + letter) == "Windows" ? "Windows" : diskOf.TryGetValue(letter, out var known) ? known.Disk : null;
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

        FeedState feed = aida.Refresh(now, settings.UseAida);
        everLive |= feed == FeedState.Live;
        IReadOnlyDictionary<string, Sensor> all = aida.Values;
        machine.Refresh(now, settings.GraphicsCard);
        MachineReader.Processor? own = machine.LatestProcessor(now);
        MachineReader.Graphics? card = machine.LatestGraphics(now);
        shownCard = card?.Name ?? shownCard;

        bool cardsKnown = machine.Cards.Count > 0;
        // 0: no card, or not surely the shown one. Never show another card in its place.
        int gpuNumber = SensorPicker.SameGpu(all, machine.Cards.Count, settings.GpuNumber) ?? 0;
        string shown = card?.Name ?? (cardsKnown || gpuNumber == 0 ? shownGpu : "GPU " + gpuNumber);
        if (shown != shownGpu) { if (shownGpu.Length > 0) { gpu.Clear(); gpuPower.Clear(); foreach (string part in (string[])["pwcores", "pwgpu", "pwrest", "gpupw"]) seenAt.Remove(part); } shownGpu = shown; }
        double? Choose(string value, double? first, string? id) => sources.Pick(value, now, ("PC", first), ("AIDA64", aida.Number(id)));

        double? load = system.CpuLoad(), gpuLoad = Choose("gpu load", card?.Load, SensorPicker.GpuUse(all, gpuNumber));
        (string Id, string Name)? aidaSecond = SensorPicker.GpuSecond(all, gpuNumber);
        double? second = Choose("gpu second", card?.Second, aidaSecond?.Id);
        if (second is not null) gpuSecondName = sources.SourceOf("gpu second") == "PC" ? card!.SecondName : aidaSecond!.Value.Name;
        secondSensorDisk = SensorPicker.DiskOfSecond(all, SensorPicker.SecondDriveTemperature(all)) ?? secondSensorDisk;
        // The value AIDA64 calls GPU power is the whole chip when the graphics sits inside the processor.
        double? graphicsPower = Choose("gpu power", card?.Power ?? (card?.Kind == GpuKind.Integrated ? own?.Inside : null), card?.Kind == GpuKind.Separate ? SensorPicker.GpuPower(all, gpuNumber) : null);
        double? chip = Choose("chip power", own?.Chip, "PCPUPKG");
        bool counted = sources.SourceOf("chip power") == "PC";
        // Watts of different moments do not add up.
        double? together = !counted || MachineReader.Together(own, card) ? graphicsPower : null;
        PowerParts power = PowerParts.From(chip, counted ? own?.Cores : null, together, card?.Kind ?? GpuKind.Unknown, seenAt.ContainsKey("pwgpu"));
        energy.Add(DateOnly.FromDateTime(DateTime.Now), power.Total, counted && own is not null ? own.At : now);
        cpu.Add(load, seconds);
        gpu.Add(gpuLoad, seconds);
        chipPower.Add(power.Chip, seconds);
        coresPower.Add(power.Cores, seconds);
        gpuPower.Add(power.Gpu, seconds);
        restPower.Add(power.Rest, seconds);
        (long used, long total, double commit) = SystemInfo.Memory();

        bool wantPrograms = (settings.Shows("cpu") && settings.Shows("cpuapps")) || (settings.Shows("mem") && settings.Shows("memapps"));
        if (wantPrograms && (programsAt == TimeSpan.MinValue || now - programsAt >= TimeSpan.FromSeconds(3)))
        {
            programsAt = now;
            programs = ranking.Update(system.Processes(), now, 10);
        }

        bool relied = settings is { UseAida: true, KnownAida: true };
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
            Sensors = relied ? feed : FeedState.Live,
            CpuLoad = load,
            CpuTemperature = aida.Number(SensorPicker.CpuTemperature(all, settings.CpuSensor)),
            CpuClock = Choose("cpu clock", own?.Clock, "SCPUCLK"),
            CpuPower = chip,
            CpuFan = aida.Number(SensorPicker.CpuFan(all)),
            GpuLoad = gpuLoad,
            GpuTemperature = Choose("gpu temperature", card?.Temperature, SensorPicker.GpuTemperature(all, gpuNumber)),
            GpuClock = Choose("gpu clock", card?.Clock, SensorPicker.GpuClock(all, gpuNumber)),
            GpuSecondTemperature = second,
            GpuPower = graphicsPower,
            Power = power,
            EnergyToday = energy.WattHours / 1000,
            EnergySeconds = energy.Seconds,
            ChipPowerHistory = chipPower,
            CoresPowerHistory = coresPower,
            GpuPowerHistory = gpuPower,
            RestPowerHistory = restPower,
            GpuSecondName = gpuSecondName,
            SecondSensorDisk = secondSensorDisk,
            MemoryUsed = used,
            MemoryTotal = total,
            VideoUsed = (long?)sources.Pick("video", now, ("PC", card?.Used), ("AIDA64", Video(SensorPicker.VideoUsed(all, gpuNumber)))),
            VideoTotal = card?.Total ?? SystemInfo.VideoTotal,
            CpuHistory = cpu,
            GpuHistory = gpu,
            TopCpu = programs.Cpu,
            TopMemory = programs.Memory,
            Adapters = nics,
            Drives = [.. drives.Volumes.Select(v => new DriveInfoLine(v.Letter, v.Label, settings.DriveKinds.GetValueOrDefault(v.Letter) is var k && k != DriveKind.Auto ? k : v.Kind,
                100.0 * (v.Total - v.Free) / v.Total, v.Free, DiskHeat(v), sources.SourceOf("disk " + v.Letter) == "Windows" || DiskFor(v) is { Length: > 0 }, busy.GetValueOrDefault(v.Letter)))],
            Details = new Dictionary<string, string?>
            {
                ["cpuboard"] = Temp("TCPU"), ["mult"] = Unit("SCPUMUL", "x", "0.0"), ["fsb"] = Unit("SCPUFSB", " MHz"), ["vcore"] = Unit("VCPU", " V", "0.000"), ["vid"] = Unit("VCPUVID", " V", "0.000"),
                ["gpudyn"] = (card?.Shared ?? Video(SensorPicker.VideoShared(all, gpuNumber))) is long d ? Format.Gigabytes(d) + " GB" : null,
                ["free"] = Format.Gigabytes(total - used) + " GB", ["virt"] = Format.Percent(commit), ["mclk"] = Unit("SMEMCLK", " MHz"), ["mspd"] = aida["SMEMSPEED"], ["ratio"] = aida["SDRAMFSB"], ["tim"] = aida["SMEMTIM"],
                ["link"] = nics.FirstOrDefault(n => n.Id == "eth")?.LinkSpeed is long s && s > 0 ? (s / 1_000_000) + " Mbps" : null, ["extip"] = aida["SEXTIPADDR"],
                ["d2"] = Temp(SensorPicker.SecondDriveTemperature(all)), ["board"] = Temp("TMOBO"), ["aux"] = Temp("TAUX"),
            },
        };
        // What this PC never had is left out; what it had once shows a dash while it is missing. While AIDA64
        // is only closed, its values keep their place.
        (string Id, bool Has)[] parts = [("pwchip", power.Chip is not null), ("pwcores", power.Cores is not null), ("pwgpu", power.Gpu is not null), ("pwrest", power.Rest is not null), ("gpupw", graphicsPower is not null)];
        foreach ((string id, bool has) in parts) if (has) seenAt[id] = now; else if (seenAt.TryGetValue(id, out TimeSpan at) && now - at > SourceChooser.Hold) seenAt.Remove(id);
        (string Id, bool Has)[] facts = [("power", power.Total is not null), ("cputemp", shot.CpuTemperature is not null), ("gputemp", shot.GpuTemperature is not null), ("cpuclock", shot.CpuClock is not null), ("cpupower", shot.CpuPower is not null), ("cpufan", shot.CpuFan is not null), ("gpuclock", shot.GpuClock is not null), ("gpusoc", shot.GpuSecondTemperature is not null), ("vram", shot.VideoUsed is not null), .. shot.Details.Select(d => (d.Key, d.Value is not null))];
        foreach ((string id, bool has) in facts) if (has) seen.Add(id);
        return shot with { Absent = new HashSet<string>([.. parts.Where(p => !seenAt.ContainsKey(p.Id)).Select(p => p.Id), .. facts.Where(f => !seen.Contains(f.Id) && (f.Id == "power" || !relied || everLive)).Select(f => f.Id)]) };

        double? DiskHeat(Drives.Volume v)
        {
            double? other = AidaFeed.Parse(DiskFor(v) is { Length: > 0 } disk ? disks.GetValueOrDefault(disk) : null);
            // An own choice names a disk of AIDA64, or none.
            return settings.DriveSensors.ContainsKey(v.Letter) ? sources.Pick("disk " + v.Letter, now, ("AIDA64", other)) : sources.Pick("disk " + v.Letter, now, ("Windows", v.Temperature), ("AIDA64", other));
        }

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
        machine.Dispose();
        adapters.Dispose();
        counters.Dispose();
    }
}
