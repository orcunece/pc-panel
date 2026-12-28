using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PcPanel.Core;
using PcPanel.Desktop;

namespace PcPanel;

/// <summary>Draws the panel with sample values into picture files: PcPanel.exe --pictures FOLDER [NAME ...]. With names only those that start so.</summary>
internal static class Demo
{
    private static string folder = ".";

    private static string[] only = [];
    private static readonly List<string> sizes = [];

    private static bool Wanted(string name) => only.Length == 0 || only.Any(o => name.StartsWith(o, StringComparison.OrdinalIgnoreCase));

    public static void Run(string target, string[] names)
    {
        (folder, only) = (target, names);
        Directory.CreateDirectory(folder);
        _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown, Resources = Styles.Load() };
        foreach (string theme in Themes.Names)
        {
            Draw("theme-" + theme.ToLowerInvariant(), s => s.Theme = theme, s => s);
            Draw("warning-1-" + theme.ToLowerInvariant(), s => s.Theme = theme, Warm, lasting: 40);
            Draw("warning-2-" + theme.ToLowerInvariant(), s => s.Theme = theme, Hot, lasting: 40);
        }
        Draw("warning-goes-soon", _ => { }, s => s with { VideoUsed = s.VideoTotal * 82 / 100 }, lasting: 40, before: s => s with { VideoUsed = s.VideoTotal * 88 / 100 });
        Draw("english", s => s.Language = "en", s => s);
        Draw("english-warning", s => { s.Language = "en"; s.Theme = "Anthracite"; }, Hot, lasting: 40);
        Draw("english-anthracite-warning", s => (s.Language, s.Theme) = ("en", "Anthracite"), Hot, lasting: 40);
        Draw("own-opacity", s => s.Opacity = Settings.LeastOpacity, s => s);
        Draw("own-opacity-daylight", s => (s.Theme, s.Opacity) = ("Daylight", Settings.LeastOpacity), Warm, lasting: 40);
        Draw("solid", s => s.GraphStyle = GraphStyle.Solid, s => s);
        Draw("solid-warning", s => s.GraphStyle = GraphStyle.Solid, Hot, lasting: 40);
        Draw("details", s => s.DetailsOpen = true, s => s);
        Draw("details-anthracite-english", s => { s.DetailsOpen = true; s.Theme = "Anthracite"; s.Language = "en"; }, s => s);
        Draw("details-warning", s => s.DetailsOpen = true, s => Worst(s), lasting: 4330);
        Draw("health-caution", _ => { }, s => Ill(s, DriveHealth.Caution), lasting: 60);
        Draw("health-caution-english", s => (s.Language, s.Theme) = ("en", "Daylight"), s => Ill(s, DriveHealth.Caution), lasting: 60);
        Draw("health-bad", s => s.Theme = "Anthracite", s => Ill(s, DriveHealth.Bad), lasting: 60);
        Draw("health-seen", s => s.SeenHealth.Add("e"), s => Ill(s, DriveHealth.Caution), lasting: 60);
        Draw("health-several", _ => { }, s => Ill(Hot(s), DriveHealth.Caution), lasting: 60, openList: true);
        Draw("health-large", _ => { }, s => Ill(s, DriveHealth.Caution), fontSize: 20, lasting: 60);
        Draw("details-health", s => s.DetailsOpen = true, s => Ill(s, DriveHealth.Caution), lasting: 60);
        // A PC without AIDA64, as most are.
        Snapshot Usual(Snapshot s) => s with { Absent = new HashSet<string> { "cpuboard", "mult", "fsb", "vid", "gpufan", "gpuvolt", "mclk", "ratio", "tim", "aux", "extip" } };
        Draw("hour-usual", s => s.DetailsOpen = true, Usual);
        // A laptop with two cards. On battery the one inside the processor is shown, which has no temperature.
        BatteryInfo Charge(BatteryState state, double percent, int? minutes, double? watts) => new(state, percent, minutes is int m ? TimeSpan.FromMinutes(m) : null, watts, 56.4, 60, 38);
        Snapshot WithBattery(Snapshot s, BatteryInfo b) => s with
        {
            Battery = b, Machine = "LAPTOP", Drives = [s.Drives[0]], Adapters = [s.Adapters[0] with { Id = "wifi", Name = "Wi-Fi" }],
            Absent = new HashSet<string>(Usual(s).Absent) { "cpufan", "gpusoc", "gpu2", "vpnip", "d2", "board" },
            Details = new Dictionary<string, string?>(s.Details) { ["bathealth"] = Format.Percent(94) + ", " + 56.4.ToString("0.0") + " / " + 60.0.ToString("0.0") + " Wh", ["batcycles"] = "38" },
        };
        Snapshot Away(Snapshot s, BatteryInfo b) => WithBattery(s, b) with { CardRests = true, GpuOfTwo = GpuKind.Integrated, GpuFollows = true, GpuName = "UHD Graphics", GpuFullName = "Intel(R) UHD Graphics", GpuLoad = 3, GpuTemperature = null, GpuClock = 700, Absent = new HashSet<string>(WithBattery(s, b).Absent) { "gputemp", "gpumax", "vram" } };
        foreach (string language in (string[])["en", "tr"])
        {
            string end = language == "tr" ? "-turkish" : "";
            Draw("battery-drains" + end, s => s.Language = language, s => Away(s, Charge(BatteryState.Draining, 62, 220, 14.2)));
            Draw("battery-low" + end, s => s.Language = language, s => Away(s, Charge(BatteryState.Draining, 14, 32, 21)));
            Draw("battery-details" + end, s => (s.Language, s.DetailsOpen) = (language, true), s => Away(s, Charge(BatteryState.Draining, 62, 220, 14.2)));
        }
        Draw("battery-loads", _ => { }, s => WithBattery(s, Charge(BatteryState.Charging, 62, 50, 38)));
        Draw("battery-empty", s => s.Theme = "Daylight", s => Away(s, Charge(BatteryState.Draining, 6, 11, 19)));
        Draw("battery-full-small", s => s.Sizes["battery"] = CardSize.Small, s => WithBattery(s, Charge(BatteryState.Full, 100, null, null)));
        Draw("battery-held-english", s => s.Language = "en", s => WithBattery(s, Charge(BatteryState.Held, 80, null, null)));
        Draw("battery-new-time-dusk", s => s.Theme = "Dusk", s => Away(s, Charge(BatteryState.Draining, 98, null, 9.6)));
        Draw("battery-small", s => s.Sizes["battery"] = CardSize.Small, s => Away(s, Charge(BatteryState.Draining, 62, 220, 14.2)));
        Draw("battery-large-letters", _ => { }, s => Away(s, Charge(BatteryState.Draining, 100, 1085, 112)), fontSize: 20);
        Snapshot Game(Snapshot s) => WithBattery(s, Charge(BatteryState.Full, 100, null, null)) with { GpuOfTwo = GpuKind.Separate, GpuFollows = true, GpuLoad = 93, GpuTemperature = 71, GpuClock = 2410 };
        Draw("battery-game", _ => { }, Game);
        Draw("battery-game-english", s => s.Language = "en", Game);
        Draw("battery-game-english-verdana", s => (s.Language, s.Font) = ("en", "Verdana"), Game);
        Draw("battery-drains-verdana", s => (s.Language, s.Font) = ("en", "Verdana"), s => Away(s, Charge(BatteryState.Draining, 62, 220, 14.2)));
        Draw("battery-game-details", s => s.DetailsOpen = true, Game);
        // A card of NVIDIA that rests gives 0 for its clocks and its voltage.
        Snapshot Resting(Snapshot s) => s with { GpuLoad = 0, GpuClock = null, GpuIdle = new HashSet<string> { "gpuclock", "gpuvolt", "gpumclk" }, Details = new Dictionary<string, string?>(s.Details) { ["gpuvolt"] = null, ["gpumclk"] = null } };
        Draw("graphics-idle", _ => { }, Resting);
        Draw("graphics-idle-details-english", s => (s.DetailsOpen, s.Language) = (true, "en"), Resting);
        Draw("week-first-day", s => s.DetailsOpen = true, s => Usual(s) with { EnergyWeek = Week(null, null, null, null, null, null, 0.31) });
        Draw("week-with-gaps-english", s => (s.DetailsOpen, s.Theme, s.Language) = (true, "Daylight", "en"), s => Usual(s) with { EnergyWeek = Week(0.42, null, null, 0.78, 0.66, 0.39, 0.31) });
        Draw("week-much", s => (s.DetailsOpen, s.Theme) = (true, "Anthracite"), s => Usual(s) with { EnergyWeek = Week(0.92, 1.14, 1.02, 14.86, 13.71, 0.88, 0.64) });
        Draw("week-nothing", s => s.DetailsOpen = true, s => Usual(s) with { EnergyWeek = Week(null, null, null, null, null, null, null) });
        Draw("week-no-power", s => s.DetailsOpen = true, s => Usual(s) with { EnergyWeek = Week(null, null, null, null, null, null, null), Absent = new HashSet<string>(Usual(s).Absent) { "power" } });
        Draw("week-saved-only", s => s.DetailsOpen = true, s => Usual(s) with { EnergyWeek = Week(0.42, 0.35, 0.51, 0.78, 0.66, 0.39, null), Absent = new HashSet<string>(Usual(s).Absent) { "power" }, Details = new Dictionary<string, string?>(s.Details) { ["memmods"] = "1 × 64, 2 × 32, 1 × 16 GB", ["mspd"] = null } });
        Draw("hour-warm", s => (s.DetailsOpen, s.Theme) = (true, "Anthracite"), s => Usual(s) with { CpuHour = Past(62, 94, 80, 55, 138), GpuHour = Past(54, 77, 93, 55, 138) });
        Draw("hour-hot-english", s => (s.DetailsOpen, s.Theme, s.Language, s.Fahrenheit) = (true, "Daylight", "en", true), s => Usual(s) with { CpuHour = Past(64, 101, 92, 55, 138), GpuHour = Past(54, 86, 96, 55, 138) });
        Draw("hour-warning", s => (s.DetailsOpen, s.Theme) = (true, "Anthracite"), s => Usual(Hot(s)) with { CpuHour = Past(62, 98, 90, 150, 180), GpuHour = Past(54, 77, 93, 150, 180) }, lasting: 40);
        Draw("hour-just-started", s => s.DetailsOpen = true, s => Usual(s) with { CpuHour = Past(60, 70, 35, 150, 165, from: 138), GpuHour = Past(52, 60, 30, 150, 165, from: 138) });
        Draw("hour-slept", s => s.DetailsOpen = true, s => Usual(s) with { CpuHour = Past(60, 74, 48, 20, 60, 70, 105), GpuHour = Past(52, 60, 30, 20, 60, 70, 105) });
        Draw("hour-no-heat", s => s.DetailsOpen = true, s => Usual(s) with { CpuHour = Past(null, null, 80, 55, 138), GpuHour = Past(null, null, 93, 55, 138) });
        Draw("hour-no-graphics", s => s.DetailsOpen = true, s => Usual(s) with { Absent = new HashSet<string>(Usual(s).Absent) { "gpuload", "gputemp" } });
        Draw("hour-before-the-first-reading", s => s.DetailsOpen = true, _ => new Snapshot { Sensors = FeedState.Live });
        Draw("hour-empty", s => s.DetailsOpen = true, s => Usual(s) with { CpuHour = new(), GpuHour = new() });
        Draw("details-health-unknown", s => s.DetailsOpen = true, s => s with { Drives = [s.Drives[0], s.Drives[1], s.Drives[2] with { Health = DriveHealth.Unknown, Asked = true }, s.Drives[3]] });
        Draw("details-just-opened", s => s.DetailsOpen = true, s => s with { Absent = new HashSet<string> { "ownsvc" }, Details = new Dictionary<string, string?>(s.Details) { ["own"] = Format.None + " · 45 MB" } });
        Draw("details-large", s => s.DetailsOpen = true, s => s, fontSize: 20);
        Draw("hard-values", Many, Worst, lasting: 4330);
        Draw("hard-values-english", s => { Many(s); s.Language = "en"; }, Worst, lasting: 4330);
        Draw("hard-list-open", Many, Worst, lasting: 4330, openList: true);
        Draw("laptop", One, Laptop);
        // Other PCs: a card with its own fan, also on a low screen; no power of the processor; every kind of drive; internet without cable and Wi-Fi.
        Draw("graphics-fan", One, Card);
        Draw("graphics-fan-off-english", s => { One(s); s.Language = "en"; s.Hidden.Add("gpufan"); }, Card);
        // Screens of 1920 x 1080 at 100, 125 and 150%, each with a warning and with Details; then what a person can choose.
        foreach ((string low, double room) in new[] { ("low-100", 1008.0), ("low-125", 792.0), ("low-150", 648.0) })
        {
            Draw(low, One, Card, tallest: room);
            Draw(low + "-warning", One, s => Hot(Card(s)), lasting: 40, tallest: room);
            Draw(low + "-vpn-details", s => { One(s); s.DetailsOpen = true; }, Usual, tallest: room);
        }
        Draw("low-125-cities-english", s => { s.Language = "en"; s.Sizes["weather"] = CardSize.Small; }, s => s, tallest: 792);
        Draw("low-100-forecast-stays", s => { One(s); s.Sizes["weather"] = CardSize.Large; }, s => s, tallest: 1008);
        Draw("low-100-vpn", One, s => s, tallest: 1008);
        Draw("low-125-large-net", s => { One(s); s.Sizes["net"] = CardSize.Large; }, Card, tallest: 792);
        Draw("low-150-hard-values", _ => { }, Worst, tallest: 648);
        Draw("low-150-large-font", One, Card, fontSize: 18, tallest: 648);
        Draw("low-125-only-graphics-power", One, s => Card(s) with { Power = PowerParts.From(null, null, 142, GpuKind.Separate), EnergyToday = 12.84, Absent = new HashSet<string> { "pwchip", "pwcores", "pwrest", "cpupower" } }, tallest: 792);
        Draw("low-125-only-graphics-power-no-energy", s => { One(s); s.Hidden.Add("pwtoday"); }, s => Card(s) with { Power = PowerParts.From(null, null, 142, GpuKind.Separate), Absent = new HashSet<string> { "pwchip", "pwcores", "pwrest", "cpupower" } }, tallest: 792);
        Draw("low-125-no-weather", s => s.Sizes["weather"] = CardSize.Small, Card, tallest: 792, weather: new WeatherService.State(null, true));
        // Half a unit less room than needed would scroll: the warning must fit also with wide gaps.
        Draw("low-125-wide-gaps-warning", s => { One(s); s.Spacing = 22; }, s => Hot(Card(s)), lasting: 40, tallest: 792);
        Draw("values-no-heat-no-graphics", s => { One(s); foreach (string id in (string[])["busiest", "vcore"]) CardValues.Set(s, id, true); }, s => Laptop(s) with { GpuLoad = null, CpuFan = 1450, Absent = new HashSet<string> { "cputemp", "gpuload", "gputemp", "vram", "gpufan", "gpuclock", "gpusoc", "gpupw", "power", "cpupower" } });
        Draw("values-many", s => { One(s); Every(s); }, Card);
        Draw("values-many-english", s => { One(s); Every(s); s.Language = "en"; s.CpuOrder.Reverse(); s.GpuOrder.Reverse(); }, Card);
        Draw("values-all-small", s => { One(s); s.Language = "en"; foreach (string id in CardSizes.Sections) s.Sizes[id] = CardSize.Small; s.Hidden.Remove("seconds"); }, Card);
        Draw("graphics-only-power", One, s => Card(s) with { Power = PowerParts.From(null, null, 142, GpuKind.Separate), EnergyToday = 0.64, Absent = new HashSet<string> { "pwchip", "pwcores", "pwrest", "cpupower" } });
        Draw("laptop-mobile-broadband", One, s => Laptop(s) with { Adapters = [s.Adapters[0] with { Connected = false }, s.Adapters[0] with { Id = "wwan", Name = "Cellular", Address = "10.41.7.19" }] });
        Draw("laptop-cable-without-internet", One, s => s with { Adapters = [s.Adapters[0] with { Route = false, Name = "Ethernet 2", Address = "192.168.50.2", Down = 0, Up = 0 }, s.Adapters[0] with { Id = "wifi", Name = "Wi-Fi", Address = "192.168.0.23" }] });
        Draw("hard-kinds-of-drives", One, s => s with { Drives = [s.Drives[0], s.Drives[2], new("F", "STICK", DriveKind.Removable, 97, 1L << 30, null, false), new("N", "NAS", DriveKind.Network, 61, 3120L << 30, null, false), s.Drives[3]] });
        Draw("no-graphics-no-internet", One, s => Laptop(s) with { GpuLoad = null, Absent = new HashSet<string>(Laptop(s).Absent) { "gpuload", "vram" }, Adapters = [s.Adapters[0] with { Id = "wifi", Name = "Wi-Fi", Connected = false }] }, weather: new(null, true, new DateTimeOffset(2027, 1, 5, 9, 30, 0, DateTimeOffset.Now.Offset)));
        Draw("no-graphics-with-heat", _ => { }, s => s with { GpuLoad = null, Absent = new HashSet<string> { "gpuload", "gputemp", "vram", "gpusoc", "gpuclock" } });
        Draw("weather-loading", _ => { }, s => s, weather: new(null, false));
        Draw("eight-drives-warning", _ => { }, s => Hot(s) with { Drives = Eight(s) }, lasting: 40);
        Draw("font-17", _ => { }, s => s, fontSize: 17);
        Draw("font-18", _ => { }, s => s, fontSize: 18);
        Draw("font-20", _ => { }, s => s, fontSize: 20);
        Draw("font-21", _ => { }, s => s, fontSize: 21);
        Draw("font-24", _ => { }, s => s, fontSize: 24);
        Draw("new-version", _ => { }, s => s with { NewVersion = "9.0.0" });
        Draw("new-version-warning", _ => { }, s => Hot(s) with { NewVersion = "9.0.0" }, lasting: 40);
        Draw("lost-sensors-and-vpn", s => s.Language = "en", s => Lost(NoVpn(s)), openList: true);
        Draw("lost-sensors", _ => { }, Lost);
        Draw("vpn-off", s => s.Theme = "Daylight", NoVpn);
        Draw("graphics-load", s => s.Language = "en", s => s with { GpuLoad = 97, GpuPower = 28, Power = PowerParts.From(64, 16, 28, GpuKind.Integrated), CoresPowerHistory = Step(16, 16, 1), GpuPowerHistory = Step(1, 28, 2), RestPowerHistory = Step(10, 20, 3) });
        Draw("own-card", _ => { }, s => s with { GpuSecondName = "Hot spot", GpuPower = 210, Power = PowerParts.From(62, 45, 210, GpuKind.Separate), CoresPowerHistory = Step(20, 45, 1), GpuPowerHistory = Step(25, 210, 2), RestPowerHistory = Step(12, 17, 3) });
        Draw("chip-only", _ => { }, s => s with { Power = PowerParts.From(34, null, null, GpuKind.Integrated), GpuPower = null, Absent = new HashSet<string> { "pwcores", "pwgpu", "pwrest", "gpupw" } });
        Draw("without-power", s => s.Hidden.Add("power"), s => s);
        Draw("size-unknown", _ => { }, s => s with { VideoTotal = null });
        Draw("gaps", _ => { }, s => s with { CpuHistory = Gaps(30), GpuHistory = Gaps(60), CoresPowerHistory = Gaps(18), Adapters = [.. s.Adapters.Select(a => a with { UpHistory = Gaps(2_000_000), DownHistory = Gaps(900_000) })] });
        Draw("download-peaks", _ => { }, s => s with { Adapters = [.. s.Adapters.Select(a => a.Id is "eth" or "vpn" ? a with { Down = 94_000, Up = 1_130_000, DownHistory = Bursts(8.4), UpHistory = Wave(1_100_000, 250_000, 3) } : a)] });
        Draw("few-parts", s => { s.Hidden.UnionWith(["mascot", "uptime", "wxair", "wxdays", "diskfree", "diskactive", "cpuapps", "memapps", "netgraph", "vram"]); s.Icons = false; }, s => s);
        Draw("seconds-segoe", s => { s.Hidden.Remove("seconds"); s.Font = "Segoe UI"; s.Language = "en"; }, s => s);
        Draw("own-ground-see-through", s => { s.Background = "#0d3b2e"; s.Colors["line"] = "#7fd39a"; s.Opacity = 75; }, s => s);
        Draw("fahrenheit", s => { s.Fahrenheit = true; s.Language = "en"; }, Hot, lasting: 40);
        void Us(Settings s) { One(s); (s.Language, s.Fahrenheit, s.PcFahrenheit, s.TwelveHours, s.Megabits) = ("en", true, false, true, true); }
        Draw("usa", Us, Card);
        Draw("usa-late-seconds", s => { Us(s); s.Hidden.Remove("seconds"); }, s => Card(s) with { Now = new DateTime(2027, 1, 5, 12, 58, 58) });
        Draw("usa-small", s => { Us(s); foreach (string id in CardSizes.Sections) s.Sizes[id] = CardSize.Small; }, s => Worst(s) with { Now = new DateTime(2027, 1, 5, 12, 58, 58) });
        Draw("usa-details", s => { Us(s); s.DetailsOpen = true; }, Usual);
        Draw("twelve-hours-turkish", s => { One(s); s.TwelveHours = true; }, s => s with { Now = new DateTime(2027, 1, 5, 22, 41, 16) });
        Draw("no-clicks-on-two-cards", s => { One(s); s.Opens["cpu"] = s.Opens["disk"] = ClickTargets.Nothing; }, Card);
        Letters();
        Pages();
        if (Wanted("welcome")) { Welcome("welcome", "en", null); Welcome("welcome-turkish", "tr", new City { Name = "London" }); }
        if (Wanted("menu")) Menu();
        File.WriteAllLines(Path.Combine(folder, "sizes.txt"), sizes);
    }

    private static void Pages()
    {
        foreach (string language in (string[])["en", "tr"])
        {
            string end = language == "tr" ? "-turkish" : "";
            foreach (string page in (string[])["Appearance", "Sections", "Weather", "Warnings", "Hardware", "General", SettingsWindow.About])
                Page(page.ToLowerInvariant() + end, page, language, height: page == SettingsWindow.About ? 1100 : 780);
            Page("appearance-fine" + end, "Appearance", language, height: 960, open: ["fine"]);
            Page("sections-open" + end, "Sections", language, height: 2300, open: ["head", "weather", "cpu", "gpu", "mem", "power", "net", "disk", "more"]);
        }
        foreach (string theme in Themes.Names.Skip(1)) foreach (string page in (string[])["Appearance", "Hardware", "Warnings"]) Page($"{page.ToLowerInvariant()}-{theme.ToLowerInvariant()}", page, "tr", s => s.Theme = theme);
        Page("own-ground", "Appearance", "en", s => (s.Background, s.Colors["line"]) = ("#0d3b2e", "#ff5fae"), height: 960, open: ["fine"]);
        Page("sections-hidden", "Sections", "en", s => s.Hidden.UnionWith(["cpu", "weather", "wxdays", "memapps"]), height: 1000, open: ["cpu"]);
        Page("weather-hidden", "Weather", "tr", s => { s.Hidden.Add("weather"); s.Cities = [new City { Name = "London", Short = "LON" }]; });
        Page("weather-five", "Weather", "en", s => { Many(s); s.Fahrenheit = true; });
        Page("warnings-fahrenheit", "Warnings", "en", s => s.Fahrenheit = true);
        Snapshot Named(Snapshot s) => s with { Drives = [.. s.Drives.Select(d => d.Letter switch { "C" => d with { Warns = 85 }, "D" => d with { Warns = 82 }, _ => d })] };
        Page("warnings-drives", "Warnings", "en", values: Named);
        Page("warnings-drives-turkish", "Warnings", "tr", values: Named);
        Snapshot Laptop(Snapshot s) => s with { Battery = new(BatteryState.Draining, 62, TimeSpan.FromMinutes(220), 14.2, 56.4, 60, 38) };
        Page("warnings-battery", "Warnings", "en", values: Laptop);
        Page("sections-battery", "Sections", "en", values: Laptop, height: 1000, open: ["battery"]);
        Page("sections-battery-turkish", "Sections", "tr", values: Laptop, height: 1000, open: ["battery"]);
        Page("hardware-long", "Hardware", "tr", s => (s.MainAdapter, s.VpnAdapter, s.CpuSensor) = ("Hyper-V Virtual Ethernet Adapter #2", "Cisco AnyConnect Secure Mobility Client", "/gone/temperature/0"), Worst);
        ScreenInfo[] two = [new("left", 1, true, new DisplayInfo(new PixelRect(0, 0, 3440, 1440), new PixelRect(0, 0, 3440, 1392), 1)), new("right", 2, false, new DisplayInfo(new PixelRect(3440, 0, 7280, 2160), new PixelRect(3440, 0, 7280, 2088), 1.5))];
        Page("general-displays", "General", "en", s => s.Display = "right", height: 1150, more: p => (p.SampleScreens, p.DisplayId) = (two, "right"));
        Page("general-displays-turkish", "General", "tr", height: 1150, more: p => (p.SampleScreens, p.DisplayId) = (two, "left"));
        Page("general-display-off-turkish", "General", "tr", s => s.Display = "gone", height: 1150, more: p => (p.SampleScreens, p.DisplayId) = ([two[0]], "left"));
        Page("hardware-battery", "Hardware", "en", more: p => p.Collector.SampleInside = "Example Graphics inside");
        Page("hardware-battery-chosen", "Hardware", "en", s => s.GraphicsCard = "Example Graphics", more: p => p.Collector.SampleInside = "Example Graphics inside");
        Page("hardware-battery-turkish", "Hardware", "tr", more: p => p.Collector.SampleInside = "Example Graphics inside");
        void Own(Settings s) => (s.Opens["gpu"], s.Opens["net"], s.Opens["mem"]) = (@"file:C:\Program Files\Example Tuner\Example Tuner.exe", "web:http://192.168.0.1/", ClickTargets.Nothing);
        Page("sections-clicks", "Sections", "en", Own, height: 1500, open: ["gpu", "mem", "net"]);
        Page("sections-clicks-turkish", "Sections", "tr", Own, height: 1500, open: ["gpu", "mem", "net"]);
        Page("hardware-lost", "Hardware", "en", values: s => Lost(NoVpn(s)));
        Page("hardware-not-installed", "Hardware", "en", service: (false, false, null));
        Page("hardware-not-installed-turkish", "Hardware", "tr", service: (false, false, null));
        Page("hardware-no-values", "Hardware", "en", service: (true, false, null));
        Page("hardware-no-driver-turkish", "Hardware", "tr", service: (true, true, null));
        Page("small-window", "Hardware", "tr", height: 480, width: 844);
        Page("small-window-fine", "Appearance", "tr", height: 700, width: 844, open: ["fine"]);
        foreach ((UpdateState state, string name) in ((UpdateState, string)[])[(UpdateState.Current, "current"), (UpdateState.Newer, "newer"), (UpdateState.NothingToSee, "nothing"), (UpdateState.NoAnswer, "no-answer"), (UpdateState.Asking, "asking")])
            Page("about-" + name, SettingsWindow.About, name is "newer" or "no-answer" ? "tr" : "en", height: 520, update: state);
        foreach (UpdateStep step in Enum.GetValues<UpdateStep>().Where(s => s != UpdateStep.None))
            foreach (string language in (string[])["en", "tr"])
                Page($"about-step-{step.ToString().ToLowerInvariant()}-{language}", SettingsWindow.About, language, height: 400, update: UpdateState.Newer, more: p => (p.Updates.Step, p.Updates.Percent) = (step, 42));
    }

    /// <summary>One page of the settings with sample values.</summary>
    private static void Page(string name, string page, string language, Action<Settings>? change = null, Func<Snapshot, Snapshot>? values = null, double height = 780, double width = 864, string[]? open = null, (bool, bool, string?)? service = null, UpdateState update = UpdateState.NotAsked, Action<PanelWindow>? more = null)
    {
        name = "s-" + name;
        if (!Wanted(name)) return;
        CultureInfo.CurrentCulture = new CultureInfo(language == "tr" ? "tr-TR" : "en-US");
        Texts.Language = language;
        Settings settings = Settings.FromJson(null);
        settings.Language = language;
        settings.VpnAdapter = "VPN";
        settings.Cities.Add(new City { Name = "New York", Short = "NYC" });
        foreach ((string letter, string disk) in ((string, string)[])[("C", "Example NVMe 2TB"), ("D", "Example SSD 1TB"), ("G", "")]) settings.DriveSensors[letter] = disk;
        change?.Invoke(settings);
        Styles.Use(Themes.Get(settings.Theme).On(settings.Background));
        var panel = new PanelWindow(settings) { Latest = (values ?? (s => s))(Sample()) };
        panel.Collector.UseSample([new("C", "SYSTEM", DriveKind.Ssd, 100, 72), new("D", "DATA", DriveKind.Ssd, 100, 34), new("E", "BACKUP", DriveKind.Hdd, 100, 64), new("G", "Google Drive", DriveKind.Cloud, 100, 83)], ["Example NVMe 2TB", "Example SSD 1TB", "Example HDD 8TB"], ["Bluetooth Network Connection", "Ethernet", "VPN", "Tailscale", "Wi-Fi 2"]);
        if (service is not null) panel.Collector.SampleService = service.Value;
        (panel.Updates.State, panel.Updates.Asked, panel.Updates.Found, panel.Updates.CanInstall) = (update, DateTime.Today.AddHours(9.5), update == UpdateState.Newer ? "9.0.0" : null, true);
        more?.Invoke(panel);
        var window = new SettingsWindow(panel);
        Save(window.Picture(page, open ?? []), width, height, Path.Combine(folder, name + ".png"));
        window.Close();
        panel.Close();
        Styles.Use(Themes.Get(""));
        Texts.Language = "en";
    }

    private static void Welcome(string name, string language, City? city)
    {
        var window = new FirstStart(Settings.FromJson(null));
        FrameworkElement page = window.Picture(language, city);
        page.Measure(new Size(624, double.PositiveInfinity));
        Save(page, 624, Math.Ceiling(page.DesiredSize.Height), Path.Combine(folder, name + ".png"));
        window.Close();
        Texts.Language = "en";
    }

    private static void Menu()
    {
        var menu = new System.Windows.Controls.ContextMenu();
        foreach (string t in (string[])["Settings", "Open AIDA64", "Update the weather", "Hide the panel", "Exit"]) menu.Items.Add(new System.Windows.Controls.MenuItem { Header = t });
        Save(menu, 210, 200, Path.Combine(folder, "menu.png"));
        var combo = new System.Windows.Controls.ComboBox();
        foreach (string t in (string[])["Automatic: Fan #2|842", "Fan #1|0", "Fan #2|842", "Fan #3|1130"]) combo.Items.Add(new System.Windows.Controls.ComboBoxItem { Content = t.Split('|')[0], Tag = t.Split('|')[1] });
        combo.SelectedIndex = 2;
        Save(combo, 236, 34, Path.Combine(folder, "list-closed.png"));
        var popup = (System.Windows.Controls.Primitives.Popup)combo.Template.FindName("PART_Popup", combo);
        var drop = (FrameworkElement)popup.Child;
        popup.Child = null;
        Save(drop, 236, 156, Path.Combine(folder, "list-open.png"));
    }

    // ---- states

    private static void One(Settings s) => s.Cities.RemoveRange(1, s.Cities.Count - 1);

    private static void Many(Settings s)
    {
        s.Cities = [new() { Name = "Thiruvananthapuram", Short = "TRV", TimeZone = "Asia/Kolkata" }, new() { Name = "San Francisco", Short = "SFO" }, new() { Name = "İstanbul", Short = "IST" }, new() { Name = "Пловдив", Short = "ПДВ" }, new() { Name = "Buenos Aires", Short = "BUE" }];
        s.Hidden.Add("cold");
    }

    private static Snapshot Ill(Snapshot s, DriveHealth how) => s with { Drives = [s.Drives[0], s.Drives[1] with { Life = 41 }, s.Drives[2] with { Health = how }, s.Drives[3]] };
    private static Snapshot Hot(Snapshot s) => s with { CpuTemperature = 98, CpuLoad = 94, CpuClock = 4100, CpuFan = 2310, CpuHistory = Rise(22, 94), TopCpu = [new("blender", 81), new("chrome", 5.8), new("Code", 4.1)] };
    private static Snapshot Warm(Snapshot s) => s with { CpuTemperature = 92, CpuLoad = 78, CpuClock = 4100, CpuFan = 2310, CpuHistory = Rise(22, 78), TopCpu = [new("blender", 64), new("chrome", 5.8), new("Code", 4.1)], Drives = [s.Drives[0], s.Drives[1], s.Drives[2] with { UsedPercent = 88, FreeBytes = 870L << 30 }, s.Drives[3]] };

    private static Snapshot Worst(Snapshot s)
    {
        const long G = 1L << 30;
        const double MB = 1 << 20;
        return s with
        {
            Machine = "DESKTOP-7K2Q9LM", Uptime = new TimeSpan(142, 17, 53, 0), CpuTemperature = 104, CpuLoad = 100, CpuClock = 5750, CpuFan = 12450, CpuHistory = Rise(22, 100), GpuTemperature = 98, GpuLoad = 100, GpuClock = 3120, GpuSecondName = "Hot spot", GpuSecondTemperature = 109, GpuHistory = Rise(22, 100),
            VideoUsed = (long)(23.6 * G), VideoTotal = 24 * G, MemoryUsed = (long)(121.4 * G), MemoryTotal = (long)(127.8 * G), TopCpu = [new("SearchProtocolHost", 88.4), new("Şükrü Muhasebe Pro", 10.2), new("Калкулатор за заеми", 1.1)],
            TopMemory = [new("Adobe Premiere Pro", 38.2 * G), new("Ableton Live 12 Suite", 22.6 * G), new("SearchProtocolHost", 12.4 * G)], Power = PowerParts.From(214, 187, 398, GpuKind.Separate), EnergyToday = 12.84, CoresPowerHistory = Step(20, 187, 1), GpuPowerHistory = Step(25, 398, 2), RestPowerHistory = Step(12, 27, 3),
            Adapters = [s.Adapters[0] with { Name = "vEthernet (Default Switch)", Address = "192.168.100.254", Down = 285.4 * MB, Up = 112.75 * MB, DownHistory = Wave(700 * MB, 400 * MB, 1), UpHistory = Wave(500 * MB, 300 * MB, 2) }, s.Adapters[1] with { Name = "Cisco AnyConnect Secure Mobility Client", Address = "172.116.200.254", Down = 118.2 * MB, Up = 96.45 * MB }],
            Drives = [s.Drives[0] with { UsedPercent = 100, FreeBytes = 812L << 20, Temperature = 71 }, s.Drives[1], s.Drives[2] with { UsedPercent = 97, FreeBytes = (long)(435.2 * G), Temperature = 48 }, new("F", "ARCHIVE", DriveKind.Hdd, 0, 14900 * G, 33, true, Busy(2, 17, 5)), s.Drives[3]],
        };
    }

    /// <summary>Every value that is not on a card by default.</summary>
    private static void Every(Settings s)
    {
        foreach (string id in (string[])["cpuclock", "cpufan", "gpufan", "gpuclock", "gpusoc"]) CardValues.Set(s, id, false);
        foreach (string id in (string[])["busiest", "cpumax", "vcore", "board", "gpumax", "gpumclk", "gpuvolt", "gpuvideo"]) CardValues.Set(s, id, true);
    }

    private static Snapshot Card(Snapshot s) => s with
    {
        GpuTemperature = 66, GpuLoad = 71, GpuClock = 2610, GpuSecondName = "Hot spot", GpuSecondTemperature = 79, GpuFan = 1640, GpuPower = 142, Power = PowerParts.From(58, 41, 142, GpuKind.Separate), GpuPowerHistory = Wave(142, 9, 1),
        CpuPower = 58, CoresPowerHistory = Wave(41, 5, 0), RestPowerHistory = Wave(17, 1, 2), Adapters = [s.Adapters[0]],
    };

    private static Snapshot Laptop(Snapshot s) => s with
    {
        Machine = "LAPTOP-3F8K", CpuTemperature = null, CpuFan = null, CpuClock = 2400, GpuTemperature = null, GpuClock = null, GpuSecondTemperature = null, GpuFan = null, VideoTotal = null, VideoUsed = 1229L << 20,
        Absent = new HashSet<string> { "cputemp", "cpufan", "cpupower", "gputemp", "gpuclock", "gpusoc", "gpufan", "gpupw", "power" }, Adapters = [s.Adapters[0] with { Id = "wifi", Name = "Wi-Fi", Address = "192.168.0.23" }],
        Drives = [s.Drives[0] with { UsedPercent = 63, FreeBytes = 176L << 30, Temperature = null, HasSensor = false }],
    };

    private static DriveInfoLine[] Eight(Snapshot s) =>
    [
        s.Drives[0], s.Drives[1], s.Drives[2], new("F", "GAMES", DriveKind.Ssd, 12, 1669L << 30, 41, true, Busy(6, 9, 2)), new("H", "PHOTOS", DriveKind.Hdd, 78, 1638L << 30, 36, true, Busy(2, 17, 5)),
        new("I", "FILMS", DriveKind.Hdd, 64, 5366L << 30, 34, true, Always(100)), new("J", "WORK", DriveKind.Ssd, 33, 622L << 30, 44, true, Always(0)), s.Drives[3],
    ];

    private static History Rise(double before, double after)
    {
        var h = new History();
        for (int i = 0; i < History.Length; i++) h.Add(Math.Min(100, i < 16 ? before + 4 * Math.Sin(i) : i < 20 ? before + (after - before) * (i - 15) / 5 : after + 2 * Math.Sin(i * 1.3)));
        return h;
    }

    private static History Gaps(double middle)
    {
        var h = new History();
        for (int i = 0; i < History.Length; i++) h.Add(i < 12 || i is > 30 and < 36 or 40 or 42 ? null : middle * (1 + 0.2 * Math.Sin(i * 0.7)));
        return h;
    }

    /// <summary>The font in all its sizes and weights, with Turkish and Cyrillic letters, in both ways Windows can draw them.</summary>
    private static void Letters()
    {
        foreach (string font in (string[])["Sofia Sans", "Segoe UI"])
            foreach (double scale in (double[])[1, 1.5])
            {
                string name = $"letters-{font.Replace(" ", "").ToLowerInvariant()}-{scale * 100:0}";
                if (!Wanted(name)) continue;
                var look = new Look(new Settings { Font = font }, 15);
                var all = new System.Windows.Controls.StackPanel { Background = look.Card, UseLayoutRounding = true };
                foreach (TextFormattingMode mode in (TextFormattingMode[])[TextFormattingMode.Display, TextFormattingMode.Ideal])
                    foreach ((double size, FontWeight weight) in ((double, FontWeight)[])[(13, FontWeights.Normal), (14, FontWeights.Normal), (15, FontWeights.Normal), (15, FontWeights.SemiBold), (24, FontWeights.Normal), (36, FontWeights.Light)])
                    {
                        var t = new System.Windows.Controls.TextBlock { Text = $"{size:0} 0123456789 1,12 %57 −18° İşlemci ğĞıİşŞçÇöÖüÜ Пловдив щъЖ ↓↑", FontFamily = look.Font, FontSize = size, FontWeight = weight, Foreground = look.Text, Margin = new Thickness(14, 4, 14, 0) };
                        TextOptions.SetTextFormattingMode(t, mode);
                        System.Windows.Documents.Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular);
                        all.Children.Add(t);
                    }
                Save(all, 900, 420, Path.Combine(folder, name + ".png"), scale);
            }
    }

    private static Snapshot Lost(Snapshot s) => s with { Sensors = FeedState.Missing, CpuTemperature = null, CpuClock = null, CpuPower = null, CpuFan = null, GpuLoad = null, GpuTemperature = null, GpuClock = null, GpuSecondTemperature = null, VideoUsed = null, Drives = [.. s.Drives.Select(d => d with { Temperature = null })] };
    private static Snapshot NoVpn(Snapshot s) => s with { Adapters = [.. s.Adapters.Select(a => a.Id == "vpn" ? a with { Exists = true, Connected = false, Down = null, Up = null, Address = null } : a)] };

    private static void Draw(string name, Action<Settings> change, Func<Snapshot, Snapshot> values, double fontSize = 15, bool openList = false, double lasting = 6, WeatherService.State? weather = null, Func<Snapshot, Snapshot>? before = null, double tallest = 1368)
    {
        if (!Wanted(name)) return;
        Settings settings = Settings.FromJson(null);
        (settings.Language, settings.VpnUsed) = ("tr", true);
        settings.Cities = [new() { Name = "Londra", Short = "LON", Latitude = 51.5, Longitude = -0.1, TimeZone = "Europe/London" }, new() { Name = "New York", Short = "NYC", Latitude = 40.7143, Longitude = -74.006, TimeZone = "America/New_York" }];
        change(settings);
        if (settings.Language == "en" && settings.Cities[0].Name == "Londra") settings.Cities[0].Name = "London";
        CultureInfo.CurrentCulture = new CultureInfo(settings.Language == "tr" ? "tr-TR" : "en-US");
        Texts.Language = settings.Language;
        Snapshot data = values(Sample());
        var assessor = new Assessor();
        Snapshot first = before?.Invoke(data) ?? data;
        assessor.Assess(first, settings, TimeSpan.Zero);
        assessor.Assess(first, settings, TimeSpan.FromSeconds(6));
        Assessment state = assessor.Assess(data, settings, TimeSpan.FromSeconds(lasting));
        WeatherService.State report = weather ?? new WeatherService.State(Weather(settings.Shows("cold")), false);
        PanelView? view = null;
        void Again() => view!.Show(data, state);
        view = new PanelView(settings, new PanelActions((_, _, _) => { }, () => { }, () => { }, () => { }, () => { }, () => { }, _ => { }, Again), _ => report);
        view.Apply(settings, fontSize, 384, tallest);
        view.Show(data, state);
        if (openList) { typeof(PanelView).GetField("issuesOpen", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(view, true); view.Show(data, state); }
        sizes.Add($"{name}: {view.Width} x {view.WantedHeight}, without [{view.Without}]{(view.WantedHeight > tallest ? ", SCROLLS" : "")}");
        var page = new Border2(view.Root, view.Width, Math.Min(tallest, view.WantedHeight));
        Save(page, view.Width + 40, page.Height + 40, Path.Combine(folder, name + ".png"));
    }

    private sealed class Border2 : System.Windows.Controls.Border
    {
        public Border2(FrameworkElement panel, double width, double height)
        {
            Background = Look.Make("#56707a");
            Padding = new Thickness(20);
            Height = height;
            panel.Width = width;
            panel.Height = height;
            Child = panel;
        }
    }

    public static void Save(FrameworkElement e, double width, double height, string file, double scale = 1.5)
    {
        e.Height = height;
        e.Width = width;
        e.Measure(new Size(width, height));
        e.Arrange(new Rect(0, 0, width, height));
        e.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)(width * scale), (int)(height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(e);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using FileStream f = File.Create(file);
        png.Save(f);
    }

    /// <summary>An hour in 180 steps: calm, then work from one step to another. Between the last two the PC slept.</summary>
    private static Hour Past(double? calm, double? warm, double load, int a, int z, int sleep = -1, int awake = -1, int from = 0)
    {
        var hour = new Hour();
        var r = new Random(7);
        double? heat = calm;
        double use = 16;
        var start = new DateTime(2027, 1, 5, 8, 41, 10, DateTimeKind.Local).ToUniversalTime();
        for (int i = 0; i <= 180; i++)
        {
            bool work = i > a && i < z;
            use += ((work ? load : 16) - use) * 0.35 + (r.NextDouble() - 0.5) * (work ? 14 : 9);
            heat += ((work ? warm : calm) - heat) * 0.09 + (r.NextDouble() - 0.5) * 1.6;
            if (i < from || (i >= sleep && i < awake)) continue;
            for (int half = 0; half < 2; half++) hour.Add(heat, Math.Clamp(use, 2, 100), start.AddSeconds(i * 20 + half * 10), "sample");
        }
        return hour;
    }

    private static IReadOnlyList<(DateOnly, double?, double)> Week(params double?[] energy) => [.. energy.Select((e, i) => (new DateOnly(2027, 1, 5).AddDays(i - 6), e, e is null ? 0 : 32_000.0))];

    private static History Always(double value)
    {
        var h = new History();
        for (int i = 0; i < History.Length; i++) h.Add(value);
        return h;
    }

    private static History Step(double before, double after, double seed)
    {
        var h = new History();
        for (int i = 0; i < History.Length; i++) h.Add((i < 22 ? before : after) * (1 + 0.06 * Math.Sin(i * 0.9 + seed)));
        return h;
    }

    private static History Wave(double middle, double swing, double seed)
    {
        var h = new History();
        for (int i = 0; i < History.Length; i++) h.Add(Math.Max(0.5, middle + swing * Math.Sin(i * 0.55 + seed) + swing * 0.8 * Math.Sin(i * 1.7 + seed)));
        return h;
    }

    private static History Busy(double low, int every, int seed)
    {
        var h = new History();
        var r = new Random(seed);
        for (int i = 0; i < History.Length; i++) h.Add(i % every < 2 ? 25 + r.Next(60) : r.NextDouble() * low);
        return h;
    }

    /// <summary>Short download peaks of a video stream.</summary>
    private static History Bursts(double peak)
    {
        var h = new History();
        for (int i = 0; i < History.Length; i++) h.Add((i % 7 == 4 ? peak * (0.7 + 0.3 * Math.Sin(i)) : 0.08) * (1 << 20));
        return h;
    }

    private static Snapshot Sample()
    {
        const double MB = 1 << 20;
        AdapterInfo Nic(string id, string address, double down, double up) => new(id, id switch { "eth" => "Ethernet", "vpn" => "VPN", "ts" => "Tailscale", _ => "WSL" }, true, true, address, down * MB, up * MB, 2_500_000_000, Wave(down * MB, down * 0.35 * MB, 1), Wave(up * MB, up * 0.35 * MB, 2));
        return new Snapshot
        {
            Now = new DateTime(2027, 1, 5, 9, 41, 16), Machine = Texts.Language == "tr" ? "BİLGİSAYARIM" : "MY-PC", Uptime = new TimeSpan(1, 6, 20, 0), Sensors = FeedState.Live,
            CpuHour = Past(62, 74, 48, 80, 120), GpuHour = Past(54, 63, 30, 80, 120),
            SecondSensorDisk = "Example SSD 1TB", CpuName = "Ryzen 7 9700X", GpuName = "Example Graphics",
            CpuLoad = 18, CpuTemperature = 64, CpuClock = 4650, CpuPower = 34, Power = PowerParts.From(34, 19, 4, GpuKind.Integrated), GpuPower = 4, EnergyToday = 0.31, EnergySeconds = 31_000, EnergyWeek = Week(0.42, 0.35, 0.51, 0.78, 0.66, 0.39, 0.31), ChipPowerHistory = Wave(34, 4, 0), CoresPowerHistory = Wave(18, 3, 0), GpuPowerHistory = Wave(4, 1.2, 1), RestPowerHistory = Wave(11, 0.8, 2), CpuFan = 1450, GpuLoad = 26, GpuTemperature = 58, GpuClock = 2100, GpuSecondTemperature = 67, GpuFan = 1180,
            MemoryUsed = 18200L << 20, MemoryTotal = 32100L << 20, VideoUsed = 4700L << 20, VideoTotal = 8192L << 20, CpuHistory = Wave(22, 8, 0), GpuHistory = Wave(28, 7, 1),
            TopCpu = [new("chrome", 5.8), new("Code", 4.1), new("explorer", 1.2)], TopMemory = [new("chrome", 4.4 * (1L << 30)), new("Code", 2.6 * (1L << 30)), new("explorer", 0.4 * (1L << 30))],
            Adapters = [Nic("eth", "192.168.0.20", 1.12, 2.31), Nic("vpn", "10.8.0.2", 1.08, 2.24), Nic("ts", "100.64.0.1", 0, 0), Nic("wsl", "172.16.0.1", 0, 0)],
            Drives = [new("C", "SYSTEM", DriveKind.Ssd, 41, 1100L << 30, 38, true, Busy(6, 9, 2)) { Health = DriveHealth.Good, Life = 98, Unit = "c" }, new("D", "DATA", DriveKind.Ssd, 58, 391L << 30, 35, true, Busy(18, 4, 1)) { Health = DriveHealth.Good, Life = 99, Unit = "d" }, new("E", "BACKUP", DriveKind.Hdd, 72, 2080L << 30, 33, true, Busy(2, 17, 5)) { Health = DriveHealth.Good, Unit = "e" }, new("G", "Google Drive", DriveKind.Cloud, 24, 76L << 30, null)],
            Details = PanelView.DetailRows.ToDictionary(r => r.Id, r => (string?)(r.Id switch { "extip" => null, "vcore" => "1.208 V", "gpu2" => "67°", "gpudyn" => "1.2 GB", "free" => "13.5 GB", "virt" => Format.Percent(66), "mclk" => "2800 MHz", "mspd" => "DDR5, 5600 MT/s", "memmods" => "2 × 16 GB", "threads" => "8 / 16", "busiest" => Format.Percent(63) + " · " + 4.92.ToString("0.00") + " GHz", "cpumax" => "81° · 08:52", "gpumax" => "69° · 08:55", "gpuvideo" => Format.Percent(12), "gpumclk" => "2400 MHz", "gpuvolt" => "0.950 V", "driver" => new DateOnly(2026, 12, 1).ToString("d"), "tim" => "46-45-45-90", "ratio" => "84:3", "link" => "2500 Mbps", "vpnip" => "10.8.0.2", "mult" => "46.5x", "fsb" => "100 MHz", "vid" => "1.250 V", "own" => Format.Percent2(0.12) + " · 45 MB", "ownsvc" => Format.Percent2(0.01) + " · 8 MB", _ => "42°" })),
        };
    }

    private static WeatherReport Weather(bool mild = true)
    {
        var first = DateOnly.FromDateTime(DateTime.Now.AddHours(-12));
        Sky[] sky = [Sky.Part, Sky.Snow, Sky.Sun, Sky.Rain, Sky.Cloud, Sky.Thunder, Sky.Fog];
        DateTimeOffset at = new(2027, 1, 5, 9, 30, 0, DateTimeOffset.Now.Offset);
        return mild ? new WeatherReport(at, 5.2, 3.7, 78, 9, 1, Sky.Part, false, new TimeOnly(16, 8), [.. sky.Select((s, i) => new DayForecast(first.AddDays(i), s, 7 - i, 1 - i))])
            : new WeatherReport(at, -18, -27, 100, 112, 138, Sky.Thunder, true, new TimeOnly(16, 8), [.. sky.Reverse().Select((s, i) => new DayForecast(first.AddDays(i), s, i == 3 ? 38 : -12 + i, -24 + i))]);
    }
}
