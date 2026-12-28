using PcPanel.Core;
using Xunit;

public class BatteryTests
{
    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);
    private static BatteryReading Draining(double? watts = 14, double percent = 62) => new(percent, false, false, watts, 35, 56.4, 60, 38);
    private static BatteryReading Loading(double? watts = 38) => new(62, true, true, watts, 35, 56.4, 60, 38);

    private static BatteryInfo After(BatteryReading r, params double[] seconds)
    {
        var watch = new BatteryWatch();
        BatteryInfo last = watch.Update(r, S(0));
        foreach (double s in seconds) last = watch.Update(r, S(s));
        return last;
    }

    [Theory]
    [InlineData(false, false, 62, BatteryState.Draining)]
    [InlineData(false, false, 100, BatteryState.Draining)]
    [InlineData(true, true, 97, BatteryState.Charging)]
    [InlineData(true, false, 100, BatteryState.Full)]
    [InlineData(true, false, 95, BatteryState.Full)]
    [InlineData(true, false, 80, BatteryState.Held)]
    public void Finds_the_state(bool plugged, bool charging, double percent, BatteryState state) =>
        Assert.Equal(state, new BatteryWatch().Update(new BatteryReading(percent, plugged, charging), S(0)).State);

    [Fact]
    public void Time_comes_after_half_a_minute()
    {
        Assert.Null(After(Draining(), 5, 25).Left);
        // 35 Wh at 14 W; 21.4 Wh are missing at 38 W.
        Assert.Equal(TimeSpan.FromMinutes(150), After(Draining(), 30).Left);
        Assert.Equal(TimeSpan.FromMinutes(34), After(Loading(), 30).Left);
    }

    [Fact]
    public void A_peak_does_not_make_the_time_jump()
    {
        var watch = new BatteryWatch();
        for (int s = 0; s < 270; s += 30) watch.Update(Draining(14), S(s));
        BatteryInfo peak = watch.Update(Draining(42), S(270));
        Assert.Equal((42.0, true), (peak.Watts!.Value, peak.Left > TimeSpan.FromMinutes(120)));
        // After five minutes nothing of the time before is left.
        Assert.Equal(TimeSpan.FromMinutes(50), Enumerable.Range(1, 11).Select(i => watch.Update(Draining(42), S(270 + 30 * i))).ToList()[^1].Left);
    }

    [Fact]
    public void After_sleep_the_watts_of_before_do_not_count()
    {
        var watch = new BatteryWatch();
        for (int s = 0; s <= 60; s += 30) watch.Update(Draining(), S(s));
        Assert.Null(watch.Update(Draining(30), S(4000)).Left);
    }

    [Fact]
    public void The_plug_starts_anew()
    {
        var watch = new BatteryWatch();
        for (int s = 0; s <= 60; s += 30) watch.Update(Draining(), S(s));
        Assert.Null(watch.Update(Loading(), S(65)).Left);
        Assert.Null(watch.Update(Draining(), S(70)).Left);
    }

    [Fact]
    public void Nothing_is_made_up()
    {
        BatteryInfo silent = After(new BatteryReading(62, false, false), 30, 60);
        Assert.Equal((null, null, null, null), (silent.Left, silent.Watts, silent.Health, silent.Cycles));
        // Watts without a size give no time, a tiny use gives one nobody can believe.
        Assert.Null(After(Draining() with { Holds = null }, 30).Left);
        Assert.Null(After(Draining(0.1), 30).Left);
        // A battery that is held has no direction.
        Assert.Null(After(new BatteryReading(80, true, false, 3, 45, 56.4), 30).Watts);
        Assert.Null(After(Draining() with { Cycles = 0 }).Cycles);
    }

    [Theory]
    [InlineData(56.4, 60.0, 94.0)]
    [InlineData(61.0, 60.0, 100.0)]
    [InlineData(null, 60.0, null)]
    [InlineData(56.4, null, null)]
    public void Health_is_the_rest_of_its_size(double? full, double? size, double? health) =>
        Assert.Equal(health, After(Draining() with { Full = full, New = size }).Health is double h ? Math.Round(h, 1) : null);

    [Theory]
    [InlineData(16, false, Level.Ok)]
    [InlineData(15, false, Level.Amber)]
    [InlineData(8, false, Level.Amber)]
    [InlineData(7, false, Level.Red)]
    [InlineData(7, true, Level.Ok)]
    public void Warns_only_while_it_drains(double percent, bool plugged, Level level)
    {
        var shot = new Snapshot { Sensors = FeedState.Live, Battery = new BatteryWatch().Update(new BatteryReading(percent, plugged, plugged), S(0)) };
        Assessment told = new Assessor().Assess(shot, new Settings(), S(0));
        Assert.Equal((level, level), (told["battery"], told.Issues.FirstOrDefault()?.Level ?? Level.Ok));
        // Without the warning the number keeps its color.
        Assessment quiet = new Assessor().Assess(shot, new Settings { WarnBattery = false }, S(0));
        Assert.Equal((level, 0), (quiet["battery"], quiet.Issues.Count));
    }

    [Fact]
    public void No_battery_and_a_hidden_card_say_nothing()
    {
        Assert.Empty(new Assessor().Assess(new Snapshot { Sensors = FeedState.Live }, new Settings(), S(0)).Issues);
        var low = new Snapshot { Sensors = FeedState.Live, Battery = After(Draining(percent: 5)) };
        Assert.Empty(new Assessor().Assess(low, new Settings { Hidden = ["battery"] }, S(0)).Issues);
    }

    [Fact]
    public void An_empty_battery_comes_before_heat_and_after_a_failing_drive()
    {
        int Rank(IssueKind kind, Level level) => new Issue(kind, level, "x").Rank;
        Assert.True(Rank(IssueKind.Health, Level.Red) > Rank(IssueKind.Battery, Level.Red) && Rank(IssueKind.Battery, Level.Red) > Rank(IssueKind.Temperature, Level.Red));
        Assert.True(Rank(IssueKind.Health, Level.Amber) > Rank(IssueKind.Battery, Level.Amber) && Rank(IssueKind.Battery, Level.Amber) > Rank(IssueKind.Temperature, Level.Amber));
    }

    [Fact]
    public void Reads_the_numbers_of_Windows()
    {
        Assert.Equal((56.4, null, null, null), (BatteryNumbers.WattHours(56400), BatteryNumbers.WattHours(0), BatteryNumbers.WattHours(0xFFFFFFFF), BatteryNumbers.WattHours(100, relative: true)));
        Assert.Equal((14.2, 38.0), (BatteryNumbers.Watts(-14200, drains: true), BatteryNumbers.Watts(38000, drains: false)));
        Assert.Equal((null, null, null, null), (BatteryNumbers.Watts(38000, drains: true), BatteryNumbers.Watts(-14200, drains: false), BatteryNumbers.Watts(int.MinValue, drains: true), BatteryNumbers.Watts(-14, true, relative: true)));
    }

    [Theory]
    [InlineData("Intel(R) UHD Graphics", "Intel")]
    [InlineData("AMD Radeon(TM) Graphics", "AMD")]
    [InlineData("Radeon 780M", "AMD")]
    [InlineData("NVIDIA GeForce RTX 5060 Laptop GPU", "NVIDIA")]
    [InlineData("Example Graphics", "")]
    [InlineData(null, "")]
    public void Names_the_maker(string? name, string maker) => Assert.Equal(maker, HardwareName.MakerOf(name));
}
