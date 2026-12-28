using System.Text.Json;
using PcPanel.Core;
using Xunit;
using static PcPanel.Core.WindowKind;

public class PlacementTests
{
    static readonly PixelRect Monitor = new(0, 0, 3440, 1392), Tv = new(0, 0, 3840, 2088);

    [Fact]
    public void Monitor_at_100_percent() =>
        Assert.Equal(new PixelRect(3056, 12, 3428, 1221), Placement.Compute(Monitor, 1.0, 372, 1209, 12, ScreenEdge.Right));

    [Fact]
    public void Tv_at_150_percent_has_the_same_layout_in_larger_pixels() =>
        Assert.Equal(new PixelRect(3264, 18, 3822, 1832), Placement.Compute(Tv, 1.5, 372, 1209, 12, ScreenEdge.Right));

    [Fact]
    public void Both_displays_offer_the_same_height() =>
        Assert.Equal(Placement.MaxHeight(Monitor, 1.0, 12), Placement.MaxHeight(Tv, 1.5, 12), 3);

    [Fact]
    public void Too_tall_is_cut_to_the_work_area() =>
        Assert.Equal(1392 - 12, Placement.Compute(Monitor, 1.0, 372, 5000, 12, ScreenEdge.Right).Bottom);

    [Fact]
    public void Left_edge_and_a_display_left_of_the_main_one() =>
        Assert.Equal(-1908, Placement.Compute(new(-1920, 0, 0, 1040), 1.0, 372, 900, 12, ScreenEdge.Left).Left);
}

public class DesktopOrderTests
{
    [Fact] public void Normal_order_needs_nothing() => Assert.Equal(OrderAction.None, DesktopOrder.Decide([App, App, Panel, Desktop]));
    [Fact] public void Show_desktop_covers_the_panel() => Assert.Equal(OrderAction.LiftOverDesktop, DesktopOrder.Decide([Desktop, App, Panel]));
    [Fact] public void Windows_came_back_under_the_panel() => Assert.Equal(OrderAction.SendBehindApps, DesktopOrder.Decide([App, Panel, App, Desktop]));
    [Fact] public void After_show_desktop_windows_stay_under_the_desktop() => Assert.Equal(OrderAction.None, DesktopOrder.Decide([Panel, Desktop, App, App]));
    [Fact] public void Hidden_and_tool_windows_do_not_count() => Assert.Equal(OrderAction.None, DesktopOrder.Decide([App, Panel, Ignored, Ignored, Desktop]));
    [Fact] public void No_desktop_while_explorer_restarts() => Assert.Equal(OrderAction.SendBehindApps, DesktopOrder.Decide([Panel, App]));
    [Fact] public void No_panel_yet() => Assert.Equal(OrderAction.None, DesktopOrder.Decide([App, Desktop]));
}

public class FreshnessTests
{
    static TimeSpan S(double s) => TimeSpan.FromSeconds(s);
    readonly Freshness f = new(S(5));

    [Fact]
    public void Moving_clock_is_live()
    {
        f.Update("18:28:58", S(0));
        Assert.Equal(FeedState.Live, f.Update("18:28:59", S(1)));
    }

    [Fact]
    public void Leftover_value_after_a_crash_is_never_live()
    {
        for (int i = 0; i < 20; i++) Assert.Equal(FeedState.Stale, f.Update("18:28:58", S(i)));
    }

    [Fact]
    public void Frozen_clock_becomes_stale_after_the_limit_and_recovers()
    {
        f.Update("1", S(0)); f.Update("2", S(1));
        Assert.Equal(FeedState.Live, f.Update("2", S(5.9)));
        Assert.Equal(FeedState.Stale, f.Update("2", S(6.1)));
        Assert.Equal(FeedState.Live, f.Update("3", S(7)));
    }

    [Fact]
    public void After_sleep_one_new_value_is_not_enough()
    {
        f.Update("1", S(0)); f.Update("2", S(1));
        Assert.Equal(FeedState.Stale, f.Update("3", S(3600)));
        Assert.Equal(FeedState.Stale, f.Update("3", S(3601)));
        Assert.Equal(FeedState.Live, f.Update("4", S(3602)));
    }

    [Fact]
    public void Updates_as_measured_never_flicker()
    {
        // Arrival times of new AIDA64 values, read once per second as the panel does.
        double[] arrivals = [0.1, 4.3, 9.6, 14.6, 20.2, 25.8, 31.0];
        var feed = new Freshness(Freshness.AidaLimit);
        for (int second = 0; second <= 45; second++)
        {
            FeedState state = feed.Update(arrivals.Count(x => x <= second).ToString(), S(second));
            if (second >= 5) Assert.Equal(FeedState.Live, state);
        }
        Assert.Equal(FeedState.Stale, feed.Update(arrivals.Length.ToString(), S(48)));
    }

    [Fact]
    public void Closed_program_is_missing()
    {
        f.Update("1", S(0)); f.Update("2", S(1));
        Assert.Equal(FeedState.Missing, f.Update(null, S(2)));
        Assert.Equal(FeedState.Stale, f.Update("9", S(3)));
    }
}

public class RateMeterTests
{
    static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    [Fact]
    public void Uses_the_real_elapsed_time()
    {
        var m = new RateMeter();
        Assert.Null(m.Update(1000, S(0)));
        Assert.Equal(500, m.Update(2000, S(2)));
    }

    [Fact]
    public void Reset_counter_missing_adapter_and_sleep_give_no_false_peak()
    {
        var m = new RateMeter();
        m.Update(5000, S(0));
        Assert.Null(m.Update(100, S(1)));
        Assert.Null(m.Update(null, S(2)));
        Assert.Null(m.Update(900_000, S(3)));
        Assert.Null(m.Update(9_000_000, S(3600)));
        Assert.Equal(1000, m.Update(9_001_000, S(3601)));
    }
}

public class ColorTests
{
    static double Contrast(string a, string b) => Rgb.Parse(a).Contrast(Rgb.Parse(b));

    static void Readable(Theme t)
    {
        foreach (string back in new[] { t.Card, t.Ground })
        {
            Assert.True(Contrast(t.Ink, back) >= 7, $"{t.Name} text on {back}");
            Assert.True(Contrast(t.Dim, back) >= 4.4, $"{t.Name} quiet text on {back}");
        }
        foreach (string color in new[] { t.Yellow, t.Red, t.Down, t.Up }) Assert.True(Contrast(color, t.Card) >= 4, $"{t.Name} {color}");
        Assert.True(Contrast(t.YellowInk, t.YellowBack) >= 7);
        Assert.True(Contrast(t.RedInk, t.RedBack) >= 4.5);
    }

    [Fact]
    public void Every_theme_is_readable() { foreach (string name in Themes.Names) Readable(Themes.Get(name)); }

    [Theory]
    [InlineData("#221d33")] [InlineData("#f3f5f8")] [InlineData("#ffffff")] [InlineData("#000000")] [InlineData("#0d3b2e")] [InlineData("#f5e6c8")]
    public void An_own_ground_stays_readable(string ground)
    {
        foreach (string name in Themes.Names)
        {
            Theme t = Themes.Get(name).On(ground);
            Assert.Equal((name, ground), (t.Name, t.Ground));
            Readable(t);
        }
    }

    [Theory]
    [InlineData("")] [InlineData("#221d33")] [InlineData("#f3f5f8")] [InlineData("#ffffff")] [InlineData("#000000")] [InlineData("#0d3b2e")] [InlineData("#f5e6c8")] [InlineData("#777777")] [InlineData("#8a8a8a")] [InlineData("#5f6a70")]
    public void The_settings_are_readable_in_every_theme(string ground)
    {
        foreach (string name in Themes.Names)
        {
            Skin s = Skin.Of(Themes.Get(name).On(ground));
            void Needs(double least, Rgb a, Rgb b, string what) => Assert.True(a.Contrast(b) >= least, $"{name} {ground} {what}: {a} on {b} {a.Contrast(b):0.0}");
            foreach (Rgb back in new[] { s.Rail, s.Back, s.Field, s.Picked }) { Needs(7, s.Ink, back, "text"); Needs(4.4, s.Dim, back, "quiet text"); }
            Needs(4.5, s.OnInk, s.On, "chosen"); Needs(3, s.On, s.Back, "switch"); Needs(3, s.Edge, s.Back, "edge"); Needs(3, s.Edge, s.Field, "edge of a field");
        }
    }

    [Fact] public void The_settings_use_the_color_of_the_theme() => Assert.Equal(("#ff9238", "#f1f3f3", "#2a3033"), (Skin.Of(Themes.Get("Anthracite")).On.ToString(), Skin.Of(Themes.Get("Graphite")).On.ToString(), Skin.Of(Themes.Get("Daylight")).On.ToString()));

    [Fact] public void The_ground_of_the_theme_changes_nothing() => Assert.Equal(Themes.Get("Dusk"), Themes.Get("Dusk").On("#1f1926"));
    [Fact] public void Without_an_own_ground_nothing_changes() => Assert.Equal(Themes.Get("Daylight"), Themes.Get("Daylight").On(""));
    [Fact] public void Good_color_stays_unchanged() => Assert.Equal("#c5b0ff", Rgb.Parse("#c5b0ff").ReadableOn(Rgb.Parse("#221d33"), 4.5).ToString());
}

public class SettingsTests
{
    [Fact]
    public void Survives_saving_and_loading()
    {
        var s = new Settings { Theme = "Anthracite", GraphStyle = GraphStyle.Solid, Opacity = 80, Fahrenheit = true };
        s.Hidden.Add("cpugraph"); Settings.Move(s.Order, 2, 0); s.SizeFor("3840x2160").FontSize = 18; s.DriveKinds["E"] = DriveKind.Hdd;
        Settings t = Settings.FromJson(s.ToJson());
        Assert.Equal(s.ToJson(), t.ToJson());
        Assert.Equal("gpu", t.Order[0]);
        Assert.Equal(18, t.SizeFor("3840x2160").FontSize);
        Assert.Equal(15, t.SizeFor("3440x1440").FontSize);
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("{broken")] [InlineData("null")] [InlineData("[]")]
    [InlineData("""{"Displays":{"all":null},"DriveSensors":{"C":null},"Cities":[null,{"Name":"X","Short":null,"TimeZone":null}],"Limits":{"cpu":null},"Colors":null,"Hidden":null}""")]
    [InlineData("""{"Theme":"Gone","Colors":{"cpu":"red"},"Background":"x","Order":["cpu","cpu","nope"],"Cities":[],"Limits":{"cpu":{"Amber":120,"Red":5}},"Opacity":3}""")]
    public void Damaged_files_give_usable_settings(string? json)
    {
        Settings s = Settings.FromJson(json);
        Assert.Equal(Settings.SectionIds.Length, s.Order.Count);
        Assert.NotEmpty(s.Cities);
        Assert.All(s.Colors.Values, c => Assert.True(Rgb.TryParse(c, out _)));
        Assert.All(s.Limits.Values, l => Assert.True(l.Amber < l.Red));
        Assert.True(s.Opacity >= Settings.LeastOpacity);
    }

    [Theory]
    [InlineData("cpu", false, 95, 95, 97)] [InlineData("cpu", false, 99, 96, 97)] [InlineData("cpu", false, 3, 20, 97)] [InlineData("cpu", true, 60, 90, 91)] [InlineData("cpu", true, 400, 90, 110)] [InlineData("full", true, 400, 85, 100)]
    public void Yellow_limit_stays_below_red(string key, bool red, int value, int amber, int end)
    {
        var s = new Settings();
        s.SetLimit(key, red, value);
        Assert.Equal((amber, end), (s.Limits[key].Amber, s.Limits[key].Red));
        Assert.Equal((amber, end), (s.Clone().Limits[key].Amber, s.Clone().Limits[key].Red));
    }

    [Theory] [InlineData(40, 50)] [InlineData(50, 50)] [InlineData(94, 94)]
    public void Background_can_be_half_see_through(int saved, int read) => Assert.Equal(read, Settings.FromJson($$"""{"Look":2,"Opacity":{{saved}}}""").Opacity);

    [Fact]
    public void Dragging_down_and_up()
    {
        List<string> l = ["a", "b", "c", "d"];
        Assert.True(Settings.Move(l, 0, 2)); Assert.Equal("bcad", string.Concat(l));
        Assert.True(Settings.Move(l, 3, 0)); Assert.Equal("dbca", string.Concat(l));
        Assert.False(Settings.Move(l, 0, 9));
    }

    // As 0.6.0 wrote it, with what a person had changed.
    const string Old = """{"Theme":"Pine","Colors":{"cpu":"#c5b0ff","down":"#6fcfff","up":"#ff00ff"},"Background":"#12302C","GraphHeight":34,"Opacity":75,"Spacing":13,"Corner":14,"Font":"Segoe UI","GraphStyle":"Bars","TooTall":"Scroll","ForecastDays":3,"DetailsOpen":true,"Cities":[{"Name":"Paris","Short":"PAR","Latitude":48.8,"Longitude":2.3,"TimeZone":"Europe/Paris"}],"Hidden":["extip","nic:ts"],"Order":["weather","cpu","mem","gpu","power","net","disk","more"],"Displays":{"3840x2160":{"FontSize":14,"Width":372,"Top":30},"3440x1440":{"FontSize":18,"Width":420,"Top":12}}}""";

    [Fact]
    public void Old_file_opens_in_the_new_look()
    {
        Settings s = Settings.FromJson(Old);
        Assert.Equal(("Anthracite", "", GraphStyle.Solid, 48, 8, 18, "Sofia Sans"), (s.Theme, s.Background, s.GraphStyle, s.GraphHeight, s.Spacing, s.Corner, s.Font));
        Assert.Equal(["up"], s.Colors.Keys);
        Assert.Equal((15.0, 384.0, 30.0), (s.SizeFor("3840x2160").FontSize, s.SizeFor("3840x2160").Width, s.SizeFor("3840x2160").Top));
        Assert.Equal((18.0, 420.0), (s.SizeFor("3440x1440").FontSize, s.SizeFor("3440x1440").Width));
        // Everything else stays as the person had it.
        Assert.Equal((75, WhenTooTall.Scroll, 3, "Paris"), (s.Opacity, s.TooTall, s.ForecastDays, s.Cities[0].Name));
        Assert.Equal("mem", s.Order[2]);
        Assert.True(s.Shows("nic:wsl") && !s.Shows("nic:ts") && !s.Shows("seconds"));
        Assert.False(s.DetailsOpen);
    }

    [Fact]
    public void Old_file_is_carried_over_only_once()
    {
        Assert.True(Settings.IsOlder(Old));
        Settings s = Settings.FromJson(Old);
        s.Hidden.Remove("seconds"); s.Spacing = 13; s.GraphHeight = 34; s.Font = "Segoe UI"; s.DetailsOpen = true;
        Assert.False(Settings.IsOlder(s.ToJson()));
        Settings t = Settings.FromJson(s.ToJson());
        Assert.Equal(s.ToJson(), t.ToJson());
        Assert.True(t.Shows("seconds") && t.DetailsOpen);
    }

    [Theory]
    [InlineData("\"Area\"", GraphStyle.Thin)] [InlineData("\"Line\"", GraphStyle.Thin)] [InlineData("\"Bars\"", GraphStyle.Solid)] [InlineData("\"Solid\"", GraphStyle.Solid)] [InlineData("\"Dots\"", GraphStyle.Thin)] [InlineData("7", GraphStyle.Thin)] [InlineData("{\"a\":[1]}", GraphStyle.Thin)]
    public void An_unknown_graph_style_does_not_cost_the_other_settings(string style, GraphStyle now)
    {
        Settings s = Settings.FromJson($$"""{"GraphStyle":{{style}},"Language":"tr"}""");
        Assert.Equal((now, "tr"), (s.GraphStyle, s.Language));
    }

    // Every setting has another value than the default one, so a new setting fails here until someone decides whether a reset keeps it.
    static Settings Changed() => new()
    {
        Theme = "Dusk", Colors = new() { ["up"] = "#ff00ff" }, Background = "#112233", GraphHeight = 60, Opacity = 80, Spacing = 10, Corner = 6, Font = "Verdana",
        GraphStyle = GraphStyle.Solid, Icons = false, TooTall = WhenTooTall.Scroll, PerDisplay = false, Edge = ScreenEdge.Left, Fahrenheit = true, RefreshSeconds = 2,
        Layer = PanelLayer.AlwaysOnTop, Language = "tr", ForecastDays = 3, Cities = [new() { Name = "Paris", Short = "PAR", Latitude = 48.8, Longitude = 2.3, TimeZone = "Europe/Paris" }],
        StartWithWindows = false, LookForUpdates = false, LockPosition = false, Clicks = false, WarnVpn = true, WarnHealth = false, WarnBattery = false, SeenHealth = ["a1"], SeenCounts = new() { ["a1"] = 16 }, WarningStays = 10,
        TopCpu = 5, TopMemory = 1, DetailsOpen = true, Hidden = ["cpu", "nic:wifi", "drv:D"], Order = ["mem", "weather", "cpu", "gpu", "battery", "power", "net", "disk", "more"],
        AdapterOrder = ["vpn", "eth", "ts", "wsl", "wifi", "wwan"], MainAdapter = "Ethernet 2", VpnAdapter = "Tunnel", KnownVpn = "Tunnel", VpnUsed = true, DriveOrder = ["D", "C"],
        DriveKinds = new() { ["D"] = DriveKind.Hdd }, DriveSensors = new() { ["D"] = "Sample disk" }, CpuSensor = "/cpu/0", FanSensor = "/fan/1", GraphicsCard = "Sample card",
        PcFahrenheit = true, TwelveHours = true, Megabits = true, Display = "monitor-2", OnBattery = OnBattery.Same, Opens = new() { ["gpu"] = "taskmgr" },
        Sizes = new() { ["net"] = CardSize.Small }, CpuOrder = [.. CardValues.Cpu.Reverse()], GpuOrder = [.. CardValues.Gpu.Reverse()], OnCard = ["gpuvolt"],
        UseAida = false, KnownAida = true, GpuNumber = 2, Limits = new() { ["cpu"] = new(70, 80) }, Displays = new() { ["all"] = new() { FontSize = 18 } },
    };

    static Dictionary<string, string> Values(Settings s) => JsonDocument.Parse(s.Clone().ToJson()).RootElement.EnumerateObject().Where(p => p.Name != "Look").ToDictionary(p => p.Name, p => p.Value.GetRawText());

    [Fact]
    public void Reset_keeps_what_belongs_to_the_person_and_the_PC()
    {
        Dictionary<string, string> before = Values(Changed()), usual = Values(new Settings()), after = Values(Changed().Reset());
        Assert.DoesNotContain(before.Keys, k => before[k] == usual[k]);
        string[] kept = ["Language", "Fahrenheit", "PcFahrenheit", "TwelveHours", "Megabits", "Display", "OnBattery", "Opens", "Cities", "DetailsOpen", "SeenHealth", "SeenCounts", "CpuSensor", "FanSensor", "GraphicsCard", "GpuNumber", "UseAida", "KnownAida", "MainAdapter", "VpnAdapter", "KnownVpn", "VpnUsed", "AdapterOrder", "DriveOrder", "DriveKinds", "DriveSensors"];
        foreach (string k in before.Keys.Where(k => k != "Hidden")) Assert.Equal((k, kept.Contains(k) ? before[k] : usual[k]), (k, after[k]));
        // Hidden networks and drives stay hidden, hidden sections and rows come back.
        Assert.Equal(["drv:D", "extip", "nic:wifi", "seconds"], Changed().Reset().Hidden.Order(StringComparer.Ordinal));
    }

    [Theory] [InlineData("[]", true)] [InlineData("[\"more\"]", false)] [InlineData("[null]", true)]
    public void Reset_does_not_open_a_hidden_Details(string hidden, bool open)
    {
        Settings s = Settings.FromJson($$"""{"Look":2,"DetailsOpen":true,"Hidden":{{hidden}}}""").Reset();
        Assert.Equal((open, true), (s.DetailsOpen, s.Shows("more")));
    }

    [Theory] [InlineData(null)] [InlineData("")] [InlineData("[]")] [InlineData("{broken")]
    public void Only_a_real_file_is_an_older_one(string? json) => Assert.False(Settings.IsOlder(json));
}

public class ChooseRequestTests
{
    [Theory]
    [InlineData(true, "Processor")]
    [InlineData(false, "İşlemci \"a b\" --choose")]
    [InlineData(false, "")]
    public void Request_comes_back_from_its_arguments(bool folder, string title)
    {
        var request = new ChooseRequest(folder, 0x1_0000_0001, -1920, 40, 880, 820, "tr", title);
        Assert.Equal(request, ChooseRequest.From(request.ToArguments()));
    }

    [Fact]
    public void Other_arguments_are_no_request()
    {
        string[] good = [.. new ChooseRequest(false, 1, 2, 3, 4, 5, "en", "x").ToArguments()];
        Assert.NotNull(ChooseRequest.From(good));
        Assert.Null(ChooseRequest.From([]));
        Assert.Null(ChooseRequest.From(good[..^1]));
        Assert.Null(ChooseRequest.From([.. good, "more"]));
        Assert.Null(ChooseRequest.From([.. good.Select((a, i) => i == 1 ? "drive" : a)]));
        for (int n = 2; n < 7; n++) Assert.Null(ChooseRequest.From([.. good.Select((a, i) => i == n ? "1.5" : a)]));
    }
}

public class DriveLimitTests
{
    private static DriveInfoLine Drive(int? warns, double? heat = null) => new("C", "", DriveKind.Ssd, 50, 1L << 40, heat) { Warns = warns };

    [Theory]
    [InlineData(85, 75, 85)]
    [InlineData(74, 64, 74)]
    // Never stricter than the usual limits.
    [InlineData(70, 60, 70)]
    [InlineData(65, 60, 70)]
    [InlineData(null, 60, 70)]
    public void A_drive_brings_its_own_limits(int? warns, int yellow, int red)
    {
        Limit l = new Settings().DriveLimit(Drive(warns));
        Assert.Equal((yellow, red), (l.Amber, l.Red));
    }

    [Fact]
    public void Numbers_of_the_person_come_first()
    {
        var s = new Settings();
        s.SetLimit("disk", false, 55);
        Assert.Same(s.Limits["disk"], s.DriveLimit(Drive(85)));
    }

    [Fact]
    public void The_warning_uses_them()
    {
        var s = new Settings();
        Issue[] After(double heat)
        {
            var a = new Assessor();
            var shot = new Snapshot { Sensors = FeedState.Live, Drives = [Drive(85, heat)] };
            a.Assess(shot, s, TimeSpan.Zero);
            return [.. a.Assess(shot, s, TimeSpan.FromSeconds(6)).Issues];
        }
        Assert.Empty(After(69));
        Assert.Equal((Level.Amber, 75), (After(76)[0].Level, After(76)[0].Limit));
        Assert.Equal(Level.Red, After(85)[0].Level);
    }
}

public class ToldIssueTests
{
    private static readonly DateTime Start = new(2027, 1, 5, 9, 0, 0);
    private static Issue Hot(double value, Level level = Level.Amber, bool calm = false, int limit = 90) => new(IssueKind.Temperature, level, "cpu", value, 0, limit, TimeSpan.FromSeconds(value), calm);

    [Fact]
    public void Words_follow_every_five_seconds()
    {
        var told = new ToldIssue();
        List<double> words = [];
        for (int second = 0; second <= 10; second++) { told.Update(Hot(91 + second), Start.AddSeconds(second)); words.Add(told.Now!.Value); }
        Assert.Equal([91, 91, 91, 91, 91, 96, 96, 96, 96, 96, 101], words);
    }

    [Fact]
    public void A_tick_a_moment_too_early_counts()
    {
        var told = new ToldIssue();
        told.Update(Hot(91), Start);
        Assert.True(told.Update(Hot(92), Start.AddSeconds(4.95)));
    }

    [Fact]
    public void Another_warning_is_told_at_once()
    {
        Issue[] others = [Hot(97, Level.Red), Hot(80, calm: true), Hot(92, limit: 85), Hot(92) with { Subject = "gpu" }, new(IssueKind.Vpn, Level.Amber, "vpn")];
        foreach (Issue other in others)
        {
            var told = new ToldIssue();
            told.Update(Hot(91), Start);
            Assert.True(told.Update(other, Start.AddSeconds(1)));
            Assert.Same(other, told.Now);
        }
    }

    [Fact]
    public void The_same_warning_that_came_again_is_told_at_once()
    {
        var told = new ToldIssue();
        Issue vpn = new(IssueKind.Vpn, Level.Amber, "vpn", Lasting: TimeSpan.FromMinutes(40));
        told.Update(vpn, Start);
        Assert.True(told.Update(vpn with { Lasting = TimeSpan.FromSeconds(1) }, Start.AddSeconds(2)));
    }

    [Fact]
    public void A_clock_set_back_and_a_new_start_do_not_hold_the_words()
    {
        var told = new ToldIssue();
        told.Update(Hot(91), Start);
        Assert.True(told.Update(Hot(92), Start.AddHours(-1)));
        Assert.False(told.Update(Hot(93), Start.AddHours(-1).AddSeconds(1)));
        told.Forget();
        Assert.True(told.Update(Hot(94), Start.AddHours(-1).AddSeconds(2)));
    }
}

public class IssueTests
{
    static TimeSpan S(double s) => TimeSpan.FromSeconds(s);
    static readonly History H = new();
    static AdapterInfo Vpn(bool exists, bool up) => new("vpn", "ProtonVPN", exists, up, null, 0, 0, null, H, H);
    static Snapshot Base(double? cpu = 60, bool vpn = true, FeedState feed = FeedState.Live) => new()
    {
        Sensors = feed, CpuTemperature = cpu, GpuTemperature = feed == FeedState.Live ? 50 : null, MemoryUsed = 60, MemoryTotal = 100,
        Adapters = [Vpn(vpn, vpn)], Drives = [new("C", "WIN", DriveKind.Ssd, 28, 1 << 30, 36)],
    };

    [Fact]
    public void Short_peak_does_not_warn_but_a_lasting_one_does()
    {
        var a = new Assessor(); var set = new Settings();
        Assert.Empty(a.Assess(Base(91), set, S(0)).Issues);
        Assert.Empty(a.Assess(Base(91), set, S(4)).Issues);
        Assert.Equal(Level.Amber, a.Assess(Base(91), set, S(5))["cpu"]);
    }

    [Fact]
    public void Value_around_the_limit_does_not_flicker()
    {
        var a = new Assessor(); var set = new Settings();
        for (int i = 0; i <= 6; i++) a.Assess(Base(91), set, S(i));
        foreach ((double t, int i) in new[] { 89.0, 90, 88, 91, 89 }.Select((t, i) => (t, i))) Assert.Equal(Level.Amber, a.Assess(Base(t), set, S(7 + i))["cpu"]);
        Assert.Equal(Level.Amber, a.Assess(Base(87), set, S(20))["cpu"]);
        Assert.Equal(Level.Ok, a.Assess(Base(87), set, S(80))["cpu"]);
    }

    [Fact]
    public void A_value_that_comes_and_goes_is_one_warning()
    {
        // Video memory of a real PC: over the limit for a few seconds, below it for up to 50 seconds, again and again.
        var a = new Assessor(); var set = new Settings();
        Snapshot At(int percent) => Base() with { VideoUsed = percent, VideoTotal = 100 };
        int changes = 0; Level last = Level.Ok;
        for (int i = 0; i < 600; i++)
        {
            Level now = a.Assess(At(i % 60 < 12 ? 87 : 80), set, S(i))["vram"];
            if (now != last) changes++;
            last = now;
        }
        Assert.Equal((1, Level.Amber), (changes, last));
        // The last time over the limit ended at 551.
        Assert.Equal(Level.Amber, a.Assess(At(80), set, S(611))["vram"]);
        Assert.Equal(Level.Ok, a.Assess(At(80), set, S(612))["vram"]);
    }

    [Fact]
    public void A_warning_that_waits_says_so_and_comes_after_the_others()
    {
        var a = new Assessor(); var set = new Settings { WarningStays = 30 };
        for (int i = 0; i <= 6; i++) a.Assess(Base(91) with { VideoUsed = 87, VideoTotal = 100 }, set, S(i));
        var both = a.Assess(Base(70) with { VideoUsed = 87, VideoTotal = 100 }, set, S(7)).Issues;
        Assert.Equal([("vram", false), ("cpu", true)], both.Select(i => (i.Subject, i.Calm)));
        Assert.Equal(["cpu"], a.Assess(Base(91) with { VideoUsed = 50, VideoTotal = 100 }, set, S(20)).Issues.Where(i => !i.Calm).Select(i => i.Subject));
        // From red the color goes back at once, the warning stays.
        var hot = new Assessor();
        for (int i = 0; i <= 6; i++) hot.Assess(Base(99), set, S(i));
        Assert.Equal(Level.Red, hot.Assess(Base(99), set, S(7))["cpu"]);
        Assert.Equal(Level.Amber, hot.Assess(Base(60), set, S(8))["cpu"]);
        Assert.Equal(Level.Amber, hot.Assess(Base(60), set, S(37))["cpu"]);
        Assert.Equal(Level.Ok, hot.Assess(Base(60), set, S(38))["cpu"]);
    }

    [Fact]
    public void A_higher_limit_ends_the_warning_at_once()
    {
        var a = new Assessor(); var set = new Settings();
        for (int i = 0; i <= 6; i++) a.Assess(Base(91), set, S(i));
        // Also when the value is only a little below the new limit.
        set.SetLimit("cpu", false, 92);
        Assert.Equal(Level.Ok, a.Assess(Base(91), set, S(7))["cpu"]);
    }

    [Fact]
    public void Another_red_limit_does_not_end_a_yellow_warning()
    {
        var a = new Assessor(); var set = new Settings();
        for (int i = 0; i <= 6; i++) a.Assess(Base(91), set, S(i));
        a.Assess(Base(80), set, S(7));
        set.SetLimit("cpu", true, 99);
        Assert.Equal(Level.Amber, a.Assess(Base(80), set, S(8))["cpu"]);
    }

    [Theory]
    [InlineData("{}", 60)]
    [InlineData("{\"WarningStays\":300}", 300)]
    [InlineData("{\"WarningStays\":-5}", 0)]
    public void An_older_file_gets_the_usual_time(string json, int seconds) => Assert.Equal(seconds, Settings.FromJson(json).WarningStays);

    [Fact]
    public void A_warning_knows_its_limit_and_how_long_it_lasts()
    {
        var a = new Assessor(); var set = new Settings();
        Assert.Null(a.Assess(Base(91), set, S(10)).Lasting("cpu"));
        for (int i = 11; i <= 20; i++) a.Assess(Base(91), set, S(i));
        // A short dip under the limit does not start the time again.
        a.Assess(Base(89), set, S(21));
        Assessment now = a.Assess(Base(98), set, S(50));
        Assert.Equal((90, S(40), 98.0), (now.Issues[0].Limit, now.Issues[0].Lasting, now.Issues[0].Value));
        Assert.Equal(S(40), now.Lasting("cpu"));
        Assert.Equal(S(50), a.Assess(Base(60), set, S(60)).Lasting("cpu"));
        Assert.Null(a.Assess(Base(60), set, S(120)).Lasting("cpu"));
        Assert.Null(now.Lasting("gpu"));
    }

    [Fact]
    public void Lost_vpn_counts_from_the_moment_it_was_lost()
    {
        var a = new Assessor(); var set = new Settings { WarnVpn = true };
        a.Assess(Base(), set, S(0));
        a.Assess(Base(vpn: false), set, S(10));
        Assert.Equal(S(20), a.Assess(Base(vpn: false), set, S(30)).Issues[0].Lasting);
        a.Assess(Base(), set, S(31));
        Assert.Equal(S(0), a.Assess(Base(vpn: false), set, S(40)).Issues[0].Lasting);
    }

    [Fact]
    public void Lost_vpn_is_shown_first_when_sensors_are_missing_too()
    {
        var a = new Assessor(); var set = new Settings { WarnVpn = true };
        a.Assess(Base(), set, S(0));
        var issues = a.Assess(Base(cpu: null, vpn: false, feed: FeedState.Missing), set, S(1)).Issues;
        Assert.Equal([IssueKind.Vpn, IssueKind.NoSensors], issues.Select(i => i.Kind));
    }

    [Fact]
    public void Full_drive_still_warns_without_sensors()
    {
        var s = Base(cpu: null, feed: FeedState.Stale) with { Drives = [new("D", "STORAGE", DriveKind.Ssd, 97, 5, null)] };
        var a = new Assessor();
        a.Assess(s, new Settings(), S(0));
        var r = a.Assess(s, new Settings(), S(5));
        Assert.Equal((IssueKind.Space, Level.Red, "D"), (r.Issues[0].Kind, r.Issues[0].Level, r.Issues[0].Subject));
    }

    [Fact]
    public void Short_memory_spike_does_not_warn()
    {
        var a = new Assessor(); var set = new Settings();
        Assert.Empty(a.Assess(Base() with { MemoryUsed = 99 }, set, S(0)).Issues);
        Assert.Empty(a.Assess(Base() with { MemoryUsed = 99 }, set, S(4)).Issues);
        Assert.Empty(a.Assess(Base(), set, S(6)).Issues);
    }

    [Theory] [InlineData(DriveKind.Removable, 0)] [InlineData(DriveKind.Hdd, 1)] [InlineData(DriveKind.Network, 1)]
    public void A_full_stick_is_no_warning(DriveKind kind, int warnings)
    {
        var a = new Assessor(); var set = new Settings();
        Snapshot s = Base() with { Drives = [new("F", "SETUP", kind, 99, 5, null)] };
        a.Assess(s, set, S(0));
        Assert.Equal(warnings, a.Assess(s, set, S(10)).Issues.Count);
    }

    [Fact]
    public void A_vpn_that_is_off_warns_only_when_the_person_asked_for_it()
    {
        Snapshot off = Base() with { Adapters = [Vpn(true, false)] };
        Assert.Empty(new Assessor().Assess(off, new Settings(), S(0)).Issues);
        Assert.Single(new Assessor().Assess(off, new Settings { WarnVpn = true }, S(0)).Issues);
        // A file of an older version has the choice written down: it stays.
        Assert.True(Settings.FromJson("""{"Look":2,"WarnVpn":true}""").WarnVpn);
    }

    [Fact]
    public void Hidden_parts_and_a_pc_without_vpn_do_not_warn()
    {
        var set = new Settings(); set.Hidden.Add("disk");
        var s = Base(vpn: false) with { Drives = [new("D", "", DriveKind.Ssd, 99, 5, null)] };
        Assert.Empty(new Assessor().Assess(s, set, S(0)).Issues);
    }
}

public class AdapterTests
{
    static NicInfo Wired(string name, string about = "Realtek PCIe GbE Family Controller", bool up = true) => new(name, about, NicKind.Wired, up);
    static NicInfo Wifi(string name, bool up = true) => new(name, "Intel(R) Wi-Fi 7 BE200", NicKind.Wireless, up);

    // Adapters of a PC with Proton VPN, Tailscale and WSL.
    static readonly NicInfo[] Example =
    [
        Wired("vEthernet (WSL (Hyper-V firewall))", "Hyper-V Virtual Ethernet Adapter"), new("ProtonVPN", "WireGuard Tunnel", NicKind.Other, true), new("Tailscale", "Tailscale Tunnel", NicKind.Other, true),
        Wired("Bluetooth Network Connection", "Bluetooth Device (Personal Area Network)", false), Wired("Ethernet", "Realtek PCIe 2.5GbE Family Controller"), Wifi("Wi-Fi 2", false),
        Wired("Local Area Connection* 8", "WAN Miniport (IPv6)"), new("Loopback Pseudo-Interface 1", "Software Loopback Interface 1", NicKind.Other, true),
    ];

    static string Show(IReadOnlyList<NicInfo> all, string main = "", string vpn = "") => string.Join(", ", AdapterPicker.Pick(all, main, vpn).OrderBy(p => p.Key).Select(p => p.Key + "=" + p.Value.Name));

    [Fact]
    public void Automatic_finds_cable_and_vpn() =>
        Assert.Equal("eth=Ethernet, ts=Tailscale, vpn=ProtonVPN, wifi=Wi-Fi 2, wsl=vEthernet (WSL (Hyper-V firewall))", Show(Example));

    [Fact]
    public void Another_PC_with_other_names() =>
        Assert.Equal("eth=Ethernet 3, vpn=NordLynx", Show([Wired("Ethernet", up: false), Wired("Ethernet 3"), Wired("VMware Network Adapter VMnet8", "VMware Virtual Ethernet Adapter"), new("NordLynx", "NordLynx Tunnel", NicKind.Other, true)]));

    [Fact]
    public void Laptop_without_cable_or_vpn() => Assert.Equal("wifi=Wi-Fi", Show([Wifi("Wi-Fi"), Wifi("Local Area Connection* 1", false)]));

    [Fact]
    public void Own_choice_wins_and_no_adapter_is_shown_twice()
    {
        Assert.Equal("eth=Wi-Fi 2, ts=Tailscale, vpn=ProtonVPN, wsl=vEthernet (WSL (Hyper-V firewall))", Show(Example, main: "wi-fi 2"));
        Assert.Equal("eth=Ethernet, vpn=Tailscale, wifi=Wi-Fi 2, wsl=vEthernet (WSL (Hyper-V firewall))", Show(Example, vpn: "Tailscale"));
        Assert.DoesNotContain("vpn=", Show(Example, main: "ProtonVPN"));
    }

    [Fact]
    public void Missing_choice_is_not_replaced_by_another_adapter()
    {
        Assert.DoesNotContain("vpn=", Show(Example, vpn: "Mullvad"));
        Assert.DoesNotContain("eth=", Show(Example, main: "Ethernet 7"));
    }

    [Fact]
    public void The_line_of_a_VPN_comes_with_its_first_connection()
    {
        AdapterInfo Vpn(bool up) => new("vpn", "NordLynx", true, up, null, null, null, null, new(), new());
        Assert.False(AdapterPicker.ShowsVpn(new Settings(), [Vpn(false)]));
        // An older version wrote down what was only installed.
        Assert.False(AdapterPicker.ShowsVpn(new Settings { KnownVpn = "NordLynx" }, [Vpn(false)]));
        Assert.True(AdapterPicker.ShowsVpn(new Settings(), [Vpn(true)]));
        Assert.True(AdapterPicker.ShowsVpn(new Settings { VpnUsed = true }, []));
        Assert.True(AdapterPicker.ShowsVpn(new Settings { VpnAdapter = "NordLynx" }, [Vpn(false)]));
        Assert.True(AdapterPicker.ShowsVpn(new Settings { WarnVpn = true }, [Vpn(false)]));
    }

    [Fact]
    public void Of_several_VPNs_that_are_off_the_last_one_keeps_the_line()
    {
        NicInfo[] nord = [Wired("Local Area Connection 2", "TAP-NordVPN Windows Adapter V9", false), new("NordLynx", "NordLynx Tunnel", NicKind.Other, false)];
        Assert.Equal("Local Area Connection 2", AdapterPicker.Pick(nord, "", "")["vpn"].Name);
        Assert.Equal("NordLynx", AdapterPicker.Pick(nord, "", "", "NordLynx")["vpn"].Name);
        Assert.Equal("Local Area Connection 2", AdapterPicker.Pick([nord[0] with { Up = true }, nord[1]], "", "", "NordLynx")["vpn"].Name);
    }

    static NicInfo Dialed(string name) => new(name, name, NicKind.Dialed, true);

    [Theory]
    [InlineData("Ethernet 3", "Cisco AnyConnect Virtual Miniport Adapter for Windows x64")] [InlineData("CloudflareWARP", "Cloudflare WARP Interface Tunnel")]
    [InlineData("Ethernet 4", "Check Point Virtual Network Adapter For Endpoint VPN Client")] [InlineData("Ethernet 5", "Juniper Networks Virtual Adapter")]
    [InlineData("Ethernet 6", "Zscaler Network Adapter 1.0.2.0")] [InlineData("Ethernet 7", "PANGP Virtual Ethernet Adapter Secure")] [InlineData("wg0", "WireGuard Tunnel")]
    public void Vpn_programs_are_found(string name, string about) => Assert.Equal($"eth=Ethernet, vpn={name}", Show([Wired(name, about), Wired("Ethernet")]));

    [Fact]
    public void A_vpn_of_Windows_runs_over_another_connection()
    {
        Assert.Equal("eth=Ethernet, vpn=Office", Show([Dialed("Office"), Wired("Ethernet") with { Route = true }]));
        Assert.Equal("vpn=Office, wifi=Wi-Fi", Show([Dialed("Office"), Wifi("Wi-Fi") with { Route = true }]));
        // Dialing the internet itself: the cable below has no way out of its own.
        Assert.Equal("eth=Broadband Connection", Show([Dialed("Broadband Connection"), Wired("Ethernet")]));
        // The cable belongs to a virtual switch, which has the way out.
        Assert.Equal("eth=Ethernet, vpn=Office", Show([Dialed("Office"), Wired("Ethernet"), Wired("vEthernet (External)", "Hyper-V Virtual Ethernet Adapter") with { Route = true }]));
        Assert.Equal("eth=Stick", Show([Dialed("Stick"), Wired("Ethernet", up: false)]));
    }

    [Fact]
    public void The_cable_to_the_internet_comes_first()
    {
        NicInfo nas = Wired("Ethernet"), way = Wired("Ethernet 2") with { Route = true, Speed = 1_000_000_000 };
        Assert.Equal("eth=Ethernet 2", Show([nas, way]));
        // Two ways out: the one Windows uses, and while a VPN hides that, the faster one.
        NicInfo other = Wired("Ethernet 3") with { Route = true, Speed = 2_500_000_000 };
        Assert.Equal("eth=Ethernet 2", Show([way with { Best = true }, other]));
        Assert.Equal("eth=Ethernet 3", Show([way, other]));
        Assert.Equal("eth=Ethernet 2", Show([nas with { Up = false, Route = true, Best = true }, way]));
    }

    [Fact]
    public void Mobile_broadband_has_its_own_line() => Assert.Equal("wwan=Cellular", Show([new("Cellular", "Quectel EM05", NicKind.Mobile, true)]));

    [Fact]
    public void The_graph_belongs_to_the_line_with_a_way_out()
    {
        AdapterInfo Line(string id, bool up, bool route) => new(id, id, true, up, null, 0, 0, null, new(), new()) { Route = route };
        Assert.Equal("wifi", AdapterPicker.Carrier([Line("eth", true, false), Line("vpn", true, true), Line("wifi", true, true)])!.Id);
        Assert.Equal("eth", AdapterPicker.Carrier([Line("eth", true, false), Line("wifi", false, false)])!.Id);
        Assert.Equal("wwan", AdapterPicker.Carrier([Line("eth", false, false), Line("wwan", true, true)])!.Id);
        Assert.Null(AdapterPicker.Carrier([Line("vpn", true, true)]));
        // Both have a way out: the one Windows uses.
        Assert.Equal("wifi", AdapterPicker.Carrier([Line("eth", true, true), Line("wifi", true, true) with { Best = true }])!.Id);
    }

    [Fact]
    public void Choices_leave_out_helpers_of_Windows() =>
        Assert.Equal(["Bluetooth Network Connection", "Ethernet", "ProtonVPN", "Tailscale", "vEthernet (WSL (Hyper-V firewall))", "Wi-Fi 2"], AdapterPicker.Choices(Example));

    [Fact]
    public void Chosen_vpn_warns_even_when_it_was_never_connected()
    {
        var s = new Snapshot { Sensors = FeedState.Live, MemoryUsed = 1, MemoryTotal = 2, Adapters = [new("vpn", "Mullvad", false, false, null, null, null, null, new(), new())] };
        Assert.Empty(new Assessor().Assess(s, new Settings(), TimeSpan.Zero).Issues);
        Assert.Equal(IssueKind.Vpn, Assert.Single(new Assessor().Assess(s, new Settings { VpnAdapter = "Mullvad", WarnVpn = true }, TimeSpan.Zero).Issues).Kind);
    }
}

public class SensorTests
{
    static Dictionary<string, Sensor> Of(params (string Id, string Label, string Value)[] s) => s.ToDictionary(x => x.Id, x => new Sensor(x.Label, x.Value));

    // Ids and labels as AIDA64 shares them on a real AMD PC with graphics inside the processor.
    static readonly Dictionary<string, Sensor> Example = Of(("TMOBO", "Motherboard", "40"), ("TCPU", "CPU", "40"), ("TCPUDIO", "CPU Diode", "60"), ("TAUX", "Aux", "60"), ("TGPU1", "GPU", "52"), ("TGPU1SOC", "GPU SoC", "56"), ("FCPU", "CPU", "1776"),
        ("SGPU1UTI", "GPU Utilization", "5"), ("SGPU1BUSTYP", "GPU Bus Type", "Integrated"), ("SGPU1USEDDEMEM", "GPU Used Dedicated Memory", "4840"),
        ("THDD1", "Example SSD 1TB", "36"), ("THDD1TS2", "Example SSD 1TB #2", "51"), ("THDD2", "Example NVMe 2TB", "36"), ("THDD3", "Example HDD 8TB", "48"));

    [Fact]
    public void Automatic_on_an_AMD_PC()
    {
        Assert.Equal("TCPUDIO", SensorPicker.CpuTemperature(Example, ""));
        Assert.Equal(1, SensorPicker.Gpu(Example, 0));
        Assert.Equal("TGPU1", SensorPicker.GpuTemperature(Example, 1));
        Assert.Equal(("TGPU1SOC", "SoC"), SensorPicker.GpuSecond(Example, 1));
        Assert.Equal("FCPU", SensorPicker.CpuFan(Example));
        Assert.Equal("THDD1TS2", SensorPicker.SecondDriveTemperature(Example));
        Assert.Equal("Example SSD 1TB", SensorPicker.DiskOfSecond(Example, "THDD1TS2"));
        Assert.Null(SensorPicker.DiskOfSecond(Example, "THDD9TS2"));
        Assert.Null(SensorPicker.DiskOfSecond(Example, null));
    }

    // Assumed names: no such PC was measured. The point is the order and the choice of the card.
    [Fact]
    public void PC_with_an_own_graphics_card()
    {
        var pc = Of(("TCPU", "CPU", "38"), ("TCPUPKG", "CPU Package", "61"), ("SGPU1UTI", "GPU1 Utilization", "1"), ("SGPU1BUSTYP", "GPU1 Bus Type", "Integrated"), ("SGPU2UTI", "GPU2 Utilization", "40"), ("SGPU2BUSTYP", "GPU2 Bus Type", "PCI-E 4.0 x16"),
            ("TGPU2DIO", "GPU2 Diode", "55"), ("TGPU2HOT", "GPU2 Hotspot", "66"), ("TGPU21", "other", "1"));
        Assert.Equal("TCPUPKG", SensorPicker.CpuTemperature(pc, ""));
        Assert.Equal(2, SensorPicker.Gpu(pc, 0));
        Assert.Equal(1, SensorPicker.Gpu(pc, 1));
        Assert.Equal("TGPU2DIO", SensorPicker.GpuTemperature(pc, 2));
        Assert.Equal(("TGPU2HOT", "Hot spot"), SensorPicker.GpuSecond(pc, 2));
        Assert.Null(SensorPicker.CpuFan(pc));
    }

    [Fact]
    public void Cards_are_kept_apart()
    {
        // GPU 2 shares no utilization, GPU 20 has the hot spot.
        var pc = Of(("SGPU1UTI", "GPU1 Utilization", "1"), ("PGPU1", "GPU1", "9"), ("TGPU2", "GPU2", "50"), ("SGPU2CLK", "GPU2 Clock", "900"), ("TGPU20HOT", "GPU20 Hotspot", "99"), ("SUSEDVMEM", "Used Video Memory", "100"), ("SGPU1USEDDYMEM", "GPU1 Dynamic", "5"));
        Assert.Equal([1, 2, 20], SensorPicker.Gpus(pc));
        Assert.Null(SensorPicker.GpuSecond(pc, 2));
        Assert.Equal("TGPU2", SensorPicker.GpuTemperature(pc, 2));
        Assert.Equal((null, "SGPU2CLK", null, null), (SensorPicker.GpuUse(pc, 2), SensorPicker.GpuClock(pc, 2), SensorPicker.GpuPower(pc, 2), SensorPicker.VideoShared(pc, 2)));
        Assert.Equal(("PGPU1", "SGPU1USEDDYMEM"), (SensorPicker.GpuPower(pc, 1), SensorPicker.VideoShared(pc, 1)));
        Assert.Null(SensorPicker.VideoUsed(pc, 1));
        Assert.Equal("SUSEDVMEM", SensorPicker.VideoUsed(Of(("SGPU1UTI", "GPU", "1"), ("SUSEDVMEM", "Used Video Memory", "100")), 1));
    }

    [Fact]
    public void Missing_card_gives_no_values_of_another_card()
    {
        int none = SensorPicker.Gpu(Example, 3) ?? 0;
        Assert.All(new[] { SensorPicker.GpuUse(Example, none), SensorPicker.GpuTemperature(Example, none), SensorPicker.GpuClock(Example, none), SensorPicker.VideoUsed(Example, none), SensorPicker.GpuPower(Example, none) }, Assert.Null);
        Assert.Null(SensorPicker.GpuSecond(Example, none));
    }

    [Fact]
    public void Own_choice_is_not_replaced_and_nothing_is_no_error()
    {
        Assert.Equal("TCPU", SensorPicker.CpuTemperature(Example, "TCPU"));
        Assert.Null(SensorPicker.CpuTemperature(Example, "TCPUPKG"));
        Assert.Null(SensorPicker.Gpu(Example, 3));
        Assert.Null(SensorPicker.CpuTemperature(Of(), ""));
        Assert.Null(SensorPicker.Gpu(Of(), 0));
    }

    [Fact]
    public void Disks_are_matched_by_model_only_when_it_is_clear()
    {
        var disks = SensorPicker.Disks(Example);
        Assert.Equal("Example NVMe 2TB", SensorPicker.MatchDisk(disks, "Example NVMe 2TB "));
        Assert.Null(SensorPicker.MatchDisk(disks, "USB Case 25A3"));
        Assert.Null(SensorPicker.MatchDisk(disks, ""));
        var twins = SensorPicker.Disks(Of(("THDD1", "Same SSD 2TB", "40"), ("THDD2", "Same SSD 2TB", "50")));
        Assert.Equal(["Same SSD 2TB", "Same SSD 2TB (2)"], twins.Keys);
        Assert.Null(SensorPicker.MatchDisk(twins, "Same SSD 2TB"));
        Assert.Null(SensorPicker.MatchDisk(twins, "SAME SSD 2TB"));
    }

    [Fact]
    public void Saved_drive_choices_stay()
    {
        Settings s = Settings.FromJson("""{"DriveSensors":{"C":"Example NVMe 2TB","E":"Example HDD 8TB"}}""");
        Assert.Equal("Example HDD 8TB", s.DriveSensors["E"]);
        Assert.Empty(new Settings().DriveSensors);
    }
}

public class DiskActivityTests
{
    [Theory]
    [InlineData(100.0, 0.0)] [InlineData(98.5, 1.5)] [InlineData(0.0, 100.0)] [InlineData(100.4, 0.0)] [InlineData(-3.0, 100.0)]
    public void Idle_time_becomes_activity(double idle, double busy) => Assert.Equal(busy, DiskActivity.FromIdle(idle)!.Value, 6);

    [Fact]
    public void No_value_is_not_zero_activity()
    {
        Assert.Null(DiskActivity.FromIdle(null));
        Assert.Null(DiskActivity.FromIdle(double.NaN));
    }

}

public class WeatherTests
{
    const string Answer = """{"current":{"time":"2026-12-22T19:30","temperature_2m":5.2,"apparent_temperature":3.7,"relative_humidity_2m":100,"wind_speed_10m":2.7,"weather_code":45,"is_day":0},"daily":{"time":["2026-12-22","2026-12-23","2026-12-24"],"weather_code":[61,71,3],"temperature_2m_max":[10.5,6.5,7.0],"temperature_2m_min":[1.1,-1.3,2.0],"precipitation_sum":[1.00,0.90,7.40],"sunset":["2026-12-22T16:56","2026-12-23T16:56","2026-12-24T16:57"]}}""";

    [Fact]
    public void Reads_a_real_answer()
    {
        WeatherReport w = OpenMeteo.ParseForecast(Answer, DateTimeOffset.UnixEpoch)!;
        Assert.Equal((5.2, 3.7, Sky.Fog, true, 1.0), (w.Now, w.FeelsLike, w.Sky, w.Night, w.RainToday));
        Assert.Equal(new TimeOnly(16, 56), w.Sunset);
        Assert.Equal([Sky.Rain, Sky.Snow, Sky.Cloud], w.Days.Select(d => d.Sky));
    }

    [Fact]
    public void After_midnight_yesterday_is_dropped() =>
        Assert.Equal(new DateOnly(2026, 12, 23), OpenMeteo.Upcoming(OpenMeteo.ParseForecast(Answer, default)!, new(2026, 12, 23), 3)[0].Date);

    [Fact]
    public void No_sunset_keeps_the_rest()
    {
        WeatherReport w = OpenMeteo.ParseForecast(Answer.Replace("\"2026-12-22T16:56\"", "null"), default)!;
        Assert.Null(w.Sunset);
        Assert.Equal(5.2, w.Now);
    }

    [Theory] [InlineData("")] [InlineData("{}")] [InlineData("""{"error":true}""")] [InlineData("""{"current":{},"daily":{"time":[]}}""")]
    public void Bad_answers_give_nothing(string json) => Assert.Null(OpenMeteo.ParseForecast(json, default));

    [Fact]
    public void Search_result_has_place_and_short_name()
    {
        var r = OpenMeteo.ParseSearch("""{"results":[{"name":"Istanbul","latitude":41.01,"longitude":28.95,"timezone":"Europe/Istanbul","country":"Türkiye","admin1":"Istanbul"}]}""");
        Assert.Equal(("IST", "Türkiye"), (r[0].City.Short, r[0].Place));
        Assert.Empty(OpenMeteo.ParseSearch("{}"));
    }

    [Fact]
    public void Url_uses_dots_in_any_language()
    {
        var old = System.Globalization.CultureInfo.CurrentCulture;
        try { System.Globalization.CultureInfo.CurrentCulture = new("tr-TR"); Assert.Contains("latitude=51.5085&longitude=-0.1257&", OpenMeteo.ForecastUrl(new Settings().Cities[0])); }
        finally { System.Globalization.CultureInfo.CurrentCulture = old; }
    }
}

public class ProgramTests
{
    [Fact]
    public void Adds_up_processes_and_ignores_reused_ids()
    {
        var r = new ProgramRanking(4);
        r.Update([new(1, 1, "chrome.exe", 0, 100), new(2, 1, "chrome.exe", 0, 50), new(3, 1, "a.exe", 9_000_000, 120)], TimeSpan.Zero, 3);
        var (cpu, mem) = r.Update([new(1, 1, "chrome.exe", 4_000_000, 100), new(2, 1, "chrome.exe", 4_000_000, 50), new(3, 7, "b.exe", 90_000_000, 120)], TimeSpan.FromSeconds(1), 3);
        Assert.Equal(new ProgramUse("chrome", 20), Assert.Single(cpu!));
        Assert.Equal(["chrome", "b"], mem.Select(m => m.Name));
    }
}

public class WindowsPartsTests
{
    [Fact]
    public void After_a_pause_the_use_is_measured_anew()
    {
        var r = new ProgramRanking(1);
        ProcessSample[] At(double seconds) => [new(10, 1, "game.exe", TimeSpan.FromSeconds(seconds).Ticks, 5)];
        r.Update(At(0), TimeSpan.Zero, 3);
        // The panel was covered for an hour: what was used in that time says nothing about now.
        var (cpu, memory) = r.Update(At(1800), TimeSpan.FromHours(1), 3);
        Assert.Null(cpu);
        Assert.Single(memory);
        Assert.Equal(50, r.Update(At(1801), TimeSpan.FromHours(1) + TimeSpan.FromSeconds(2), 3).Cpu![0].Value, 3);
        // Nothing used is an answer too: a program that ended must not stay in the list.
        Assert.Empty(r.Update(At(1801), TimeSpan.FromHours(1) + TimeSpan.FromSeconds(5), 3).Cpu!);
    }

    [Fact]
    public void Compressed_memory_is_not_a_program()
    {
        var (_, memory) = new ProgramRanking(4).Update([new(4, 1, "System", 0, 900), new(9, 1, "Memory Compression", 0, 5400), new(10, 1, "chrome.exe", 0, 4000)], TimeSpan.Zero, 3);
        Assert.Equal(["chrome"], memory.Select(m => m.Name));
    }
}

public class FormatTests
{
    [Fact]
    public void Matches_what_Explorer_shows()
    {
        var old = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new("tr-TR");
            Assert.Equal("1,30 TB", Format.Space(1334L << 30));
            Assert.Equal("571 GB", Format.Space((571L << 30) + (900L << 20)));
            Assert.Equal("4,68 TB", Format.Space(4799L << 30));
            const double MB = 1 << 20;
            Assert.Equal(["0,00", "1,12", "9,99", "10,0", "96,5", "100", "285", "1.104"], new[] { 0.004, 1.12, 9.99, 9.996, 96.45, 99.96, 285.4, 1104.2 }.Select(v => Format.Rate(v * MB)));
            Assert.Equal(["1,7", "99,9", "888", "1.104"], new[] { 1.7, 99.9, 887.6, 1104.2 }.Select(v => Format.Peak(v * MB)));
            Assert.Equal(["5,8%", "88,4%", "100%"], new[] { 5.8, 88.4, 100 }.Select(Format.Percent1));
            Format.PercentFirst = true;
            Assert.Equal(("%57", "%5,8", "—"), (Format.Percent(57.2), Format.Percent1(5.8), Format.Percent(null)));
        }
        finally { Format.PercentFirst = false; System.Globalization.CultureInfo.CurrentCulture = old; }
    }

    [Fact] public void No_minus_zero() => Assert.Equal("0°", Format.ShortTemperature(-0.3, false));
    [Fact] public void Cold_has_a_real_minus() => Assert.Equal(("\u221218°", "0°", "—"), (Format.ShortTemperature(-18, false), Format.ShortTemperature(-18, true).Replace("\u2212", ""), Format.ShortTemperature(null, false)));
    [Fact] public void Missing_is_a_dash() => Assert.Equal(("—", "—", "—"), (Format.Percent(null), Format.Temperature(null, true), Format.Rate(null)));
}

public class HistoryTests
{
    [Fact]
    public void Missing_values_stay_gaps()
    {
        var h = new History(); h.Add(5); h.Add(null); h.Add(7, 2);
        Assert.Equal([5, null, 7, 7], h.Values.TakeLast(4));
        h.Add(1, 40);
        Assert.Null(h.Values[^2]); Assert.Equal(1, h.Last);
    }
}

public class OwnUseTests
{
    static TimeSpan S(double s) => TimeSpan.FromSeconds(s);
    static ProcessSample Panel(double cpuSeconds, long started = 1) => new(7, started, "PcPanel.exe", S(cpuSeconds).Ticks, 140 << 20);
    static ProcessSample Service(double cpuSeconds, long started = 1) => new(8, started, "PcPanel.Sensors.exe", S(cpuSeconds).Ticks, 30 << 20);
    static OwnUse New() => new(4, 7);

    [Fact]
    public void First_look_knows_only_the_memory()
    {
        OwnUse u = New();
        Assert.True(u.Empty); Assert.Null(u.Panel);
        u.Add([Panel(50), new(9, 1, "PcPanel.Sensors.exe", 0, 1), Service(5)], 8, S(100));
        Assert.Equal((null, 140L << 20), (u.Panel!.Value.Cpu, u.Panel.Value.Bytes));
        Assert.Equal(30L << 20, u.Service!.Value.Bytes);
    }

    [Fact]
    public void Average_of_the_whole_processor()
    {
        OwnUse u = New();
        u.Add([Panel(50), Service(5)], 8, S(100)); u.Add([Panel(50.06), Service(5)], 8, S(103)); u.Add([Panel(50.12), Service(5.024)], 8, S(106));
        Assert.Equal(0.5, u.Panel!.Value.Cpu!.Value, 6);
        Assert.Equal(0.1, u.Service!.Value.Cpu!.Value, 6);
    }

    [Fact]
    public void Old_looks_leave_the_average()
    {
        OwnUse u = New();
        for (int i = 0; i <= 40; i++) u.Add([Panel(i < 10 ? i * 3 : 27)], 8, S(i * 3));
        Assert.Equal(0, u.Panel!.Value.Cpu!.Value, 6);
        Assert.Null(u.Service);
    }

    [Fact]
    public void Service_that_started_again_begins_at_zero()
    {
        OwnUse u = New();
        u.Add([Panel(1), Service(90)], 8, S(0)); u.Add([Panel(1), Service(1, 2)], 8, S(3));
        Assert.Null(u.Service!.Value.Cpu);
        u.Add([Panel(1), Service(1.12, 2) with { MemoryBytes = 0 }], 8, S(6));
        Assert.Equal(1, u.Service!.Value.Cpu!.Value, 6);
        Assert.Null(u.Service.Value.Bytes);
        u.Add([Panel(1)], 8, S(9));
        Assert.Null(u.Service);
        u.Add([Panel(1), Service(1.12, 2)], null, S(12));
        Assert.Null(u.Service);
        u.Clear();
        Assert.True(u.Empty); Assert.Null(u.Panel);
    }
}

public class HealthTests
{
    static TimeSpan S(double s) => TimeSpan.FromSeconds(s);
    static Snapshot With(params DriveInfoLine[] d) => new() { Sensors = FeedState.Live, Drives = d };
    static DriveInfoLine Drive(DriveHealth h, string letter = "E", string unit = "u1") => new(letter, "", DriveKind.Hdd, 10, 1, 30) { Health = h, Unit = unit, Model = "Example" };

    static List<Issue> Run(Assessor a, Settings s, DriveHealth h, double from, double to, string unit = "u1")
    {
        List<Issue> last = [];
        for (double t = from; t <= to; t++) last = [.. a.Assess(With(Drive(h, unit: unit)), s, S(t)).Issues];
        return last;
    }

    [Fact]
    public void One_reading_is_not_enough()
    {
        var r = new HealthReadings();
        void Read(DriveHealth now, DriveHealth settled) { r.Add(now); Assert.Equal(settled, r.Settled); }
        Read(DriveHealth.Caution, DriveHealth.Unknown); Read(DriveHealth.Unknown, DriveHealth.Unknown); Read(DriveHealth.Good, DriveHealth.Good);
        Read(DriveHealth.Bad, DriveHealth.Good); Read(DriveHealth.Good, DriveHealth.Good); Read(DriveHealth.Bad, DriveHealth.Good);
        // No answer in between, for example while the disk sleeps, confirms nothing.
        for (int i = 0; i < 5; i++) Read(DriveHealth.Unknown, DriveHealth.Good);
        Read(DriveHealth.Bad, DriveHealth.Bad);
        Read(DriveHealth.Good, DriveHealth.Bad); Read(DriveHealth.Good, DriveHealth.Good);
    }

    [Fact]
    public void Warns_at_once_and_goes_after_the_time_of_the_settings()
    {
        var a = new Assessor(); var s = new Settings { WarningStays = 300 };
        Assert.Empty(Run(a, s, DriveHealth.Good, 0, 5));
        Issue i = Assert.Single(Run(a, s, DriveHealth.Caution, 6, 6));
        Assert.Equal((IssueKind.Health, Level.Amber, "E"), (i.Kind, i.Level, i.Subject));
        Assert.Equal(Level.Red, Assert.Single(Run(a, s, DriveHealth.Bad, 7, 50)).Level);
        Assert.Single(Run(a, s, DriveHealth.Good, 51, 350));
        Assert.Empty(Run(a, s, DriveHealth.Good, 351, 352));
    }

    [Fact]
    public void Without_an_answer_the_last_state_stays()
    {
        var a = new Assessor(); var s = new Settings();
        Assert.Empty(Run(a, s, DriveHealth.Unknown, 0, 200));
        Assert.Single(Run(a, s, DriveHealth.Caution, 201, 250));
        // The service is silent: neither a state nor the drive itself is known.
        Assert.Single(Run(a, s, DriveHealth.Unknown, 251, 900, ""));
    }

    [Fact]
    public void Seen_hides_the_first_warning_until_it_gets_worse()
    {
        var a = new Assessor(); var s = new Settings();
        Run(a, s, DriveHealth.Caution, 0, 5);
        s.SeenHealth.Add(a.HealthKey(Drive(DriveHealth.Caution)));
        s = Settings.FromJson(s.ToJson());
        Assert.Empty(Run(a, s, DriveHealth.Caution, 6, 10));
        Assert.Equal(Level.Amber, a.Assess(With(Drive(DriveHealth.Caution)), s, S(11))["health:E"]);
        // Another drive of the same model under the same letter was not seen.
        Assert.Single(Run(a, s, DriveHealth.Caution, 12, 13, "u2"));
        Assert.Equal(Level.Red, Assert.Single(Run(a, s, DriveHealth.Bad, 14, 20)).Level);
        // Fine again and then worse once more: the person has not seen that.
        Run(a, s, DriveHealth.Good, 21, 100);
        Assert.Empty(s.SeenHealth);
        Assert.Single(Run(a, s, DriveHealth.Caution, 101, 102));
        s.WarnHealth = false;
        Assert.Empty(Run(a, s, DriveHealth.Bad, 103, 110));
    }

    [Theory] [InlineData("disk")] [InlineData("drv:E")]
    public void A_hidden_drive_still_warns_when_it_fails(string hidden)
    {
        var a = new Assessor(); var s = new Settings();
        s.Hidden.Add(hidden);
        DriveInfoLine full = Drive(DriveHealth.Bad) with { UsedPercent = 99, Temperature = 90 };
        a.Assess(With(full), s, S(0));
        Assert.Equal(IssueKind.Health, Assert.Single(a.Assess(With(full), s, S(20)).Issues).Kind);
    }

    [Fact]
    public void Two_letters_on_one_drive_warn_once()
    {
        var a = new Assessor(); var s = new Settings();
        DriveInfoLine[] all = [Drive(DriveHealth.Bad, "D"), Drive(DriveHealth.Bad, "E"), Drive(DriveHealth.Caution, "F", "u3")];
        Assessment now = a.Assess(With(all), s, S(1));
        Assert.Equal(["D", "F"], now.Issues.Select(i => i.Subject));
        Assert.Equal(Level.Red, now["health:E"]);
    }

    [Theory] [InlineData(1, DriveHealth.Good)] [InlineData(3, DriveHealth.Bad)] [InlineData(0, DriveHealth.Unknown)] [InlineData(7, DriveHealth.Unknown)] [InlineData(2.5, DriveHealth.Unknown)]
    public void Comes_from_the_service(double sent, DriveHealth read)
    {
        SensorMessage m = SensorMessage.FromJson(new SensorMessage("1", null, [new("/x/0/health/ab12", "disk", "health", "Health", sent, "Example", 2), new("/x/0/l", "disk", "life", "Life", 98, "Example", 2)]).ToJson())!;
        Assert.Equal((read, (double?)98.0, "ab12"), ServicePicker.Health(m.Sensors, 2));
        Assert.Equal((DriveHealth.Unknown, (double?)null, ""), ServicePicker.Health(m.Sensors, 1));
        Assert.Equal((DriveHealth.Unknown, (double?)null, ""), ServicePicker.Health(m.Sensors, null));
    }

    [Fact]
    public void More_bad_sectors_bring_a_seen_warning_back()
    {
        var a = new Assessor(); var s = new Settings();
        int Issues(double? sectors, double at) => a.Assess(With(Drive(DriveHealth.Caution) with { Sectors = sectors }), s, S(at)).Issues.Count;
        Assert.Equal(1, Issues(16, 0));
        Assert.Empty(s.SeenCounts);
        s.SeenHealth.Add("u1");
        Assert.Equal((0, 0), (Issues(null, 1), Issues(16, 2)));
        s = Settings.FromJson(s.ToJson());
        Assert.Equal(16, s.SeenCounts["u1"]);
        // Fewer are possible, a pending one can be read again: the number of the click stays.
        Assert.Equal((0, 0, 0), (Issues(12, 3), Issues(16, 4), Issues(null, 5)));
        Assert.Equal((1, 1), (Issues(17, 6), Issues(17, 7)));
        Assert.Equal((0, 0), (s.SeenHealth.Count, s.SeenCounts.Count));
        // Seen once more: from now on 17 is known.
        s.SeenHealth.Add("u1");
        Assert.Equal((0, 0, 1), (Issues(17, 8), Issues(17, 9), Issues(18, 10)));
    }

    [Fact]
    public void Sectors_come_from_the_service()
    {
        SensorMessage m = SensorMessage.FromJson(new SensorMessage("1", null, [new("/h/0/sectors/05", "disk", "sectors", "Reallocated sectors", 16, "Example", 1), new("/h/0/sectors/c5", "disk", "sectors", "Pending sectors", 2, "Example", 1), new("/n/0/l", "disk", "life", "Life", 98, "Example", 2)]).ToJson())!;
        Assert.Equal((18.0, null, null), (ServicePicker.Sectors(m.Sensors, 1), ServicePicker.Sectors(m.Sensors, 2), ServicePicker.Sectors(m.Sensors, null)));
    }

    [Theory] [InlineData("[\"ram\"]", false)] [InlineData("[]", true)] [InlineData("[\"mem\"]", false)]
    public void The_old_second_switch_of_the_memory_hides_its_section(string hidden, bool shown)
    {
        Settings s = Settings.FromJson($$"""{"Look":2,"Hidden":{{hidden}}}""");
        Assert.Equal((shown, true), (s.Shows("mem"), s.Shows("ram")));
    }

    [Fact]
    public void The_serial_number_is_not_told()
    {
        string unit = HealthReadings.Unit("S6B0NL0T9", "Example SSD");
        Assert.Equal((16, unit), (unit.Length, HealthReadings.Unit(" S6B0NL0T9 ", "Example SSD ")));
        Assert.NotEqual(unit, HealthReadings.Unit("S6B0NL0T8", "Example SSD"));
        Assert.DoesNotContain("S6B0", unit, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Highest_value_belongs_to_one_sensor()
    {
        var p = new Peak(); var at = new DateTime(2027, 1, 5);
        p.Add(70, at, "a"); p.Add(60, at.AddHours(1), "a"); p.Add(null, at.AddHours(2), "b");
        Assert.Equal((70.0, at), (p.Value!.Value, p.At));
        p.Add(50, at.AddHours(3), "b");
        Assert.Equal((50.0, at.AddHours(3)), (p.Value!.Value, p.At));
    }
}

public class DriveRecordTests
{
    // A healthy hard disk: errors, spin-up, reallocated, hours, temperature of the air, temperature, pending, uncorrectable.
    static RecordLine[] Disk(uint reallocated = 0, uint pending = 0, uint uncorrectable = 0, byte value = 200) =>
        [new(0x01, 200, 51, 0), new(0x03, 180, 21, 7900), new(0x05, value, 140, reallocated), new(0x09, 45, 0, 40000), new(0xBE, 40, 45, 60), new(0xC2, 30, 45, 50), new(0xC5, 200, 0, pending), new(0xC6, 100, 0, uncorrectable)];

    [Fact]
    public void A_count_of_sectors_needs_two_readings()
    {
        var r = new SectorReadings();
        (bool, uint?) Read(uint n) => (r.Add(DriveRecord.Sectors(Disk(reallocated: n))), r.Settled.TryGetValue(DriveRecord.Reallocated, out uint now) ? now : null);
        Assert.Equal((false, null), Read(16));
        Assert.Equal((false, 16u), Read(16));
        // One wrong reading changes nothing, a number that keeps growing is followed.
        Assert.Equal((false, 16u), Read(9000));
        Assert.Equal((false, 16u), Read(16));
        Assert.Equal((false, 16u), Read(17));
        Assert.Equal((true, 17u), Read(20));
        Assert.Equal((true, 20u), Read(20));
        // One that is too low neither: otherwise the right number after it would look like more.
        Assert.Equal((false, 20u), Read(2));
        Assert.Equal((false, 20u), Read(20));
        Assert.Equal((false, 20u), Read(19));
        Assert.Equal((false, 19u), Read(18));
    }

    [Theory] [InlineData(16, 16)] [InlineData(0x20010, 16)] [InlineData(0, 0)] [InlineData(0x20000, 0x20000)]
    public void Two_numbers_in_the_line_of_replaced_sectors_are_told_apart(uint raw, uint sectors) =>
        Assert.Equal((sectors, sectors > 0 ? DriveHealth.Caution : DriveHealth.Good), (DriveRecord.Sectors(Disk(reallocated: raw))[DriveRecord.Reallocated], DriveRecord.Judge(Disk(reallocated: raw), false)));

    [Fact]
    public void Sectors_the_disk_does_not_count_are_missing() =>
        Assert.Equal([DriveRecord.Pending], DriveRecord.Sectors([new(0x05, 100, 0, uint.MaxValue), new(0xC5, 100, 0, 3), new(0x09, 1, 0, 86000)]).Keys);

    [Fact]
    public void Bad_sectors_are_a_caution_and_a_threshold_a_failure()
    {
        // Temperatures below their threshold do not count here.
        Assert.Equal(DriveHealth.Good, DriveRecord.Judge(Disk(), false));
        Assert.Equal(DriveHealth.Caution, DriveRecord.Judge(Disk(reallocated: 1), false));
        Assert.Equal(DriveHealth.Caution, DriveRecord.Judge(Disk(pending: 8), false));
        Assert.Equal(DriveHealth.Caution, DriveRecord.Judge(Disk(uncorrectable: 1), false));
        Assert.Equal(DriveHealth.Good, DriveRecord.Judge(Disk(value: 140), false));
        Assert.Equal(DriveHealth.Bad, DriveRecord.Judge(Disk(reallocated: 900, value: 139), false));
    }

    [Fact]
    public void Without_thresholds_the_sectors_still_count()
    {
        RecordLine[] bare = [.. Disk(pending: 1).Select(l => l with { Threshold = 0 })];
        Assert.Equal(DriveHealth.Caution, DriveRecord.Judge(bare, false));
        Assert.Equal(DriveHealth.Good, DriveRecord.Judge([.. bare.Select(l => l with { Raw = 0 })], false));
    }

    [Fact]
    public void What_is_not_counted_is_not_known()
    {
        Assert.Equal(DriveHealth.Unknown, DriveRecord.Judge([], false));
        Assert.Equal(DriveHealth.Unknown, DriveRecord.Judge([new(0x09, 45, 0, 40000)], false));
        Assert.Equal(DriveHealth.Unknown, DriveRecord.Judge([new(0x05, 100, 0, uint.MaxValue)], false));
        Assert.Equal(DriveHealth.Good, DriveRecord.Judge([new(0x05, 100, 0, uint.MaxValue), new(0xC5, 100, 0, 0)], false));
    }

    [Fact]
    public void An_ssd_is_judged_by_its_thresholds_only()
    {
        Assert.Equal(DriveHealth.Good, DriveRecord.Judge(Disk(reallocated: 12), true));
        Assert.Equal(DriveHealth.Bad, DriveRecord.Judge(Disk(value: 10), true));
        Assert.Equal(DriveHealth.Unknown, DriveRecord.Judge([new(0x05, 100, 0, 0)], true));
        // Its spare room is used up, everything else is fine; and it is warm.
        Assert.Equal(DriveHealth.Bad, DriveRecord.Judge([new(0x05, 100, 10, 0), new(0xE8, 9, 10, 0)], true));
        Assert.Equal(DriveHealth.Good, DriveRecord.Judge([new(0x05, 100, 10, 0), new(0xBE, 40, 45, 0), new(0xC2, 40, 45, 0)], true));
    }

    [Fact]
    public void A_life_of_nothing_needs_a_line_that_says_so()
    {
        Assert.True(DriveRecord.Knows(41, []));
        Assert.False(DriveRecord.Knows(0, [new(0x05, 100, 10, 0), new(0xE8, 100, 10, 0)]));
        Assert.True(DriveRecord.Knows(0, [new(0x05, 100, 10, 0), new(0xE7, 0, 10, 0)]));
    }

    [Fact]
    public void Only_a_sure_threshold_counts()
    {
        Dictionary<byte, byte> first = new() { [0x01] = 51, [0x05] = 140, [0x07] = 200 };
        DriveRecord.Trust(first, [(0x01, 0), (0x05, 0), (0x07, 200), (0x09, 0)]);
        Assert.Equal(new byte[] { 0x01, 0x05 }, first.Keys.Order());
        // A byte the maker uses for itself later on.
        DriveRecord.Trust(first, [(0x01, 3), (0x05, 0)]);
        DriveRecord.Trust(first, [(0x01, 0), (0x05, 0)]);
        Assert.Equal(new byte[] { 0x05 }, first.Keys);
    }
}

public class DiskNumberTests
{
    static byte[] Answer(params int[] parts) => [.. parts.SelectMany(BitConverter.GetBytes)];

    [Fact]
    public void Only_a_real_disk_has_a_number()
    {
        Assert.Equal(0, DiskNumber.Read(Answer(7, 0, 3)));
        Assert.Equal(2, DiskNumber.Read(Answer(7, 2, 1)));
        // A cloud drive, a drive for discs, a disk without a number, half an answer.
        Assert.Null(DiskNumber.Read(Answer(8, 0, -1)));
        Assert.Null(DiskNumber.Read(Answer(2, 0, -1)));
        Assert.Null(DiskNumber.Read(Answer(7, -1, 0)));
        Assert.Null(DiskNumber.Read(Answer(7, 0)));
        Assert.Null(DiskNumber.Read([]));
    }

    [Fact]
    public void The_service_sees_a_disk_without_knowing_its_health()
    {
        SensorValue[] all = [new("/hdd/2", "disk", "present", "Disk", 1, "Example", 2)];
        Assert.True(ServicePicker.Sees(all, 2));
        Assert.Equal(DriveHealth.Unknown, ServicePicker.Health(all, 2).Health);
        Assert.False(ServicePicker.Sees(all, 0));
        Assert.False(ServicePicker.Sees(all, null));
    }
}

public class HardwareTests
{
    [Theory]
    [InlineData("AMD Ryzen 7 8845HS w/ Radeon 780M Graphics", "Ryzen 7 8845HS")]
    [InlineData("AMD Ryzen 7 7800X3D 8-Core Processor            ", "Ryzen 7 7800X3D")]
    [InlineData("Intel(R) Core(TM) i7-9700K CPU @ 3.60GHz", "Core i7-9700K")]
    [InlineData("13th Gen Intel(R) Core(TM) i7-13700K", "Core i7-13700K")]
    [InlineData("Intel(R) Core(TM) Ultra 7 155H", "Core Ultra 7 155H")]
    [InlineData("AMD Radeon(TM) 780M Graphics", "Radeon 780M")]
    [InlineData("NVIDIA GeForce RTX 4070 Ti SUPER", "GeForce RTX 4070 Ti SUPER")]
    [InlineData("Intel(R) UHD Graphics 770", "UHD Graphics 770")]
    [InlineData("AMD Radeon(TM) Graphics", "Radeon")]
    [InlineData("Intel(R) Graphics", "Intel")]
    [InlineData("", "")] [InlineData(null, "")]
    public void Short_names(string? whole, string expected) => Assert.Equal(expected, HardwareName.Short(whole));

    static byte[] Module(ushort size, byte type, ushort speed, ushort now, uint large = 0)
    {
        var s = new byte[0x5C];
        (s[0], s[1], s[0x12]) = (17, (byte)s.Length, type);
        BitConverter.TryWriteBytes(s.AsSpan(0x0C), size); BitConverter.TryWriteBytes(s.AsSpan(0x15), speed); BitConverter.TryWriteBytes(s.AsSpan(0x20), now); BitConverter.TryWriteBytes(s.AsSpan(0x1C), large);
        return [.. s, .. "DIMM 0\0BANK 0\0\0"u8];
    }
    static byte[] Table(params byte[][] parts) => [.. new byte[8], 0, 4, 0, 0, 0, 0, .. parts.SelectMany(p => p), 127, 4, 0, 0, 0, 0];

    [Fact]
    public void Memory_of_the_board()
    {
        MemoryModules m = MemoryModules.Read(Table(Module(16384, 0x22, 5600, 5200), Module(0, 2, 0, 0), Module(16384, 0x22, 5600, 5200)))!;
        Assert.Equal(("DDR5", 5200, "2 × 16 GB"), (m.Type, m.Speed, m.Sizes));
        m = MemoryModules.Read(Table(Module(0x7FFF, 0x1A, 3200, 0, 65536), Module(8192, 0x1A, 2666, 0)))!;
        Assert.Equal(("DDR4", 2666, "1 × 64, 1 × 8 GB"), (m.Type, m.Speed, m.Sizes));
        m = MemoryModules.Read(Table(Module(4096, 2, 0, 0)))!;
        Assert.Equal((null, null, "1 × 4 GB"), (m.Type, m.Speed, m.Sizes));
    }

    [Fact]
    public void Damaged_memory_table_gives_nothing()
    {
        Assert.Null(MemoryModules.Read([]));
        Assert.Null(MemoryModules.Read(Table()));
        byte[] good = Table(Module(16384, 0x22, 5600, 5600));
        for (int cut = 0; cut < good.Length; cut++) MemoryModules.Read(good.AsSpan(0, cut));
        Assert.Null(MemoryModules.Read([.. new byte[8], 17, 0, 0, 0]));
        Assert.Null(MemoryModules.Read([.. new byte[8], 17, 200, 0, 0]));
    }
}

public class DiagnosticsTests
{
    [Fact]
    public void A_name_cannot_begin_a_line_of_its_own()
    {
        string text = Diagnostics.Write("PC Panel 1.0.0", [("Drives", [new("C SSD", "Model\r\nLast lines of the log", "a\nb")])], [], []);
        Assert.Contains("ModelLast lines of the log  ab", text);
        Assert.DoesNotContain("\nLast lines", text);
    }

    [Fact]
    public void Lines_stand_in_columns_and_nothing_private_is_left()
    {
        string text = Diagnostics.Write("PC Panel 1.0.0", [("Processor", [new("temperature", "64°", "service"), new("fan", "1450")]), ("Empty", [])],
            ["12:00:00 window HwndWrapper[SecretApp;;3ac0] was under the panel: sent back", "12:00:01 ERROR System.IO.IOException: 'C:\\Users\\Some Body\\AppData\\Local\\PcPanel\\settings.json' on MY-PC", "12:00:02 no answer from 192.168.7.20, fe80::1c2b:3d4e:5f60, 10-7B-44-AA-BB-CC, a.b@example.org", "12:00:03 \\\\server\\share and new york, Ankara-Office VPN", "12:00:04 could not open https://weather.example/en/48.8534/2.3488?day=1"],
            ["MY-PC", "Some Body", "York", "New York", "Ankara-Office VPN", null, "", " ", "x"]);
        Assert.Contains("  temperature  64°   service\n", text.Replace("\r", ""));
        Assert.DoesNotContain("Empty", text);
        foreach (string gone in new[] { "Some Body", "MY-PC", "192.168", "fe80", "10-7B", "example.org", "server", "share", "york", "Ankara", "SecretApp", "48.85" }) Assert.DoesNotContain(gone, text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("C:\\Users\\...\\AppData\\Local\\PcPanel\\settings.json", text);
        Assert.Contains("12:00:01 ERROR System.IO.IOException", text);
    }

    [Fact]
    public void Versions_times_and_words_with_a_name_inside_stay()
    {
        const string Line = "driver 32.0.32031.5009, 09:12:44, Datalogger, /amdcpu/0/temperature/2, Core (Tctl/Tdie)";
        Assert.Equal(Line, Diagnostics.Clean(Line, ["DATA", "logger", "core2"]));
    }
}

public class HourTests
{
    static readonly DateTime Start = new(2027, 1, 5, 9, 0, 0, DateTimeKind.Utc);
    static DateTime S(double seconds) => Start.AddSeconds(seconds);
    static double?[] End(HourLog h, int count) => [.. Enumerable.Range(HourLog.Points - count, count).Select(i => h[i])];

    static HourLog Fill(params double?[] points)
    {
        var h = new HourLog();
        for (int i = 0; i < points.Length; i++) h.Add(points[i], S(i * 10));
        h.Add(null, S(points.Length * 10));
        return h;
    }

    [Fact]
    public void A_point_is_the_highest_of_ten_seconds()
    {
        var h = new HourLog();
        for (int s = 0; s < 20; s++) h.Add(s == 4 ? 88 : 50, S(s));
        // The second ten seconds are not finished yet.
        Assert.Equal([null, 88], End(h, 2));
        int version = h.Version;
        h.Add(99, S(19.5));
        Assert.Equal(version, h.Version);
        h.Add(50, S(20));
        Assert.Equal([88, 99], End(h, 2));
        Assert.NotEqual(version, h.Version);
        Assert.Equal(99, h.Highest);
    }

    [Fact]
    public void Sleep_leaves_a_gap_and_an_hour_later_nothing_old_is_left()
    {
        var h = new HourLog();
        h.Add(60, S(0)); h.Add(61, S(10)); h.Add(62, S(70)); h.Add(63, S(80));
        Assert.Equal([60, 61, null, null, null, null, null, 62], End(h, 8));
        h.Add(40, S(80 + 5 * 3600)); h.Add(40, S(90 + 5 * 3600));
        Assert.Equal(40, h.Highest);
        Assert.Null(h[HourLog.Points - 2]);
    }

    [Fact]
    public void Ten_seconds_without_a_reading_stay_empty()
    {
        var h = new HourLog();
        h.Add(60, S(9)); h.Add(70, S(21)); h.Add(65, S(30));
        Assert.Equal([60, null, 70], End(h, 3));
    }

    [Fact]
    public void Points_know_their_time()
    {
        var h = new HourLog();
        Assert.Null(h.TimeOf(0));
        h.Add(60, S(3)); h.Add(61, S(14));
        // The point of the first ten seconds is finished; its time does not move with the seconds.
        Assert.Equal((S(0), S(10), S(10 - 3600)), (h.TimeOf(HourLog.Points - 1), h.TimeOf(HourLog.Points), h.TimeOf(0)));
        h.Add(61, S(19));
        Assert.Equal(S(0), h.TimeOf(HourLog.Points - 1));
        // After the clock was set back the newest time is right again.
        h.Add(62, S(-7195)); h.Add(62, S(-7185));
        Assert.Equal(S(-7190), h.TimeOf(HourLog.Points));
    }

    [Fact]
    public void Another_sensor_begins_a_new_line_and_the_load_goes_on()
    {
        var h = new Hour();
        h.Add(90, 50, S(0), "a"); h.Add(91, 51, S(10), "a"); h.Add(null, 52, S(20), "none"); h.Add(40, 53, S(30), "b"); h.Add(41, 54, S(40), "b");
        Assert.Equal([null, null, null, 40], End(h.Temperature, 4));
        Assert.Equal([50, 51, 52, 53], End(h.Load, 4));
        Assert.Equal(h.Load.TimeOf(0), h.Temperature.TimeOf(0));
    }

    [Fact]
    public void A_clock_that_is_set_back_does_not_stop_the_hour()
    {
        var h = new HourLog();
        h.Add(60, S(0)); h.Add(61, S(10)); h.Add(62, S(-7200)); h.Add(63, S(-7190)); h.Add(64, S(-7180));
        Assert.Equal([60, 62, 63], End(h, 3));
    }

    [Fact]
    public void Nothing_read_is_nothing_shown()
    {
        HourLog h = Fill(null, null, null);
        Assert.Null(h.Highest);
        Assert.Empty(h.Above(new Limit(80, 90)));
        h = Fill(50, 60);
        h.Clear();
        Assert.Null(h.Highest);
    }

    [Fact]
    public void Parts_above_the_limit()
    {
        var limit = new Limit(80, 90);
        const int End = HourLog.Points;
        Assert.Empty(Fill(79, 79.9).Above(limit));
        Assert.Equal([(End - 3, End - 2, Level.Amber)], Fill(70, 80, 85, 70).Above(limit));
        // Half a minute below stays one part, more than a minute does not; one red point makes its part red.
        Assert.Equal([(End - 6, End - 1, Level.Red)], Fill(85, 79, 79, 79, 91, 85).Above(limit));
        Assert.Equal([(End - 9, End - 9, Level.Amber), (End - 1, End - 1, Level.Red)], Fill(85, 70, 70, 70, 70, 70, 70, 70, 95).Above(limit));
        // Across a gap nobody knows what was.
        Assert.Equal([(End - 3, End - 3, Level.Amber), (End - 1, End - 1, Level.Amber)], Fill(85, null, 85).Above(limit));
    }
}
