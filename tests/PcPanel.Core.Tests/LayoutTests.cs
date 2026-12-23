using PcPanel.Core;
using Xunit;

public class LayoutTests
{
    static string Show(IEnumerable<string> order, params string[] hidden) => string.Join(" ", Layout.Cards(order, id => !hidden.Contains(id)).Select(r => string.Join("+", r)));

    [Fact]
    public void Processor_and_graphics_share_a_row()
    {
        Assert.Equal("weather cpu+gpu mem power net disk", Show(Settings.SectionIds));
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
