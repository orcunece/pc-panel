using PcPanel.Core;
using Xunit;

public class CardAtWorkTests
{
    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

    /// <summary>One reading per second; gives the seconds in which the answer changed.</summary>
    private static string Changes(Func<int, double?> load, int seconds, CardAtWork? watch = null, int step = 1)
    {
        watch ??= new CardAtWork();
        var told = new List<string>();
        bool? last = null;
        for (int s = 0; s < seconds; s += step)
        {
            bool? now = watch.Update(load(s), false, S(s));
            if (now != last) told.Add($"{s}:{(now == true ? "separate" : "inside")}");
            last = now;
        }
        return string.Join(" ", told);
    }

    [Fact]
    public void A_game_takes_over_and_gives_way_after_a_quiet_minute() =>
        Assert.Equal("0:inside 105:separate 359:inside", Changes(s => s is >= 100 and < 300 ? 90 : 0, 500));

    [Fact]
    public void A_short_look_at_the_card_changes_nothing() => Assert.Equal("0:inside", Changes(s => s % 30 < 4 ? 40 : 0, 600));

    [Fact]
    public void A_pause_in_the_game_does_not_send_it_away() => Assert.Equal("0:inside 5:separate", Changes(s => s % 90 < 45 ? 60 : 0, 600));

    [Fact]
    public void Between_the_limits_nothing_changes()
    {
        Assert.Equal("0:inside", Changes(_ => 4, 300));
        Assert.Equal("0:inside 5:separate", Changes(s => s < 20 ? 50 : 3, 300));
    }

    [Fact]
    public void Works_with_the_slowest_refresh() => Assert.Equal("0:inside 110:separate 360:inside", Changes(s => s is >= 100 and < 300 ? 90 : 0, 500, step: 10));

    [Fact]
    public void Without_an_answer_the_plug_decides()
    {
        var watch = new CardAtWork();
        // The first reading has nothing to compare with, and one missing answer is no news.
        Assert.False(watch.Update(null, false, S(0)));
        for (int s = 1; s <= 10; s++) watch.Update(70, false, S(s));
        Assert.True(watch.Update(null, false, S(40)));
        Assert.Null(watch.Update(null, false, S(71)));
        Assert.Null(watch.Update(null, false, S(200)));
        // It answers again.
        Assert.False(watch.Update(0, false, S(201)));
    }

    [Fact]
    public void With_all_displays_on_the_separate_card_it_stays()
    {
        var watch = new CardAtWork();
        Assert.False(watch.Update(0, false, S(0)));
        Assert.True(watch.Update(0, true, S(1)));
        // The lid is open again: back after the quiet minute, not at once.
        Assert.True(watch.Update(0, false, S(2)));
        Assert.Equal(61, Enumerable.Range(3, 100).First(s => watch.Update(0, false, S(s)) == false));
    }

    [Fact]
    public void Sleep_is_no_quiet_minute()
    {
        var watch = new CardAtWork();
        for (int s = 0; s <= 10; s++) watch.Update(80, false, S(s));
        Assert.True(watch.Update(0, false, S(4000)));
        Assert.True(watch.Update(80, false, S(4001)));
    }

    static readonly (string, GpuKind)[] Laptop = [("Card", GpuKind.Separate), ("Inside", GpuKind.Integrated)];

    [Fact]
    public void Picks_the_card_that_works()
    {
        Assert.Equal((0, 1, null), (GraphicsPicker.AtWork(Laptop, "", true), GraphicsPicker.AtWork(Laptop, "", false), GraphicsPicker.AtWork(Laptop, "", null)));
        // An own choice, and a PC with one kind, are not touched.
        Assert.Null(GraphicsPicker.AtWork(Laptop, "Card", false));
        Assert.Null(GraphicsPicker.AtWork([("A", GpuKind.Separate), ("B", GpuKind.Separate)], "", false));
        Assert.Null(GraphicsPicker.AtWork([("A", GpuKind.Integrated), ("B", GpuKind.Unknown)], "", true));
    }
}
