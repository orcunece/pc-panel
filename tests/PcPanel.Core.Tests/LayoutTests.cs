using PcPanel.Core;
using Xunit;

public class LayoutTests
{
    static string Show(IEnumerable<string> order, params string[] hidden) => string.Join(" ", Layout.Cards(order, id => !hidden.Contains(id)).Select(r => string.Join("+", r)));

    [Fact]
    public void Processor_and_graphics_share_a_row()
    {
        Assert.Equal("weather cpu+gpu mem battery power net disk", Show(Settings.SectionIds));
        Assert.Equal("weather cpu+gpu mem power", Show(["weather", "cpu", "mem", "gpu", "power", "more"]));
        Assert.Equal("gpu+cpu mem", Show(["gpu", "mem", "cpu"]));
    }

    [Fact]
    public void One_of_them_alone_has_its_own_row()
    {
        Assert.Equal("cpu mem", Show(["cpu", "mem", "gpu"], "gpu"));
        Assert.Equal("mem gpu", Show(["cpu", "mem", "gpu"], "cpu"));
        Assert.Empty(Layout.Cards(["more"], _ => true));
    }

    [Fact]
    public void Long_program_names_leave_room_for_two()
    {
        Assert.Equal(3, Layout.NamedPrograms(["chrome", "Code", "explorer", "x"]));
        Assert.Equal(2, Layout.NamedPrograms(["Adobe Premiere Pro", "Ableton Live 12 Suite", "SearchProtocolHost"]));
        Assert.Equal(2, Layout.NamedPrograms(["Adobe Premiere Pro", "Ableton Live 12 Suite"]));
        Assert.Equal(0, Layout.NamedPrograms([]));
    }

    [Fact]
    public void Many_cities_use_their_short_names()
    {
        City c = new() { Name = "San Francisco", Short = "SFO" };
        Assert.Equal("San Francisco", Layout.CityLabel(c, false, 2));
        Assert.Equal("SFO", Layout.CityLabel(c, false, 3));
        Assert.Equal("San Francisco", Layout.CityLabel(c, true, 5));
        Assert.Equal("Rome", Layout.CityLabel(new() { Name = "Rome" }, false, 5));
    }

    [Theory] [InlineData(0, 59)] [InlineData(40, 19)] [InlineData(59, 0)] [InlineData(4000, 0)]
    public void Graph_has_the_color_of_the_warning_since_it_began(double seconds, int from) => Assert.Equal(from, Layout.WarnFrom(TimeSpan.FromSeconds(seconds)));

    [Fact] public void Without_a_warning_no_part_is_colored() => Assert.Equal(History.Length, Layout.WarnFrom(null));

    [Theory] [InlineData(5, 0, 0, 5)] [InlineData(9.9, 0, 0, 5)] [InlineData(47, 0, 0, 40)] [InlineData(61, 0, 1, 0)] [InlineData(4330, 1, 12, 0)] [InlineData(90000, 25, 0, 0)]
    public void Time_of_a_warning_does_not_change_every_second(double seconds, int h, int m, int s) => Assert.Equal((h, m, s), Layout.Lasting(TimeSpan.FromSeconds(seconds)));
}

public class CardTests
{
    // How much lower the panel gets without each part. With everything it is 1211 units high, as on a PC with a graphics card.
    static readonly Dictionary<string, int> Saves = new() { ["cpulist"] = 0, ["gpulist"] = 85, ["memlist"] = 26, ["power"] = 89, ["battery"] = 0, ["drives"] = 52, ["forecast"] = 107, ["net"] = 95, ["mem"] = 28, ["head"] = 76, ["weather"] = 52, ["cpugraph"] = 0, ["gpugraph"] = 70 };

    static string Without(double room, bool shrink = true, params (string Section, CardSize Size)[] sizes) => string.Join(" ",
        CardSizes.Fit(id => sizes.FirstOrDefault(s => s.Section == id).Size, shrink, w => 1211 - w.Sum(p => Saves[p]) + CardSizes.Warning(8) <= room).Order(StringComparer.Ordinal));

    [Theory]
    [InlineData(1368, "")] [InlineData(1008, "cpulist forecast gpulist memlist power")] [InlineData(800, "cpulist drives forecast gpulist mem memlist net power")]
    [InlineData(300, "battery cpugraph cpulist drives forecast gpugraph gpulist head mem memlist net power weather")]
    public void Cards_get_smaller_in_a_fixed_order(double room, string without) => Assert.Equal(without, Without(room));

    [Fact]
    public void The_battery_gets_small_after_the_power()
    {
        string With(double room) => string.Join(" ", CardSizes.Fit(_ => CardSize.Auto, true, w => 1284 - w.Sum(p => p == "battery" ? 29 : Saves[p]) + CardSizes.Warning(8) <= room).Order(StringComparer.Ordinal));
        Assert.Equal("cpulist gpulist memlist power", With(1151));
        Assert.Equal("battery cpulist gpulist memlist power", With(1122));
    }

    [Fact]
    public void A_later_step_brings_an_earlier_part_back()
    {
        // The drives had to go before the forecast. Without it there is room for them again.
        Assert.Equal("cpulist drives gpulist memlist power", Without(1030));
        Assert.Equal("cpulist forecast gpulist memlist power", Without(1008));
        // In a weather card of one row there is no place for the forecast.
        foreach (double room in Enumerable.Range(30, 110).Select(i => i * 10.0))
        {
            string[] w = Without(room).Split(' ');
            Assert.False(w.Contains("weather") && !w.Contains("forecast"));
            Assert.False(w.Contains("mem") && !w.Contains("memlist"));
            Assert.False(w.Contains("gpugraph") && !w.Contains("gpulist"));
        }
    }

    [Fact]
    public void The_person_decides_first()
    {
        Assert.Equal("drives", Without(5000, sizes: ("disk", CardSize.Small)));
        // A large weather card keeps its forecast, another card gives way.
        Assert.Equal("cpulist gpulist memlist net power", Without(1008, sizes: ("weather", CardSize.Large)));
        // A large card gives way only when all others are small already.
        Assert.DoesNotContain("net", Without(792, sizes: ("net", CardSize.Large)));
        Assert.Contains("net", Without(300, sizes: ("net", CardSize.Large)));
        // Scrolling was chosen: nothing gets smaller by itself.
        Assert.Equal("", Without(792, shrink: false));
        Assert.Equal("head", Without(792, false, ("head", CardSize.Small)));
    }

    static string Values(Settings s, string section = "gpu", bool small = false, bool power = true, params string[] missing) => string.Join(" ", CardValues.Shown(s, section, id => !missing.Contains(id), power, small));

    [Fact]
    public void Default_values_of_the_cards()
    {
        var s = new Settings();
        Assert.Equal("gpufan vram gpuclock gpusoc", Values(s));
        Assert.Equal("gpufan vram", Values(s, small: true));
        // Graphics inside the processor has no fan.
        Assert.Equal("vram gpuclock", Values(s, small: true, missing: "gpufan"));
        Assert.Equal("cpuclock cpufan", Values(s, "cpu"));
        // Without a card of its own the power stands here.
        Assert.Equal("cpuclock cpufan cpupower", Values(s, "cpu", power: false));
    }

    [Fact]
    public void A_person_puts_values_on_a_card()
    {
        var s = new Settings();
        foreach (string id in (string[])["gpuvolt", "gpumax", "gpupw"]) CardValues.Set(s, id, true);
        // Four and the memory: the fifth waits.
        Assert.Equal("gpufan vram gpuclock gpusoc gpupw", Values(s));
        CardValues.Set(s, "gpusoc", false);
        CardValues.Set(s, "gpupw", false);
        Assert.Equal("gpufan vram gpuclock gpumax gpuvolt", Values(s = s.Clone()));
        Assert.True(CardValues.NeedsMore(s));
        Settings.Move(s.GpuOrder, s.GpuOrder.IndexOf("gpuvolt"), 0);
        Assert.Equal("gpuvolt gpufan", Values(s, small: true));
        // Taken off the card it is only in Details again, which has a switch of its own.
        CardValues.Set(s, "gpuvolt", false);
        Assert.True(s.Shows("gpuvolt") && !CardValues.NeedsMore(s));
        // A row hidden in Details stays hidden there, whatever happens on the card.
        s.Hidden.Add("gpumclk");
        CardValues.Set(s, "gpumclk", true);
        Assert.True(CardValues.On(s, "gpumclk", true) && !s.Shows("gpumclk"));
        CardValues.Set(s, "gpumclk", false);
        Assert.False(CardValues.On(s, "gpumclk", true) || s.Shows("gpumclk"));
        // Switched off stays off, also without a card for the power.
        Assert.DoesNotContain("gpupw", Values(s, power: false));
    }

    [Fact]
    public void Unknown_words_in_the_file_do_no_harm()
    {
        Settings s = Settings.FromJson("""{"Look":2,"Sizes":{"net":"Small","moon":"Large","disk":9},"OnCard":["gpuvolt","moon",null],"GpuOrder":["vram","moon"],"Hidden":["gpufan"]}""");
        Assert.Equal((CardSize.Small, CardSize.Auto, 1), (s.SizeOf("net"), s.SizeOf("disk"), s.Sizes.Count));
        Assert.Equal(["gpuvolt"], s.OnCard);
        Assert.Equal(CardValues.Gpu.Order(), s.GpuOrder.Order());
        // Hidden in Details before 0.12.0: it stays off the card.
        Assert.Equal("vram gpuclock gpusoc gpuvolt", Values(s));
    }
}

public class ClickTests
{
    static string Of(string section, string value) { var s = new Settings(); s.Opens[section] = value; return ClickTargets.Of(s.Clone(), section); }

    [Fact]
    public void Without_a_choice_the_usual_tool_opens()
    {
        var s = new Settings();
        Assert.Equal(["taskmgr", "taskmgr", "maker", "taskmgr", "netcenter", "explorer", "forecast"], new[] { "cpu", "mem", "gpu", "power", "net", "disk", "weather" }.Select(c => ClickTargets.Of(s, c)));
    }

    [Theory]
    [InlineData("gpu", "taskmgr", true)] [InlineData("gpu", "nothing", true)] [InlineData("gpu", @"file:C:\Tools\Tuner.exe", true)] [InlineData("disk", @"file:\\nas\films", true)] [InlineData("weather", "web:https://example.org/", true)]
    [InlineData("gpu", "forecast", false)] [InlineData("gpu", "file:calc.exe", false)] [InlineData("gpu", @"file:\\?\C:\x", false)] [InlineData("cpu", "file:C:\\a\"b", false)] [InlineData("weather", "web:file:///C:/x", false)] [InlineData("weather", "web:javascript:alert(1)", false)] [InlineData("gpu", "", false)]
    public void Only_what_makes_sense_is_opened(string section, string value, bool ok) => Assert.Equal(ok ? value : ClickTargets.For(section)[0], Of(section, value));

    [Theory]
    [InlineData("example.org", "https://example.org/")] [InlineData(" http://192.168.0.1:8123/lovelace ", "http://192.168.0.1:8123/lovelace")] [InlineData("http://homeassistant/", "http://homeassistant/")] [InlineData("HTTPS://Example.org/A?b=1", "https://example.org/A?b=1")]
    [InlineData("", null)] [InlineData("weather", null)] [InlineData("ftp://example.org", null)] [InlineData("file:///C:/x", null)] [InlineData("https://a:b@example.org", null)] [InlineData("javascript:alert(1)", null)]
    public void A_typed_page_becomes_an_address(string typed, string? address) => Assert.Equal(address, ClickTargets.Address(typed));

    [Theory] [InlineData(@"file:C:\Tools\MSI Tuner.exe", "MSI Tuner")] [InlineData(@"file:C:\Data.d\", "Data.d")] [InlineData(@"folder:D:\Tools.exe", "Tools.exe")] [InlineData(@"folder:C:\", "C:")] [InlineData(@"file:\\nas\films", "films")] [InlineData("web:https://www.example.org/a/b", "www.example.org")] [InlineData("taskmgr", "")]
    public void The_menu_gets_a_short_name(string value, string name) => Assert.Equal(name, ClickTargets.NameOf(value));
}

public class HabitTests
{
    static readonly DateTime Late = new(2027, 1, 5, 16, 8, 9), Night = new(2027, 1, 5, 0, 5, 0);

    [Fact]
    public void Twelve_hours_in_both_languages()
    {
        Assert.Equal(("16:08", "4:08 PM", "4:08 ÖS"), (Format.Time(Late, false, "en"), Format.Time(Late, true, "en"), Format.Time(Late, true, "tr")));
        Assert.Equal(("00:05", "12:05 AM", "12:08 PM"), (Format.Time(Night, false, "en"), Format.Time(Night, true, "en"), Format.Time(Late.AddHours(-4), true, "en")));
        Assert.Equal(("5.1. 16:08", "1/5 4:08 PM", "5.1. 4:08 ÖS"), (Format.DayTime(Late, false, "en"), Format.DayTime(Late, true, "en"), Format.DayTime(Late, true, "tr")));
    }

    [Fact]
    public void Miles_inches_and_bits()
    {
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        Assert.Equal(("16", "10"), (Format.Wind(16.1, false), Format.Wind(16.1, true)));
        Assert.Equal(("1", "0.04", "0", "1.5", "38"), (Format.Rain(1, false), Format.Rain(1, true), Format.Rain(0, true), Format.Rain(38.1, true), Format.Rain(38.1, false)));
        // 1 MB is 1024 x 1024 bytes, a megabit a million bits: a line of 100 Mbit/s shows 11.9 MB/s.
        Assert.Equal(("11.9", "100", "100"), (Format.Rate(12_500_000), Format.Rate(12_500_000, true), Format.Peak(12_500_000, true)));
        Assert.Equal(Format.None, Format.Rate(null, true));
    }

    [Fact]
    public void Old_files_have_one_choice_for_all_temperatures()
    {
        Settings f = Settings.FromJson("""{"Look":2,"Fahrenheit":true}"""), c = Settings.FromJson("""{"Look":2,"Fahrenheit":true,"PcFahrenheit":false}""");
        Assert.Equal((true, true), (f.Fahrenheit, f.PcFahrenheit));
        Assert.Equal((true, false), (c.Fahrenheit, c.PcFahrenheit));
        Assert.False(Settings.FromJson("""{"Look":2}""").PcFahrenheit);
    }

    [Theory] [InlineData(false, "h:mm tt", true, true)] [InlineData(true, "HH:mm", false, false)] [InlineData(true, "h:mm tt", false, true)]
    public void A_new_installation_follows_the_region(bool metric, string pattern, bool miles, bool twelve)
    {
        var s = new Settings();
        s.FromRegion(metric, pattern);
        Assert.Equal((miles, false, twelve, false), (s.Fahrenheit, s.PcFahrenheit, s.TwelveHours, s.Megabits));
    }

    [Fact]
    public void The_chosen_display_or_the_main_one()
    {
        (string, bool)[] two = [("a", false), ("b", true)];
        Assert.Equal((1, 0, 1, -1), (Placement.Choose(two, ""), Placement.Choose(two, "A"), Placement.Choose(two, "gone"), Placement.Choose([], "a")));
        Assert.Equal(0, Placement.Choose([("a", false), ("b", false)], ""));
    }

    [Fact]
    public void Two_displays_of_one_size_have_their_own_sizes()
    {
        Settings s = Settings.FromJson("""{"Look":2,"Displays":{"1920x1080":{"FontSize":17,"Width":436,"Top":20}}}""");
        // Both begin with what was saved for the size.
        s.SizeFor("1920x1080", "left").FontSize = 13;
        Assert.Equal((13.0, 17.0, 436.0), (s.SizeFor("1920x1080", "left").FontSize, s.SizeFor("1920x1080", "right").FontSize, s.SizeFor("1920x1080", "right").Width));
        // The left one at another socket.
        s.KeepSize("1920x1080", "left");
        Assert.Equal(13, s.Clone().SizeFor("1920x1080", "left at another socket").FontSize);
        s.PerDisplay = false;
        Assert.Same(s.SizeFor("1920x1080", "left"), s.SizeFor("3840x2160", "tv"));
    }

    [Fact]
    public void Only_a_card_of_Intel_needs_the_processor_part()
    {
        Assert.True(GraphicsPicker.NeedsProcessor([0x8086]));
        Assert.True(GraphicsPicker.NeedsProcessor([0x10DE, 0x8086]));
        Assert.False(GraphicsPicker.NeedsProcessor([0x1002, 0x10DE]));
        Assert.False(GraphicsPicker.NeedsProcessor([]));
    }

    [Fact]
    public void On_battery_the_separate_card_rests()
    {
        (string, GpuKind)[] laptop = [("Iris Xe", GpuKind.Integrated), ("RTX", GpuKind.Separate)], desktop = [("RTX", GpuKind.Separate)];
        Assert.Equal((1, 0, 1, null), (GraphicsPicker.Pick(laptop, "", false, OnBattery.Inside), GraphicsPicker.Pick(laptop, "", true, OnBattery.Inside), GraphicsPicker.Pick(laptop, "RTX", true, OnBattery.Same), GraphicsPicker.Pick(laptop, "RTX", true, OnBattery.None)));
        // Nothing to change to, or the person chose the one inside: that one is read.
        Assert.Equal((0, 0), (GraphicsPicker.Pick(desktop, "", true, OnBattery.None), GraphicsPicker.Pick(laptop, "Iris Xe", true, OnBattery.None)));
    }
}

public class CoverageTests
{
    static readonly PixelRect Panel = new(3044, 12, 3428, 1216);

    [Fact] public void Nothing_above() => Assert.False(Coverage.Hides(Panel, []));
    [Fact] public void Full_screen_window() => Assert.True(Coverage.Hides(Panel, [new(0, 0, 3440, 1440)]));
    [Fact] public void Exactly_the_same_place() => Assert.True(Coverage.Hides(Panel, [Panel]));
    [Fact] public void One_open_line_is_enough_to_draw() => Assert.False(Coverage.Hides(Panel, [Panel with { Right = Panel.Right - 1 }]));
    [Fact] public void Window_beside_the_panel() => Assert.False(Coverage.Hides(Panel, [new(0, 0, 3044, 1440), new(3428, 0, 3440, 1440)]));

    [Fact]
    public void Several_windows_together()
    {
        PixelRect top = new(3000, 0, 3440, 700), left = new(2000, 600, 3200, 1440), right = new(3190, 650, 3440, 1300);
        Assert.True(Coverage.Hides(Panel, [top, left, right]));
        Assert.False(Coverage.Hides(Panel, [top, left]));
        Assert.False(Coverage.Hides(Panel, [top, left, right with { Left = 3210 }]));
    }

    [Fact]
    public void Very_many_windows_end_quickly() =>
        Assert.False(Coverage.Hides(new(0, 0, 1000, 1000), Enumerable.Range(0, 2000).Select(i => new PixelRect(i % 50 * 20, i / 50 * 20, i % 50 * 20 + 9, i / 50 * 20 + 9))));
}
