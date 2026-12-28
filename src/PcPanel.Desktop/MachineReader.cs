using LibreHardwareMonitor.Hardware;
using PcPanel.Core;

namespace PcPanel.Desktop;

/// <summary>
/// Power, processor clock and graphics, read once per refresh on background threads: a graphics driver
/// that hangs must stop neither the panel nor the values of the processor. Both readings carry their
/// time, because power can be split only when its parts are of one moment.
/// </summary>
public sealed class MachineReader : IDisposable
{
    public sealed record Card(string Name, GpuKind Kind);

    /// <param name="Power">Watts of the graphics alone; null when the driver gives only a whole chip.</param>
    public sealed record Graphics(TimeSpan At, string Name, GpuKind Kind, double? Load, double? Temperature, double? Second, string SecondName, double? Clock, double? Power, long? Used, long? Total, long? Shared)
    {
        /// <summary>Only for Details.</summary>
        public Extra? More { get; init; }
        public string WindowsName { get; init; } = "";
        public double? Fan { get; init; }
        /// <summary>What the card gives as 0 now, by the names of the panel.</summary>
        public IReadOnlySet<string> Idle { get; init; } = new HashSet<string>();
    }

    /// <param name="Video">Load of the part that plays videos, in percent.</param>
    public sealed record Extra(double? Video, double? MemoryClock, double? Voltage);

    /// <param name="Inside">Watts of the graphics inside the processor, when Windows counts them.</param>
    public sealed record Processor(TimeSpan At, double? Chip, double? Cores, double? Inside, double? Clock)
    {
        public IReadOnlyDictionary<int, double> Clocks { get; init; } = new Dictionary<int, double>();
    }

    private const string Rapl = @"\Energy Meter(*)\Power", Speed = @"\Processor Information(*)\% Processor Performance", Base = @"\Processor Information(_Total)\Processor Frequency";
    private static readonly TimeSpan TooOld = TimeSpan.FromSeconds(12), OneMoment = TimeSpan.FromSeconds(1.5), Again = TimeSpan.FromMinutes(1);

    private readonly object gate = new(), counterGate = new();
    private readonly Action<string> log;
    private CounterQuery? counters;
    private GraphicsKernel? kernel;
    private Computer? computer;
    private (IHardware Hardware, Card Card, string WindowsName)[] cards = [];
    private volatile IReadOnlyList<Card> known = [], named = [];
    private volatile Processor? processor;
    private volatile Graphics? graphics;
    private TimeSpan openedAt = TimeSpan.MinValue;
    private volatile bool closed;
    private bool broken;
    private int busy, counting;

    public MachineReader(Action<string> log) => this.log = log;

    public IReadOnlyList<Card> Cards => known;
    /// <summary>What Windows itself names, also cards the sensor library does not find.</summary>
    public IReadOnlyList<Card> WindowsCards => named;
    /// <summary>The card that works is shown by itself.</summary>
    public bool Follows => follows;
    private volatile bool follows;
    /// <summary>Load of the separate card as Windows counts it, while <see cref="Follows"/>; for the diagnostics.</summary>
    public double? SeparateLoad { get; private set; }
    private readonly CardAtWork atWork = new();
    private bool drawsAll;
    private TimeSpan displaysAt = TimeSpan.FromMinutes(-1);
    /// <summary>There is a separate card, and it is left alone now.</summary>
    public bool Resting => resting;
    private volatile bool resting;

    public Processor? LatestProcessor(TimeSpan now) => processor is Processor p && now - p.At < TooOld ? p : null;
    public Graphics? LatestGraphics(TimeSpan now) => graphics is Graphics g && now - g.At < TooOld ? g : null;
    public static bool Together(Processor? p, Graphics? g) => p is not null && g is not null && (p.At - g.At).Duration() <= OneMoment;

    /// <summary>Starts the next readings; one that still runs is not started twice.</summary>
    /// <param name="more">Details can be seen: also what only stands there.</param>
    /// <param name="laptop">It has a battery: only there the shown card follows the work.</param>
    public void Refresh(TimeSpan now, string chosen, bool more, bool laptop, bool battery, OnBattery rule)
    {
        if (Interlocked.Exchange(ref counting, 1) == 0)
            Task.Run(() =>
            {
                try { lock (counterGate) if (!closed) processor = ReadProcessor(now, more); }
                finally { Volatile.Write(ref counting, 0); }
            });
        if (Interlocked.Exchange(ref busy, 1) == 1) return;
        Task.Run(() =>
        {
            try { lock (gate) if (!closed) graphics = ReadGraphics(now, chosen, more, laptop, battery, rule); }
            catch (Exception e)
            {
                // The graphics driver can be replaced or restarted at any time: start over after a minute.
                if (!broken) log("graphics not readable: " + e.Message);
                broken = true;
                lock (gate) CloseCards();
            }
            finally { Volatile.Write(ref busy, 0); }
        });
    }

    private Processor ReadProcessor(TimeSpan now, bool more)
    {
        counters ??= new CounterQuery(Rapl, Speed, Base);
        if (!counters.Collect()) return new Processor(now, null, null, null, null);
        (double? chip, double? cores, double? inside) = EnergyMeter.Read(counters.Read(Rapl));
        double mhz = counters.Read(Base).Select(b => b.Value).FirstOrDefault();
        List<(string Name, double Value)> speeds = [.. counters.Read(Speed).Where(p => !p.Name.Contains("_Total", StringComparison.Ordinal))];
        double fastest = speeds.Select(p => p.Value).DefaultIfEmpty(0).Max();
        // The names are group and number, such as "0,7"; Details needs the first group.
        var clocks = new Dictionary<int, double>();
        if (more && mhz > 0) foreach ((string name, double value) in speeds) if (name.StartsWith("0,", StringComparison.Ordinal) && int.TryParse(name.AsSpan(2), out int core)) clocks[core] = mhz * value / 100;
        return new Processor(now, chip, cores, inside, mhz > 0 && fastest > 0 ? mhz * fastest / 100 : null) { Clocks = clocks };
    }

    private Graphics? ReadGraphics(TimeSpan now, string chosen, bool more, bool laptop, bool battery, OnBattery rule)
    {
        if (computer is null && (openedAt == TimeSpan.MinValue || now - openedAt >= Again)) { openedAt = now; Open(); }
        // Only the shown card is asked: reading a second one would keep it awake.
        (string Name, GpuKind Kind)[] all = [.. cards.Select(c => (c.Card.Name, c.Card.Kind))];
        // Without a choice the setting for the battery is not to be seen, so it must not decide either.
        if (chosen.Length == 0) rule = OnBattery.Inside;
        int? working = laptop && chosen.Length == 0 ? GraphicsPicker.AtWork(all, chosen, Works(now)) : null;
        int? at = working ?? GraphicsPicker.Pick(all, chosen, battery, rule);
        (follows, resting) = (working is not null, at != GraphicsPicker.Pick(all, chosen));
        Graphics? g = at is int i ? ReadCard(now, cards[i], more) : null;
        broken = false;
        return g;
    }

    /// <summary>Whether the separate card works. Null when this PC has not both kinds, or Windows does not tell.</summary>
    private bool? Works(TimeSpan now)
    {
        if (kernel is null || !GraphicsPicker.HasBoth(cards.Select(c => c.Card.Kind))) return null;
        string Of(GpuKind kind) => cards.First(c => c.Card.Kind == kind).WindowsName;
        SeparateLoad = kernel.Load(Of(GpuKind.Separate));
        if (now - displaysAt >= TimeSpan.FromSeconds(5))
            (drawsAll, displaysAt) = (GraphicsKernel.HasDisplay(Of(GpuKind.Separate)) && !GraphicsKernel.HasDisplay(Of(GpuKind.Integrated)), now);
        return atWork.Update(SeparateLoad, drawsAll, now);
    }

    private void Open()
    {
        // Without the help of Windows the driver of the card still gives most values.
        try { kernel = new GraphicsKernel(); }
        catch (Exception e) when (e is EntryPointNotFoundException or DllNotFoundException) { log("Windows gives no graphics values: " + e.Message); }
        named = [.. (kernel?.Cards ?? []).Select(c => new Card(c.Name, c.Kind))];
        computer = new Computer();
        computer.Open();
        // Graphics only: this part of the library works through the driver of the card and needs no rights.
        // Cards of Intel are found only while the processor part is on. Its values come from elsewhere, so it goes again at once.
        bool processorPart = GraphicsPicker.NeedsProcessor((kernel?.Cards ?? []).Select(c => c.Maker));
        if (processorPart)
            try { computer.IsCpuEnabled = true; }
            catch (Exception e) { log("no graphics of Intel, the processor part does not start: " + e.Message); }
        try { computer.IsGpuEnabled = true; }
        // The part of Intel comes last: when it fails, the cards found before stay. With none at all the caller tries again later.
        catch (Exception e) when (processorPart && computer.Hardware.Any(IsGraphics)) { log("no graphics of Intel: " + e.Message); }
        if (processorPart)
            try { computer.IsCpuEnabled = false; }
            catch (Exception e) { log("processor part not closed: " + e.Message); }
        IHardware[] found = [.. computer.Hardware.Where(IsGraphics)];
        string[] names = GraphicsPicker.Names(found.Select(h => h.Name.Trim()));
        cards = [.. found.Select((h, i) =>
        {
            GraphicsKernel.Card? same = kernel?.Cards.FirstOrDefault(c => SameName(c.Name, h.Name));
            GpuKind kind = same?.Kind ?? GpuKind.Unknown;
            if (kind == GpuKind.Unknown && h.HardwareType == HardwareType.GpuNvidia) kind = GpuKind.Separate;
            return (h, new Card(names[i], kind), same?.Name ?? "");
        })];
        known = [.. cards.Select(c => c.Card)];
        log("graphics: " + (known.Count == 0 ? "none" : string.Join(", ", known.Select(c => $"{c.Name} ({c.Kind})"))));
    }

    private static bool IsGraphics(IHardware h) => h.HardwareType is HardwareType.GpuAmd or HardwareType.GpuNvidia or HardwareType.GpuIntel;

    private static bool SameName(string a, string b) => a.Trim().Length > 0 && (a.Contains(b.Trim(), StringComparison.OrdinalIgnoreCase) || b.Contains(a.Trim(), StringComparison.OrdinalIgnoreCase));

    private Graphics ReadCard(TimeSpan now, (IHardware Hardware, Card Card, string WindowsName) c, bool more)
    {
        c.Hardware.Update();
        double? Get(SensorType type, params string[] names)
        {
            foreach (string name in names)
                if (c.Hardware.Sensors.FirstOrDefault(s => s.SensorType == type && s.Name == name)?.Value is float v && float.IsFinite(v)) return v;
            return null;
        }
        long? Bytes(params string[] names) => Get(SensorType.SmallData, names) is double mb ? (long)(mb * (1 << 20)) : null;
        // Nothing that is on is at 0 degrees. A card of NVIDIA that rests does say 0 MHz and 0 V: no number, but no missing value either.
        static double? Real(double? v) => v > 0 ? v : null;

        (double? temperature, double? clock) = kernel?.Read(c.WindowsName) ?? default;
        double? hot = Real(Get(SensorType.Temperature, "GPU Hot Spot")), soc = Real(Get(SensorType.Temperature, "GPU SoC", "GPU VR SoC"));
        double? load = Get(SensorType.Load, "GPU Core") ?? c.Hardware.Sensors.Where(s => s.SensorType == SensorType.Load && s.Name.StartsWith("D3D ", StringComparison.Ordinal)).Select(s => (double?)s.Value).Max();
        // Inside the processor only "GPU Core" is the graphics; "GPU Package" there is the whole chip.
        double? power = c.Card.Kind switch
        {
            GpuKind.Integrated => Get(SensorType.Power, "GPU Core"),
            GpuKind.Separate => Real(Get(SensorType.Power, "GPU Total", "GPU Package", "GPU PPT")),
            _ => null,
        };
        double? turns = c.Hardware.Sensors.Where(s => s.SensorType == SensorType.Fan).Select(s => (double?)s.Value).Max();
        // Intel graphics inside the processor has no memory of its own worth a bar.
        bool own = !(c.Hardware.HardwareType == HardwareType.GpuIntel && c.Card.Kind != GpuKind.Separate);
        (string Id, double? Value)[] sleepy = c.Hardware.HardwareType == HardwareType.GpuNvidia && GraphicsPicker.Rests(Get(SensorType.Clock, "GPU Core"), load)
            ? [("gpuclock", Get(SensorType.Clock, "GPU Core")), ("gpumclk", Get(SensorType.Clock, "GPU Memory")), ("gpuvolt", Get(SensorType.Voltage, "GPU Core", "GPU Core Voltage"))] : [];
        return new Graphics(now, c.Card.Name, c.Card.Kind, load, Real(Get(SensorType.Temperature, "GPU Core")) ?? temperature, hot ?? soc, hot is null ? "SoC" : "Hot spot",
            Real(Get(SensorType.Clock, "GPU Core")) ?? clock, power,
            own ? Bytes("GPU Memory Used", "D3D Dedicated Memory Used") : null, own ? Bytes("GPU Memory Total", "D3D Dedicated Memory Total") : null, Bytes("D3D Shared Memory Used"))
        {
            WindowsName = c.WindowsName.Length > 0 ? c.WindowsName : c.Hardware.Name,
            // The fans of a card may stand still; graphics inside the processor has none, but can say 0.
            Fan = c.Card.Kind == GpuKind.Separate ? turns : Real(turns),
            Idle = new HashSet<string>(sleepy.Where(s => s.Value == 0).Select(s => s.Id)),
            More = !more ? null : new Extra(c.Hardware.Sensors.Where(s => s.SensorType == SensorType.Load && s.Name.StartsWith("D3D Video Decode", StringComparison.Ordinal)).Select(s => (double?)s.Value).Max(),
                Real(Get(SensorType.Clock, "GPU Memory")), Real(Get(SensorType.Voltage, "GPU Core", "GPU Core Voltage"))),
        };
    }

    private void CloseCards()
    {
        try { computer?.Close(); } catch (Exception e) { log("graphics not closed: " + e.Message); }
        kernel?.Dispose();
        (computer, kernel, cards) = (null, null, []);
    }

    public void Dispose()
    {
        closed = true;
        lock (counterGate) counters?.Dispose();
        // A driver that hangs must not keep the program from ending.
        if (!Monitor.TryEnter(gate, 2000)) return;
        try { CloseCards(); }
        finally { Monitor.Exit(gate); }
    }
}
