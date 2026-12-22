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
    [Theory]
    [InlineData("#221d33")] [InlineData("#f3f5f8")] [InlineData("#8c8c8c")] [InlineData("#ffffff")] [InlineData("#000000")]
    public void Every_theme_color_is_readable_on_any_background(string background)
    {
        Rgb bg = Rgb.Parse(background);
        foreach (string theme in Themes.Names)
            foreach (string color in Themes.Get(theme).Colors.Values)
                Assert.True(Rgb.Parse(color).ReadableOn(bg, 4.5).Contrast(bg) >= 4.5, $"{theme} {color} on {background}");
    }

    [Fact] public void Good_color_stays_unchanged() => Assert.Equal("#c5b0ff", Rgb.Parse("#c5b0ff").ReadableOn(Rgb.Parse("#221d33"), 4.5).ToString());
}

public class SettingsTests
{
    [Fact]
    public void Survives_saving_and_loading()
    {
        var s = new Settings { Theme = "Pine", Opacity = 80, Fahrenheit = true };
        s.Hidden.Add("cpugraph"); Settings.Move(s.Order, 2, 0); s.SizeFor("3840x2160").FontSize = 18; s.DriveKinds["E"] = DriveKind.Hdd;
        Settings t = Settings.FromJson(s.ToJson());
        Assert.Equal(s.ToJson(), t.ToJson());
        Assert.Equal("gpu", t.Order[0]);
        Assert.Equal(18, t.SizeFor("3840x2160").FontSize);
        Assert.Equal(14, t.SizeFor("3440x1440").FontSize);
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
        Assert.True(s.Opacity >= 75);
    }

    [Fact]
    public void Dragging_down_and_up()
    {
        List<string> l = ["a", "b", "c", "d"];
        Assert.True(Settings.Move(l, 0, 2)); Assert.Equal("bcad", string.Concat(l));
        Assert.True(Settings.Move(l, 3, 0)); Assert.Equal("dbca", string.Concat(l));
        Assert.False(Settings.Move(l, 0, 9));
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
        Assert.Equal(Level.Ok, a.Assess(Base(87), set, S(20))["cpu"]);
    }

    [Fact]
    public void Lost_vpn_is_shown_first_when_sensors_are_missing_too()
    {
        var a = new Assessor(); var set = new Settings();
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
    public void Choices_leave_out_helpers_of_Windows() =>
        Assert.Equal(["Bluetooth Network Connection", "Ethernet", "ProtonVPN", "Tailscale", "vEthernet (WSL (Hyper-V firewall))", "Wi-Fi 2"], AdapterPicker.Choices(Example));

    [Fact]
    public void Chosen_vpn_warns_even_when_it_was_never_connected()
    {
        var s = new Snapshot { Sensors = FeedState.Live, MemoryUsed = 1, MemoryTotal = 2, Adapters = [new("vpn", "Mullvad", false, false, null, null, null, null, new(), new())] };
        Assert.Empty(new Assessor().Assess(s, new Settings(), TimeSpan.Zero).Issues);
        Assert.Equal(IssueKind.Vpn, Assert.Single(new Assessor().Assess(s, new Settings { VpnAdapter = "Mullvad" }, TimeSpan.Zero).Issues).Kind);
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

    [Fact]
    public void Many_drives_go_to_more_rows()
    {
        Assert.Equal([1, 1, 2, 3, 4, 3, 3], Enumerable.Range(0, 7).Select(DiskActivity.Columns));
        Assert.Equal([3, 5, 6], new[] { 3, 4, 5, 6 }.Where(DiskActivity.HasWord));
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
        Assert.Equal(new ProgramUse("chrome", 20), Assert.Single(cpu));
        Assert.Equal(["chrome", "b"], mem.Select(m => m.Name));
    }
}

public class WindowsPartsTests
{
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
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = old; }
    }

    [Fact] public void No_minus_zero() => Assert.Equal("0°", Format.ShortTemperature(-0.3, false));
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
