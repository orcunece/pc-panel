using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PcPanel.Core;
using PcPanel.Desktop;

namespace PcPanel;

/// <summary>Draws the panel with sample values into picture files: PcPanel.exe --pictures FOLDER.</summary>
internal static class Demo
{
    private static string folder = ".";

    public static void Run(string target)
    {
        folder = target;
        Directory.CreateDirectory(folder);
        CultureInfo.CurrentCulture = new CultureInfo("en-US");
        _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown, Resources = Styles.Load() };
        Draw("1-normal", _ => { }, s => s);
        Draw("2-hot", _ => { }, s => s with { CpuTemperature = 98, GpuTemperature = 84 });
        Draw("3-all-off", _ => { }, s => Lost(NoVpn(s)));
        Draw("4-list-open", _ => { }, s => Lost(NoVpn(s)), openList: true);
        Draw("5-light-full-5days", s => { Theme(s, "Daylight"); s.ForecastDays = 5; }, s => s with { Drives = [s.Drives[0], s.Drives[1] with { UsedPercent = 91, FreeBytes = 147L << 30 }, s.Drives[2] with { UsedPercent = 97, FreeBytes = 218L << 30 }, s.Drives[3]] });
        Draw("6-details-turkish", s => { s.DetailsOpen = true; s.Language = "tr"; }, s => s);
        Draw("15-graphics-load", _ => { }, s => s with { GpuLoad = 97, GpuPower = 28, Power = PowerParts.From(64, 16, 28, GpuKind.Integrated), CoresPowerHistory = Step(16, 16, 1), GpuPowerHistory = Step(1, 28, 2), RestPowerHistory = Step(10, 20, 3) });
        Draw("16-without-aida-turkish", s => s.Language = "tr", s => s with { CpuTemperature = null, CpuFan = null, Absent = new HashSet<string> { "cputemp", "cpufan" }, Drives = [s.Drives[0], s.Drives[1] with { Temperature = null, HasSensor = false }, s.Drives[2] with { Temperature = null, HasSensor = false }, s.Drives[3]] });
        Draw("17-own-card", s => Theme(s, "Daylight"), s => s with { GpuPower = 210, Power = PowerParts.From(62, 45, 210, GpuKind.Separate), CoresPowerHistory = Step(20, 45, 1), GpuPowerHistory = Step(25, 210, 2), RestPowerHistory = Step(12, 17, 3) });
        Draw("18-chip-only", _ => { }, s => s with { Power = PowerParts.From(34, null, null, GpuKind.Integrated), GpuPower = null, Absent = new HashSet<string> { "pwcores", "pwgpu", "pwrest", "gpupw" } });
        Draw("19-new-version", _ => { }, s => s with { NewVersion = "9.0.0" });
        Draw("7-large-font", s => s.GraphStyle = GraphStyle.Bars, s => s, fontSize: 20);
        foreach ((string page, string[] open) in ((string, string[])[])[("Appearance", []), ("Show and hide", ["cpu", "net"]), ("Weather", []), ("Warnings", []), ("General", [])])
        {
            var window = new PanelWindow(Settings.FromJson(null));
            window.Collector.UseSample([new("C", "SYSTEM", DriveKind.Ssd, 100, 72), new("D", "DATA", DriveKind.Ssd, 100, 34), new("E", "BACKUP", DriveKind.Hdd, 100, 64), new("G", "Google Drive", DriveKind.Cloud, 100, 83)], ["Example NVMe 2TB", "Example SSD 1TB", "Example HDD 8TB"], ["Bluetooth Network Connection", "Ethernet", "ProtonVPN", "Tailscale", "Wi-Fi 2"]);
            window.Settings.VpnAdapter = page == "General" ? "ProtonVPN" : "";
            window.Settings.Cities.Add(new City { Name = "New York", Short = "NYC" });
            foreach ((string letter, string disk) in ((string, string)[])[("C", "Example NVMe 2TB"), ("D", "Example SSD 1TB"), ("E", "Example HDD 8TB"), ("G", "")]) window.Settings.DriveSensors[letter] = disk;
            var settings = new SettingsWindow(window);
            Save(settings.Picture(page, open), 744, page == "General" ? 1300 : 900, Path.Combine(folder, "s-" + page.Replace(' ', '-').ToLowerInvariant() + ".png"), 1);
            settings.Close();
            window.Close();
        }
        Sensors("not-installed", "en", (false, false, null));
        Sensors("not-installed-turkish", "tr", (false, false, null));
        Sensors("no-values", "en", (true, false, null));
        Sensors("no-driver-turkish", "tr", (true, true, null));
        Welcome("welcome", "en", null);
        Welcome("welcome-turkish", "tr", new City { Name = "London" });
        Menu();
        Draw("10-download-peaks", _ => { }, s => s with { Adapters = [.. s.Adapters.Select(a => a.Id is "eth" or "vpn" ? a with { Down = 94_000, Up = 1_130_000, DownHistory = Bursts(8.4), UpHistory = Wave(1_100_000, 250_000, 3) } : a)] });
        Draw("11-laptop", _ => { }, s => s with { Adapters = [s.Adapters[0] with { Connected = false }, s.Adapters[1] with { Name = "VPN", Exists = false, Connected = false }, s.Adapters[0] with { Id = "wifi", Name = "Wi-Fi", Address = "192.168.0.23" }] });
        Draw("12-size-unknown", _ => { }, s => s with { VideoTotal = null });
        Draw("13-five-drives-turkish", s => s.Language = "tr", s => s with { Drives = [.. s.Drives, new("H", "PHOTOS", DriveKind.Hdd, 12, 900L << 30, 30, true, Busy(3, 8, 7)), new("I", "GAMES", DriveKind.Ssd, 60, 300L << 30, 41, true, Always(100))] });
        Draw("14-four-drives", _ => { }, s => s with { Drives = [.. s.Drives, new("H", "PHOTOS", DriveKind.Hdd, 12, 900L << 30, 30, true, Always(100))] });
        Draw("9-large-details", s => s.DetailsOpen = true, s => s, fontSize: 20);
        Draw("8-graphite-low-opacity", s => { Theme(s, "Graphite"); s.Opacity = 75; s.GraphStyle = GraphStyle.Line; s.Icons = false; }, s => s);
    }

    /// <summary>The settings page with one state of the sensor service, and a newer version in the bar below.</summary>
    private static void Sensors(string name, string language, (bool, bool, string?) state)
    {
        Texts.Language = language;
        var window = new PanelWindow(Settings.FromJson(null));
        window.Settings.Language = language;
        window.Collector.UseSample([], [], ["Ethernet"]);
        window.Collector.SampleService = state;
        window.Updates.Newer = "9.0.0";
        // After reading this PC the page knows that there is no AIDA64.
        if (language == "tr") window.ReadNow();
        var settings = new SettingsWindow(window);
        Save(settings.Picture("General"), 744, 860, Path.Combine(folder, "s-sensors-" + name + ".png"), 1);
        settings.Close();
        window.Close();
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
        foreach (string t in (string[])["No temperature", "Example SSD 1TB", "Example NVMe 2TB", "Example HDD 8TB"]) combo.Items.Add(new System.Windows.Controls.ComboBoxItem { Content = t });
        combo.SelectedIndex = 2;
        Save(combo, 236, 34, Path.Combine(folder, "list-closed.png"));
        var popup = (System.Windows.Controls.Primitives.Popup)combo.Template.FindName("PART_Popup", combo);
        var drop = (FrameworkElement)popup.Child;
        popup.Child = null;
        Save(drop, 236, 156, Path.Combine(folder, "list-open.png"));
    }

    private static void Theme(Settings s, string name) => (s.Theme, s.Background, s.Colors) = (name, Themes.Get(name).Panel, new(Themes.Get(name).Colors));
    private static Snapshot Lost(Snapshot s) => s with { Sensors = FeedState.Missing, CpuTemperature = null, CpuClock = null, CpuPower = null, CpuFan = null, GpuLoad = null, GpuTemperature = null, GpuClock = null, GpuSecondTemperature = null, VideoUsed = null, Drives = [.. s.Drives.Select(d => d with { Temperature = null })] };
    private static Snapshot NoVpn(Snapshot s) => s with { Adapters = [.. s.Adapters.Select(a => a.Id == "vpn" ? a with { Exists = true, Connected = false, Down = null, Up = null, Address = null } : a)] };

    private static void Draw(string name, Action<Settings> change, Func<Snapshot, Snapshot> values, double fontSize = 14, bool openList = false)
    {
        Settings settings = Settings.FromJson(null);
        settings.Cities.Add(new City { Name = "New York", Short = "NYC", Latitude = 40.7143, Longitude = -74.006, TimeZone = "America/New_York" });
        change(settings);
        Snapshot data = values(Sample());
        var assessor = new Assessor();
        assessor.Assess(data, settings, TimeSpan.Zero);
        Assessment state = assessor.Assess(data, settings, TimeSpan.FromSeconds(6));
        PanelView? view = null;
        void Again() => view!.Show(data, state);
        view = new PanelView(settings, new PanelActions(() => { }, () => { }, () => { }, () => { }, () => { }, _ => { }, _ => { }, () => { }, Again), _ => new WeatherService.State(Weather(), false));
        view.Apply(settings, fontSize, 372, 1368);
        view.Show(data, state);
        if (openList) { typeof(PanelView).GetField("issuesOpen", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(view, true); view.Show(data, state); }
        var page = new Border2(view.Root, view.Width, Math.Min(1368, view.WantedHeight));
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
        AdapterInfo Nic(string id, string address, double down, double up) => new(id, id switch { "eth" => "Ethernet", "vpn" => "ProtonVPN", "ts" => "Tailscale", _ => "WSL" }, true, true, address, down * MB, up * MB, 2_500_000_000, Wave(down * MB, down * 0.35 * MB, 1), Wave(up * MB, up * 0.35 * MB, 2));
        return new Snapshot
        {
            Now = new DateTime(2027, 1, 5, 9, 41, 16), Machine = "MY-PC", Uptime = new TimeSpan(1, 6, 20, 0), Sensors = FeedState.Live,
            SecondSensorDisk = "Example SSD 1TB",
            CpuLoad = 18, CpuTemperature = 64, CpuClock = 4650, CpuPower = 34, Power = PowerParts.From(34, 19, 4, GpuKind.Integrated), GpuPower = 4, EnergyToday = 0.31, EnergySeconds = 31_000, ChipPowerHistory = Wave(34, 4, 0), CoresPowerHistory = Wave(18, 3, 0), GpuPowerHistory = Wave(4, 1.2, 1), RestPowerHistory = Wave(11, 0.8, 2), CpuFan = 1450, GpuLoad = 26, GpuTemperature = 58, GpuClock = 2100, GpuSecondTemperature = 67,
            MemoryUsed = 18200L << 20, MemoryTotal = 32100L << 20, VideoUsed = 4700L << 20, VideoTotal = 8192L << 20, CpuHistory = Wave(22, 8, 0), GpuHistory = Wave(28, 7, 1),
            TopCpu = [new("chrome", 5.8), new("Code", 4.1), new("explorer", 1.2)], TopMemory = [new("chrome", 4.4 * (1L << 30)), new("Code", 2.6 * (1L << 30)), new("explorer", 0.4 * (1L << 30))],
            Adapters = [Nic("eth", "192.168.0.20", 1.12, 2.31), Nic("vpn", "10.8.0.2", 1.08, 2.24), Nic("ts", "100.64.0.1", 0, 0), Nic("wsl", "172.16.0.1", 0, 0)],
            Drives = [new("C", "SYSTEM", DriveKind.Ssd, 41, 1100L << 30, 38, true, Busy(6, 9, 2)), new("D", "DATA", DriveKind.Ssd, 58, 391L << 30, 35, true, Busy(18, 4, 1)), new("E", "BACKUP", DriveKind.Hdd, 72, 2080L << 30, 33, true, Busy(2, 17, 5)), new("G", "Google Drive", DriveKind.Cloud, 24, 76L << 30, null)],
            Details = PanelView.DetailRows.ToDictionary(r => r.Id, r => (string?)(r.Id == "extip" ? null : "42")),
        };
    }

    private static WeatherReport Weather()
    {
        var first = DateOnly.FromDateTime(DateTime.Now.AddHours(-12));
        Sky[] sky = [Sky.Part, Sky.Snow, Sky.Sun, Sky.Rain, Sky.Thunder, Sky.Fog, Sky.Cloud];
        return new WeatherReport(new DateTimeOffset(2027, 1, 5, 9, 30, 0, DateTimeOffset.Now.Offset), 5.2, 3.7, 78, 9, 1, Sky.Part, false, new TimeOnly(16, 8), [.. sky.Select((s, i) => new DayForecast(first.AddDays(i), s, 7 - i, 1 - i))]);
    }
}
