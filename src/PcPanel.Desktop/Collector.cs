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
    private readonly BatteryReader battery;
    private readonly ServiceFeed service;
    private readonly SourceChooser sources = new();
    private readonly EnergyDay energy;
    private readonly ProgramRanking ranking = new(Environment.ProcessorCount);
    private readonly PcFacts facts = new();
    private readonly Hour cpuHour = new(), gpuHour = new();
    private readonly Peak cpuPeak = new();
    private Peak gpuPeak = new();
    private (string Card, string? Date) driver = ("", null);
    private readonly OwnUse ownUse = new(Environment.ProcessorCount, Environment.ProcessId);
    private readonly History cpu = new(), gpu = new(), chipPower = new(), coresPower = new(), gpuPower = new(), restPower = new();
    // Kept while AIDA64 is closed, so the panel does not change its shape then.
    private readonly Dictionary<string, (string Disk, string Identity)> diskOf = [];
    private readonly HashSet<string> known = [];
    private readonly Dictionary<string, int> warnsAt = [];
    /// <summary>What another graphics card may not have.</summary>
    private static readonly string[] OfCard = ["gputemp", "gpumax", "gpuclock", "gpusoc", "gpufan", "vram", "gpu2", "gpuvideo", "gpumclk", "gpuvolt", "gpudyn"];
    /// <summary>When each part of the power was there last: another card can have other parts.</summary>
    private readonly Dictionary<string, TimeSpan> seenAt = [];
    private string gpuSecondName = "SoC";
    private string? secondSensorDisk;
    private bool everLive;
    private Dictionary<string, string?> details = [];
    private string shownGpu = "";
    private bool followed;
    private TimeSpan last, programsAt = TimeSpan.MinValue;
    private (IReadOnlyList<ProgramUse> Cpu, IReadOnlyList<ProgramUse> Memory) programs = ([], []);

    /// <param name="energy">What was counted today before the panel started.</param>
    public Collector(EnergyDay? energy = null, Action<string>? log = null)
    {
        this.energy = energy ?? new EnergyDay();
        machine = new MachineReader(log ?? (_ => { }));
        battery = new BatteryReader(log ?? (_ => { }));
        // The first choice of each value is no news; a later change explains a number that jumps.
        sources.Changed = (value, before, after) => { if (before is not null) log?.Invoke($"{value}: from {before} to {after}"); };
        service = new ServiceFeed(() => clock.Elapsed, log ?? (_ => { }));
    }

    public EnergyDay Energy => energy;
    public PcFacts Facts => facts;
    /// <summary>Where a value comes from now, for the diagnostics.</summary>
    public string SourceOf(string value) => sources.SourceOf(value) switch { "Service" => "sensor service", "PC" or "Windows" => "Windows and drivers", null => "", string other => other };
    public IReadOnlyList<SensorValue> AllMeasured => Measured;
    public TimeSpan Elapsed => clock.Elapsed;
    /// <summary>The settings show the values a card can have: then all of them are read.</summary>
    public bool Choosing { get; set; }
    /// <summary>Names of the disks with a temperature, for the settings.</summary>
    public IReadOnlyCollection<string> DiskNames => sample?.Disks ?? [.. ServicePicker.DiskNames(Measured).Union(SensorPicker.Disks(aida.Values).Keys, StringComparer.OrdinalIgnoreCase)];
    /// <summary>All sensors for the processor temperature: those of the service first, AIDA64 with its name.</summary>
    public IReadOnlyList<(string Id, string Label)> TemperatureSensors => sample is not null ? [("/cpu", "Core (Tctl/Tdie)"), ("/board", "Temperature #1")]
        : [.. ServicePicker.CpuChoices(Measured).Select(s => (s.Id, s.Name)), .. SensorPicker.Temperatures(aida.Values).Select(t => (t.Id, "AIDA64: " + t.Label))];
    public IReadOnlyList<(string Id, string Label)> FanSensors => sample is not null ? [("/fan/1", "Fan #1"), ("/fan/2", "Fan #2"), ("/fan/3", "Fan #3")] : [.. ServicePicker.Fans(Measured).Select(s => (s.Id, s.Name))];
    /// <summary>What the automatic choice found, for the settings.</summary>
    public string? FoundCpuSensor => sample is not null ? "Core (Tctl/Tdie)" : ServicePicker.Cpu(Measured, "")?.Name ?? (SensorPicker.CpuTemperature(aida.Values, "") is string id ? "AIDA64: " + aida.Values[id].Label : null);
    public string? FoundFan => sample is not null ? "Fan #2" : ServicePicker.Fan(Measured, "", foundFan)?.Name;
    /// <summary>The same as ids, for <see cref="ValueOf"/>. Without one of the service, the one of AIDA64, as on the panel.</summary>
    public string? FoundCpuId => sample is not null ? "/cpu" : ServicePicker.Cpu(Measured, "")?.Id ?? SensorPicker.CpuTemperature(aida.Values, "");
    public string? FoundFanId => sample is not null ? "/fan/2" : ServicePicker.Fan(Measured, "", foundFan)?.Id ?? SensorPicker.CpuFan(aida.Values);
    /// <summary>What one sensor reads now, by an id of the service or of AIDA64.</summary>
    public double? ValueOf(string? id) => id is null ? null : sample is not null ? SampleSensors.GetValueOrDefault(id) : id.StartsWith('/') ? ServicePicker.Reading(Measured, id) : aida.Number(id);
    private static readonly Dictionary<string, double?> SampleSensors = new() { ["/cpu"] = 58, ["/board"] = 41, ["/fan/1"] = 0, ["/fan/2"] = 842, ["/fan/3"] = 1130 };
    private string? foundFan;
    private IReadOnlyList<SensorValue> Measured => service.Latest?.Sensors ?? [];

    /// <summary>The sensor service of this PC, for the settings.</summary>
    public (bool Installed, bool Live, string? Driver) Service => sample is not null ? SampleService : (service.Installed, service.Latest is not null, service.Latest?.Driver);

    /// <summary>Names of the cards; without a graphics driver that answers, the numbers of AIDA64.</summary>
    public IReadOnlyList<string> GraphicsCards => sample is null ? [.. machine.Cards.Select(c => c.Name)] : ["Example Graphics"];
    /// <summary>For the diagnostics: the cards Windows names, and whether each sits inside the processor.</summary>
    public IReadOnlyList<MachineReader.Card> WindowsCards => sample is null ? machine.WindowsCards : [new("Example Graphics", GpuKind.Separate)];
    /// <summary>The graphics inside the processor of a laptop that also has a separate card; null on every other PC.</summary>
    public string? CardInside => sample is not null ? SampleInside : SystemInfo.Battery().Has && machine.Cards.Any(c => c.Kind == GpuKind.Separate) ? machine.Cards.FirstOrDefault(c => c.Kind == GpuKind.Integrated)?.Name : null;
    public string? SampleInside { get; set; }
    /// <summary>For the diagnostics: whether the shown card follows the work, and the load of the separate one.</summary>
    public (bool Follows, double? Load) AtWork => (machine.Follows, machine.SeparateLoad);
    public IReadOnlyList<int> AidaCards => sample is null ? SensorPicker.Gpus(aida.Values) : [];
    public string? FoundCard => sample is null ? shownCard : "Example Graphics";
    private string? shownCard;
    public string? FoundDisk(string letter) => sources.SourceOf("disk " + letter) switch { "Windows" => "Windows", "Service" => drives.Volumes.FirstOrDefault(v => v.Letter == letter)?.Model is { Length: > 0 } model ? model : "PC Panel", _ => null } is string found ? found : diskOf.TryGetValue(letter, out var known) ? known.Disk : null;
    public FeedState Feed => sample is null ? aida.State : FeedState.Live;
    public IReadOnlyList<Drives.Volume> Volumes => sample?.Volumes ?? drives.Volumes;

    public IReadOnlyList<string> AdapterChoices => sample?.Adapters ?? adapters.Choices;

    private (IReadOnlyList<Drives.Volume> Volumes, string[] Disks, string[] Adapters)? sample;

    /// <summary>Fixed drives and adapters for pictures of the settings window.</summary>
    public bool IsSample => sample is not null;
    public (bool Installed, bool Live, string? Driver) SampleService { get; set; } = (true, true, "2.2.0");
    public void UseSample(IReadOnlyList<Drives.Volume> volumes, string[] disks, string[] adapterNames) => sample = (volumes, disks, adapterNames);

    /// <param name="seen">
    /// False while nobody can see the panel. Then the program lists and Details wait; every value with a graph, the energy of
    /// the day and everything that can warn is still read, so nothing is missing later.
    /// </param>
    public Snapshot Read(Settings settings, bool seen = true)
    {
        TimeSpan now = clock.Elapsed;
        int seconds = last == default ? 1 : Math.Max(1, (int)Math.Round((now - last).TotalSeconds));
        last = now;

        FeedState feed = aida.Refresh(now, settings.UseAida);
        SensorMessage? message = service.Latest;
        IReadOnlyList<SensorValue> measured = message?.Sensors ?? [];
        everLive |= feed == FeedState.Live || message is not null;
        double? Pick(string value, TimeSpan at, params (string Source, double? Value)[] all) =>
            sources.Pick(value, at, [.. all.Where(c => c.Source switch { "AIDA64" => feed != FeedState.Missing, "Service" => message is not null, _ => true })]);
        IReadOnlyDictionary<string, Sensor> all = aida.Values;
        bool detailed = seen && settings.DetailsOpen && settings.Shows("more");
        // Values that only stand in Details, unless one is on a card or the settings show what there is to choose.
        bool more = detailed || Choosing || (seen && CardValues.NeedsMore(settings));
        (bool laptop, bool onBattery) = SystemInfo.Battery();
        machine.Refresh(now, settings.GraphicsCard, more, laptop, onBattery, settings.OnBattery);
        MachineReader.Processor? own = machine.LatestProcessor(now);
        MachineReader.Graphics? card = machine.LatestGraphics(now);
        shownCard = card?.Name ?? shownCard;

        bool cardsKnown = machine.Cards.Count > 0;
        // 0: no card, or not surely the shown one. Never show another card in its place.
        int gpuNumber = SensorPicker.SameGpu(all, machine.Cards.Count, settings.GpuNumber) ?? 0;
        string shown = card?.Name ?? (cardsKnown || gpuNumber == 0 ? shownGpu : "GPU " + gpuNumber);
        // The panel itself went from one card to the other: the last hour and the heat of a game stay to be seen.
        bool follows = machine.Follows, kept = follows && followed;
        // Another way to choose: a highest temperature of before could be that of the other card.
        if (follows != followed) { gpuHour.Clear(); gpuPeak = new(); }
        followed = follows;
        if (shown != shownGpu) { if (shownGpu.Length > 0) { gpu.Clear(); gpuPower.Clear(); if (!kept) { gpuHour.Clear(); gpuPeak = new(); } foreach (string part in (string[])["pwcores", "pwgpu", "pwrest", "gpupw"]) seenAt.Remove(part); known.ExceptWith(OfCard); } shownGpu = shown; }
        double? Choose(string value, double? first, string? id) => Pick(value, now, ("PC", first), ("AIDA64", aida.Number(id)));

        double? load = system.CpuLoad(), gpuLoad = Choose("gpu load", card?.Load, SensorPicker.GpuUse(all, gpuNumber));
        (string Id, string Name)? aidaSecond = SensorPicker.GpuSecond(all, gpuNumber);
        double? second = Choose("gpu second", card?.Second, aidaSecond?.Id);
        if (second is not null) gpuSecondName = sources.SourceOf("gpu second") == "PC" ? card!.SecondName : aidaSecond!.Value.Name;
        // The value AIDA64 calls GPU power is the whole chip when the graphics sits inside the processor.
        double? graphicsPower = Choose("gpu power", card?.Power ?? (card?.Kind == GpuKind.Integrated ? own?.Inside : null), card?.Kind == GpuKind.Separate ? SensorPicker.GpuPower(all, gpuNumber) : null);
        double? chip = Pick("chip power", now, ("PC", own?.Chip), ("Service", ServicePicker.CpuPower(measured)), ("AIDA64", aida.Number("PCPUPKG")));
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
        // What the panel itself uses is measured only while its card in Details can be seen, from the same list.
        bool wantOwn = detailed && (settings.Shows("own") || settings.Shows("ownsvc"));
        if (!wantOwn) ownUse.Clear();
        if (seen && (wantPrograms || wantOwn) && (programsAt == TimeSpan.MinValue || now - programsAt >= TimeSpan.FromSeconds(3) || (wantOwn && ownUse.Empty)))
        {
            IReadOnlyList<ProcessSample> processes = system.Processes();
            if (wantOwn) ownUse.Add(processes, service.Process, now);
            var found = ranking.Update(processes, now, 10);
            // After a pause the use of the processor is known only with a second look: until then the last list stays.
            bool half = found.Cpu is null;
            programsAt = half ? now - TimeSpan.FromSeconds(2) : now;
            programs = (found.Cpu ?? programs.Cpu, found.Memory);
        }

        // An own choice names one sensor of one source; without a choice the service comes before AIDA64.
        double? heat = settings.CpuSensor.StartsWith('/') ? ServicePicker.Cpu(measured, settings.CpuSensor)?.Value
            : settings.CpuSensor.Length > 0 ? aida.Number(SensorPicker.CpuTemperature(all, settings.CpuSensor))
            : Pick("cpu temperature", now, ("Service", ServicePicker.Cpu(measured, "")?.Value), ("AIDA64", aida.Number(SensorPicker.CpuTemperature(all, ""))));
        SensorValue? fan = ServicePicker.Fan(measured, settings.FanSensor, foundFan);
        if (settings.FanSensor.Length == 0) foundFan = fan?.Id ?? foundFan;
        double? volts = Pick("cpu voltage", now, ("Service", ServicePicker.CoreVoltage(measured)), ("AIDA64", aida.Number("VCPU")));
        double? board = Pick("board temperature", now, ("Service", ServicePicker.Board(measured)), ("AIDA64", aida.Number("TMOBO")));
        (string Disk, double Value)? extra = ServicePicker.SecondDisk(measured);
        double? extraHeat = Pick("second disk", now, ("Service", extra?.Value), ("AIDA64", aida.Number(SensorPicker.SecondDriveTemperature(all))));
        // The name comes from the source of the number, so it never belongs to another disk.
        if (extraHeat is not null) secondSensorDisk = sources.SourceOf("second disk") == "Service" ? extra!.Value.Disk : SensorPicker.DiskOfSecond(all, SensorPicker.SecondDriveTemperature(all));

        // Someone who measures with the service or with AIDA64 is told when no values come. The service
        // needs a few seconds after the start.
        bool set = service.Installed, relied = set || settings is { UseAida: true, KnownAida: true };
        bool measuring = message is not null || feed == FeedState.Live || (set && now < TimeSpan.FromSeconds(15));
        drives.Refresh(now);
        battery.Refresh(now);
        BatteryInfo? charge = battery.Latest;
        IReadOnlyList<AdapterInfo> nics = adapters.Read(now, seconds, settings);
        const long MB = 1L << 20;
        long? Video(string? id) => aida.Number(id) is double mb ? (long)(mb * MB) : null;
        string? Unit(string? id, string unit, string format = "0") => aida.Number(id) is double v ? v.ToString(format, CultureInfo.CurrentCulture) + unit : null;
        string? Temp(string? id) => aida.Number(id) is double c ? Format.ShortTemperature(c, settings.PcFahrenheit) : null;

        IReadOnlyDictionary<string, string> disks = SensorPicker.Disks(all);
        IReadOnlyDictionary<string, History> busy = counters.Read(settings.Shows("disk") && settings.Shows("diskactive") ? drives.Volumes.Where(v => !v.Kind.IsFar()).Select(v => v.Letter) : [], seconds);
        double? gpuHeat = Choose("gpu temperature", card?.Temperature, SensorPicker.GpuTemperature(all, gpuNumber));
        // Two sensors do not share a highest value.
        string? heatFrom = settings.CpuSensor.Length > 0 ? settings.CpuSensor : sources.SourceOf("cpu temperature") is "Service" ? ServicePicker.Cpu(measured, "")?.Id : "AIDA64";
        string gpuHeatFrom = follows ? "at work" : shown + "|" + sources.SourceOf("gpu temperature");
        cpuPeak.Add(heat, DateTime.Now, heatFrom ?? "");
        if (!follows || card?.Kind == GpuKind.Separate) gpuPeak.Add(gpuHeat, DateTime.Now, gpuHeatFrom);
        // Also while nobody looks: that is what the last hour is for. One moment for both, so that their points stand under each other.
        DateTime moment = DateTime.UtcNow;
        cpuHour.Add(heat, load, moment, heatFrom ?? "");
        gpuHour.Add(gpuHeat, gpuLoad, moment, gpuHeatFrom);
        bool wantCores = more && (Choosing || (detailed && settings.Shows("busiest")) || settings.OnCard.Contains("busiest"));
        (int Index, double Load)? busiest = wantCores ? system.BusiestCore() : null;
        if (!wantCores) system.ForgetCores();
        if (card is not null && driver.Card != card.WindowsName) driver = (card.WindowsName, PcFacts.Driver(card.WindowsName) is { } made ? made.Date?.ToString("d", CultureInfo.CurrentCulture) ?? made.Version : null);
        MachineReader.Extra? extraCard = card?.More;
        string? Peaked(Peak p) => p.Value is double top ? Format.ShortTemperature(top, settings.PcFahrenheit) + " · " + (p.At.Date == DateTime.Today ? Format.Time(p.At, settings.TwelveHours, settings.Language) : Format.DayTime(p.At, settings.TwelveHours, settings.Language)) : null;
        var shot = new Snapshot
        {
            Now = DateTime.Now,
            Uptime = TimeSpan.FromMilliseconds(Environment.TickCount64),
            Sensors = !relied || measuring ? FeedState.Live : set ? FeedState.Missing : feed,
            ServiceMissing = set,
            CpuLoad = load,
            CpuTemperature = heat,
            CpuClock = Choose("cpu clock", own?.Clock, "SCPUCLK"),
            CpuPower = chip,
            CpuFan = settings.FanSensor.Length > 0 ? fan?.Value : Pick("cpu fan", now, ("Service", fan?.Value), ("AIDA64", aida.Number(SensorPicker.CpuFan(all)))),
            GpuLoad = gpuLoad,
            GpuTemperature = gpuHeat,
            CpuName = HardwareName.Short(facts.Processor),
            GpuName = HardwareName.Short(card?.Name ?? shownCard),
            GpuFullName = card?.Name ?? shownCard ?? "",
            GpuClock = Choose("gpu clock", card?.Clock, SensorPicker.GpuClock(all, gpuNumber)),
            GpuSecondTemperature = second,
            GpuIdle = card?.Idle ?? new HashSet<string>(),
            GpuFan = Choose("gpu fan", card?.Fan, SensorPicker.GpuFan(all, gpuNumber)),
            GpuPower = graphicsPower,
            Power = power,
            EnergyToday = energy.WattHours / 1000,
            EnergySeconds = energy.Seconds,
            CardRests = machine.Resting,
            GpuOfTwo = card is not null && GraphicsPicker.HasBoth(machine.Cards.Select(c => c.Kind)) && card.Kind != GpuKind.Unknown ? card.Kind : null,
            GpuFollows = follows,
            Battery = charge,
            EnergyWeek = detailed ? energy.Week(DateOnly.FromDateTime(DateTime.Now)) : [],
            ChipPowerHistory = chipPower,
            CoresPowerHistory = coresPower,
            GpuPowerHistory = gpuPower,
            RestPowerHistory = restPower,
            GpuSecondName = gpuSecondName,
            SecondSensorDisk = secondSensorDisk,
            MemoryUsed = used,
            MemoryTotal = total,
            VideoUsed = (long?)Pick("video", now, ("PC", card?.Used), ("AIDA64", Video(SensorPicker.VideoUsed(all, gpuNumber)))),
            VideoTotal = card?.Total ?? SystemInfo.VideoTotal,
            CpuHour = cpuHour,
            GpuHour = gpuHour,
            CpuHistory = cpu,
            GpuHistory = gpu,
            TopCpu = programs.Cpu,
            TopMemory = programs.Memory,
            Adapters = nics,
            Drives = [.. drives.Volumes.Select(v => Well(v, new DriveInfoLine(v.Letter, v.Label, settings.DriveKinds.GetValueOrDefault(v.Letter) is var k && k != DriveKind.Auto ? k : v.Kind,
                100.0 * (v.Total - v.Free) / v.Total, v.Free, DiskHeat(v), sources.SourceOf("disk " + v.Letter) is "Windows" or "Service" || DiskFor(v) is { Length: > 0 }, busy.GetValueOrDefault(v.Letter))))],
            Details = !seen && !Choosing ? details : details = new Dictionary<string, string?>
            {
                ["gpu2"] = second is double also ? Format.ShortTemperature(also, settings.PcFahrenheit) : null, ["vpnip"] = nics.FirstOrDefault(n => n is { Id: "vpn", Connected: true })?.Address,
                ["cpuboard"] = Temp("TCPU"), ["mult"] = Unit("SCPUMUL", "x", "0.0"), ["fsb"] = Unit("SCPUFSB", " MHz"), ["vcore"] = volts?.ToString("0.000", CultureInfo.CurrentCulture) is string v ? v + " V" : null, ["vid"] = Unit("VCPUVID", " V", "0.000"),
                ["gpudyn"] = (card?.Shared ?? Video(SensorPicker.VideoShared(all, gpuNumber))) is long d ? Format.Gigabytes(d) + " GB" : null,
                ["free"] = Format.Gigabytes(total - used) + " GB", ["virt"] = Format.Percent(commit), ["mclk"] = Unit("SMEMCLK", " MHz"), ["mspd"] = facts.Memory is { } m && (m.Type ?? m.Speed?.ToString()) is not null ? string.Join(", ", new[] { m.Type, m.Speed is int speed ? $"{speed} MT/s" : null }.OfType<string>()) : aida["SMEMSPEED"], ["memmods"] = facts.Memory?.Sizes,
                ["threads"] = facts.Cores is int cores ? $"{cores} / {Environment.ProcessorCount}" : null, ["cpumax"] = Peaked(cpuPeak), ["gpumax"] = Peaked(gpuPeak),
                ["busiest"] = busiest is (int index, double use) ? Format.Percent(use) + (own?.Clocks.TryGetValue(index, out double mhz) == true ? " · " + (mhz / 1000).ToString("0.00", CultureInfo.CurrentCulture) + " GHz" : "") : null,
                ["gpuvideo"] = extraCard?.Video is double video ? Format.Percent(video) : null, ["gpumclk"] = extraCard?.MemoryClock is double memory ? Format.Number(memory) + " MHz" : null,
                ["gpuvolt"] = extraCard?.Voltage is double volt ? volt.ToString("0.000", CultureInfo.CurrentCulture) + " V" : null, ["driver"] = driver.Date, ["ratio"] = aida["SDRAMFSB"], ["tim"] = aida["SMEMTIM"],
                ["link"] = AdapterPicker.Carrier(nics)?.LinkSpeed is long s && s > 0 ? (s / 1_000_000) + " Mbps" : null, ["extip"] = aida["SEXTIPADDR"],
                ["d2"] = extraHeat is double e ? Format.ShortTemperature(e, settings.PcFahrenheit) : null, ["board"] = board is double b ? Format.ShortTemperature(b, settings.PcFahrenheit) : null, ["aux"] = Temp("TAUX"),
                ["bathealth"] = charge is { Health: double fit, Full: double holds, New: double size } ? $"{Format.Percent(fit)}, {holds.ToString("0.0", CultureInfo.CurrentCulture)} / {size.ToString("0.0", CultureInfo.CurrentCulture)} Wh" : null, ["batcycles"] = charge?.Cycles?.ToString(CultureInfo.CurrentCulture),
                ["own"] = Own(ownUse.Panel), ["ownsvc"] = Own(ownUse.Service),
            },
        };
        // What this PC never had is left out; what it had once shows a dash while it is missing. While AIDA64
        // is only closed, its values keep their place.
        (string Id, bool Has)[] parts = [("pwchip", power.Chip is not null), ("pwcores", power.Cores is not null), ("pwgpu", power.Gpu is not null), ("pwrest", power.Rest is not null), ("gpupw", graphicsPower is not null)];
        foreach ((string id, bool has) in parts) if (has) seenAt[id] = now; else if (seenAt.TryGetValue(id, out TimeSpan at) && now - at > SourceChooser.Hold) seenAt.Remove(id);
        (string Id, bool Has)[] answers = [("power", power.Total is not null), ("gpuload", shot.GpuLoad is not null), ("cputemp", shot.CpuTemperature is not null), ("gputemp", shot.GpuTemperature is not null), ("cpuclock", shot.CpuClock is not null), ("cpupower", shot.CpuPower is not null), ("cpufan", shot.CpuFan is not null), ("gpuclock", shot.GpuClock is not null), ("gpusoc", shot.GpuSecondTemperature is not null), ("gpufan", shot.GpuFan is not null), ("vram", shot.VideoUsed is not null), .. shot.Details.Where(d => !d.Key.StartsWith("own")).Select(d => (d.Key, d.Value is not null))];
        foreach ((string id, bool has) in answers) if (has) known.Add(id);
        // A value that rests is there too.
        known.UnionWith(shot.GpuIdle);
        return shot with { Absent = new HashSet<string>([.. parts.Where(p => !seenAt.ContainsKey(p.Id)).Select(p => p.Id), .. answers.Where(f => !known.Contains(f.Id) && (f.Id is "power" or "bathealth" or "batcycles" || !relied || everLive)).Select(f => f.Id), .. set ? Array.Empty<string>() : ["ownsvc"]]) };

        DriveInfoLine Well(Drives.Volume v, DriveInfoLine line)
        {
            (DriveHealth health, double? life, string unit) = ServicePicker.Health(measured, v.Disk);
            return line with { Health = health, Asked = ServicePicker.Sees(measured, v.Disk), Life = v.Kind == DriveKind.Ssd ? life : null, Sectors = ServicePicker.Sectors(measured, v.Disk), Unit = unit, Model = v.Model, Warns = Warning(v) };
        }

        // Kept while the service is silent: the limit must not jump then. It belongs to the disk the temperature is read from.
        int? Warning(Drives.Volume v)
        {
            string? own = settings.DriveSensors.GetValueOrDefault(v.Letter);
            string key = own ?? $"{v.Disk}|{v.Model}";
            if (ServicePicker.DiskWarns(measured, own is null ? v.Disk : ServicePicker.Numbered(measured, own)) is int at) warnsAt[key] = at;
            return warnsAt.TryGetValue(key, out int kept) ? kept : null;
        }

        static string? Own(OwnUse.Part? p) => p is OwnUse.Part use ? (use.Cpu is double share ? Format.Percent2(share) : Format.None) + " · " + (use.Bytes is long bytes ? Format.Number(bytes / 1048576.0) + " MB" : Format.None) : null;

        double? DiskHeat(Drives.Volume v)
        {
            double? other = AidaFeed.Parse(DiskFor(v) is { Length: > 0 } disk ? disks.GetValueOrDefault(disk) : null);
            string key = "disk " + v.Letter;
            // An own choice names a disk, or none.
            return settings.DriveSensors.TryGetValue(v.Letter, out string? own) ? own.Length == 0 ? null : Pick(key, now, ("Service", ServicePicker.Disk(measured, own)), ("AIDA64", other))
                : Pick(key, now, ("Service", ServicePicker.Disk(measured, v.Disk)), ("Windows", v.Temperature), ("AIDA64", other));
        }

        string? DiskFor(Drives.Volume v)
        {
            if (settings.DriveSensors.TryGetValue(v.Letter, out string? own)) return own;
            if (v.Kind.IsFar()) return null;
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
        service.Dispose();
        adapters.Dispose();
        counters.Dispose();
    }
}
