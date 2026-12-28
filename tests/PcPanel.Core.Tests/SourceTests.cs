using PcPanel.Core;
using Xunit;

public class SourceChooserTests
{
    static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    [Fact]
    public void The_first_source_with_a_value_is_taken()
    {
        var c = new SourceChooser();
        Assert.Equal(50, c.Pick("gpu", S(0), ("driver", 50), ("aida", 52)));
        Assert.Equal("driver", c.SourceOf("gpu"));
        Assert.Equal(7, c.Pick("other", S(0), ("driver", null), ("aida", 7)));
        Assert.Null(c.Pick("none", S(0), ("driver", null), ("aida", null)));
    }

    [Fact]
    public void A_short_gap_does_not_jump_to_another_source()
    {
        var c = new SourceChooser();
        c.Pick("gpu", S(0), ("driver", 50), ("aida", 52));
        Assert.Null(c.Pick("gpu", S(15), ("driver", null), ("aida", 52)));
        Assert.Equal(52, c.Pick("gpu", S(16), ("driver", null), ("aida", 52)));
    }

    [Fact]
    public void A_better_source_takes_over_only_when_it_stays()
    {
        var c = new SourceChooser();
        c.Pick("gpu", S(0), ("driver", null), ("aida", 52));
        Assert.Equal(52, c.Pick("gpu", S(1), ("driver", 50), ("aida", 52)));
        Assert.Equal(52, c.Pick("gpu", S(10), ("driver", null), ("aida", 52)));
        Assert.Equal(52, c.Pick("gpu", S(11), ("driver", 50), ("aida", 52)));
        Assert.Equal(52, c.Pick("gpu", S(20), ("driver", 50), ("aida", 52)));
        Assert.Equal(50, c.Pick("gpu", S(27), ("driver", 50), ("aida", 52)));
    }

    [Fact]
    public void A_change_of_the_source_is_told_once()
    {
        var told = new List<string>();
        var c = new SourceChooser { Changed = (value, before, after) => told.Add($"{value} {before ?? "-"} {after}") };
        c.Pick("disk", S(0), ("service", null), ("aida", 36));
        c.Pick("disk", S(1), ("service", 35), ("aida", 36));
        Assert.Equal(35, c.Pick("disk", S(2), ("service", 35)));
        Assert.Null(c.Pick("disk", S(3)));
        Assert.Equal(["disk - aida", "disk aida service"], told);
    }

    [Fact]
    public void A_source_that_is_no_longer_asked_is_left_at_once()
    {
        var c = new SourceChooser();
        c.Pick("gpu", S(0), ("aida", 52));
        Assert.Equal(50, c.Pick("gpu", S(1), ("driver", 50)));
    }
}

public class PowerTests
{
    [Theory]
    [InlineData(25.3, 15.5, 0, 9.8)]
    [InlineData(63.9, 15.7, 28, 20.2)]
    [InlineData(63.9, 51.7, 0, 12.2)]
    public void Graphics_inside_the_processor_is_part_of_the_chip(double chip, double cores, double gpu, double rest)
    {
        PowerParts p = PowerParts.From(chip, cores, gpu, GpuKind.Integrated);
        Assert.Equal((chip, cores, gpu), (p.Total, p.Cores, p.Gpu));
        Assert.Equal(rest, p.Rest!.Value, 3);
        Assert.Equal(p.Total!.Value, (p.Cores + p.Gpu + p.Rest)!.Value, 3);
    }

    [Fact]
    public void A_card_of_its_own_is_added()
    {
        PowerParts p = PowerParts.From(60, 45, 200, GpuKind.Separate);
        Assert.Equal((260.0, 45.0, 200.0, 15.0), (p.Total, p.Cores, p.Gpu, p.Rest));
        Assert.Equal(200, PowerParts.From(null, null, 200, GpuKind.Separate).Total);
        Assert.Equal((60.0, 45.0, 15.0), (PowerParts.From(60, 45, null, GpuKind.Separate).Total, PowerParts.From(60, 45, null, GpuKind.Separate).Cores, PowerParts.From(60, 45, null, GpuKind.Separate).Rest));
        // It was there a moment ago: no total is better than one that is far too low.
        Assert.Null(PowerParts.From(60, 45, null, GpuKind.Separate, measured: true).Total);
    }

    [Fact]
    public void Unknown_graphics_is_not_guessed()
    {
        Assert.Equal(new PowerParts(60, 60), PowerParts.From(60, 45, 30, GpuKind.Unknown));
        // The graphics inside the chip gives no power: a rest would hide it.
        Assert.Equal(new PowerParts(40, 40), PowerParts.From(40, 20, null, GpuKind.Integrated));
    }

    [Fact]
    public void Numbers_that_do_not_fit_give_no_split()
    {
        PowerParts p = PowerParts.From(30, 20, 28, GpuKind.Integrated);
        Assert.Equal((30.0, 30.0), (p.Total, p.Chip));
        Assert.Null(p.Cores);
        Assert.Null(p.Gpu);
        Assert.Null(p.Rest);
        Assert.Equal(0, PowerParts.From(30, 20, 11, GpuKind.Integrated).Rest);
    }

    [Fact]
    public void Missing_values_stay_missing()
    {
        Assert.Equal(new PowerParts(), PowerParts.From(null, null, null, GpuKind.Integrated));
        PowerParts p = PowerParts.From(40, null, 10, GpuKind.Integrated);
        Assert.Equal((40.0, null, null, null), (p.Total, p.Cores, p.Gpu, p.Rest));
    }

    [Fact]
    public void Reads_the_counters_of_an_AMD_PC()
    {
        var r = EnergyMeter.Read([("RAPL_Package0_PKG", 32695), ("RAPL_Package0_Core0_CORE", 3521), ("RAPL_Package0_Core10_CORE", 1455), ("_Total", 0)]);
        Assert.Equal(32.695, r.Chip!.Value, 3);
        Assert.Equal(4.976, r.Cores!.Value, 3);
        Assert.Null(r.Graphics);
    }

    [Fact]
    public void Reads_other_names_and_nothing()
    {
        Assert.Equal((20.0, 12.0, 3.0), EnergyMeter.Read([("RAPL_Package0_PKG", 20000), ("RAPL_Package0_PP0", 12000), ("RAPL_Package0_PP1", 3000), ("RAPL_Package0_DRAM", 1000)]));
        Assert.Equal((null, null, null), EnergyMeter.Read([("RAPL_Package0_PKG", 0), ("Battery", 5000)]));
    }
}

public class EnergyDayTests
{
    static readonly DateOnly Day = new(2027, 1, 5);
    static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    [Fact]
    public void Adds_watts_over_time_and_leaves_out_gaps()
    {
        var e = new EnergyDay();
        for (int i = 0; i <= 3600; i++) e.Add(Day, 60, S(i));
        Assert.Equal(60, e.WattHours, 6);
        e.Add(Day, 60, S(3600 + 8 * 3600));
        Assert.Equal(60, e.WattHours, 6);
        e.Add(Day, null, S(32401));
        e.Add(Day, 60, S(32402));
        Assert.Equal((60, 3600), (Math.Round(e.WattHours, 6), e.Seconds));
    }

    [Fact]
    public void The_same_reading_is_counted_once()
    {
        var e = new EnergyDay();
        e.Add(Day, 60, S(0));
        for (int i = 0; i < 12; i++) e.Add(Day, 60, S(1));
        Assert.Equal(1, e.Seconds);
    }

    [Fact]
    public void A_new_day_starts_at_zero()
    {
        var e = new EnergyDay();
        e.Add(Day, 60, S(0)); e.Add(Day, 60, S(10));
        e.Add(Day.AddDays(1), 60, S(11));
        Assert.Equal("2027-01-06", e.Day);
        Assert.Equal(1, e.Seconds);
    }

    static EnergyDay Counted(params int[] days)
    {
        var e = new EnergyDay();
        // Each day has its number in tens of watt-hours, measured for an hour.
        foreach (int d in days) for (int i = 0; i <= 360; i++) e.Add(Day.AddDays(d), 10 * (d + 1), S(d * 86400 + i * 10));
        return e;
    }

    [Fact]
    public void The_days_before_stay_for_the_week()
    {
        EnergyDay e = EnergyDay.FromJson(Counted(0, 1, 3, 7).ToJson());
        var week = e.Week(Day.AddDays(7));
        Assert.Equal(Enumerable.Range(1, 7).Select(i => Day.AddDays(i)), week.Select(w => w.Day));
        Assert.Equal([0.02, null, 0.04, null, null, null, 0.08], week.Select(w => w.KilowattHours is double k ? Math.Round(k, 6) : (double?)null));
        Assert.Equal((3600, 0), (Math.Round(week[0].Seconds), week[1].Seconds));
        // Right after midnight, before anything was measured.
        e.Add(Day.AddDays(8), null, S(9 * 86400));
        week = e.Week(Day.AddDays(8));
        Assert.Null(week[6].KilowattHours);
        Assert.Equal(0.08, week[5].KilowattHours!.Value, 6);
    }

    [Fact]
    public void A_wrong_clock_does_not_cost_the_week()
    {
        EnergyDay e = Counted(0, 1, 2);
        e.Add(new DateOnly(2001, 1, 1), 60, S(900_000)); e.Add(new DateOnly(2001, 1, 1), 60, S(900_010));
        e.Add(Day.AddDays(2), 60, S(900_011)); 
        Assert.Equal(3601, Math.Round(e.Seconds));
        Assert.Equal([0.01, 0.02, 0.03], e.Week(Day.AddDays(2)).TakeLast(3).Select(w => Math.Round(w.KilowattHours!.Value, 3)));
    }

    [Fact]
    public void Not_more_than_two_weeks_are_kept()
    {
        EnergyDay e = Counted([.. Enumerable.Range(0, 40)]);
        Assert.Equal(14, e.Past.Count);
        Assert.All(e.Week(Day.AddDays(39)), w => Assert.NotNull(w.KilowattHours));
    }

    [Fact]
    public void Files_of_older_versions_and_damaged_days()
    {
        EnergyDay e = EnergyDay.FromJson("""{"Day":"2027-01-05","WattHours":440.4,"Seconds":46406.1}""");
        Assert.Equal((440.4, 0), (e.WattHours, e.Past.Count));
        e = EnergyDay.FromJson("""{"Day":"2027-01-05","WattHours":4,"Seconds":6,"Past":[null,{"Day":null,"WattHours":1,"Seconds":1},{"Day":"2027-01-04","WattHours":-1,"Seconds":1},{"Day":"2027-01-03","WattHours":7,"Seconds":9},{"Day":"2027-01-03","WattHours":8,"Seconds":9}]}""");
        Assert.Equal(new EnergyPast("2027-01-03", 7, 9), Assert.Single(e.Past));
        // A damaged day of today does not take the others along.
        Assert.Single(EnergyDay.FromJson("""{"Day":"2027-01-05","WattHours":-3,"Seconds":1,"Past":[{"Day":"2027-01-03","WattHours":7,"Seconds":9}]}""").Past);
        Assert.Empty(EnergyDay.FromJson("""{"Day":"2027-01-05","WattHours":4,"Seconds":6,"Past":null}""").Past);
    }

    [Fact]
    public void Survives_a_restart_and_damaged_files()
    {
        var e = new EnergyDay();
        e.Add(Day, 60, S(0)); e.Add(Day, 60, S(10));
        EnergyDay again = EnergyDay.FromJson(e.ToJson());
        Assert.Equal((e.Day, e.WattHours, e.Seconds), (again.Day, again.WattHours, again.Seconds));
        // The first value after a restart has no time before it.
        again.Add(Day, 60, S(500));
        Assert.Equal(e.WattHours, again.WattHours);
        foreach (string? bad in (string?[])[null, "", "{", "[]", """{"Day":null}""", """{"Day":"2027-01-05","WattHours":-3}"""]) Assert.Equal(0, EnergyDay.FromJson(bad).WattHours);
    }
}

public class GraphicsPickerTests
{
    static readonly (string, GpuKind)[] Two = [("Inside", GpuKind.Integrated), ("Card", GpuKind.Separate)];

    [Fact]
    public void Automatic_prefers_a_card_of_its_own()
    {
        Assert.Equal(1, GraphicsPicker.Pick(Two, ""));
        Assert.Equal(0, GraphicsPicker.Pick([("A", GpuKind.Unknown), ("B", GpuKind.Integrated)], ""));
        Assert.Null(GraphicsPicker.Pick([], ""));
    }

    [Fact]
    public void A_card_rests_only_without_load()
    {
        Assert.True(GraphicsPicker.Rests(0, 0) && GraphicsPicker.Rests(0, null) && GraphicsPicker.Rests(0, 1));
        Assert.False(GraphicsPicker.Rests(0, 60) || GraphicsPicker.Rests(210, 0) || GraphicsPicker.Rests(null, 0));
    }

    [Fact]
    public void Own_choice_is_never_replaced()
    {
        Assert.Equal(0, GraphicsPicker.Pick(Two, "Inside"));
        Assert.Null(GraphicsPicker.Pick(Two, "Gone"));
    }

    [Fact]
    public void Aida_helps_only_when_it_surely_means_the_same_card()
    {
        Dictionary<string, Sensor> one = new() { ["TGPU1"] = new("GPU", "50") }, two = new(one) { ["TGPU2"] = new("GPU2", "60") };
        Assert.Equal(1, SensorPicker.SameGpu(one, 1, 0));
        Assert.Null(SensorPicker.SameGpu(one, 2, 0));
        Assert.Null(SensorPicker.SameGpu(two, 1, 2));
        Assert.Null(SensorPicker.SameGpu(two, 2, 2));
        Assert.Equal(2, SensorPicker.SameGpu(two, 0, 2));
    }

    [Fact]
    public void Equal_cards_get_numbers() => Assert.Equal(["Card", "Card (2)", "Card (3)"], GraphicsPicker.Names(["Card", "Card", "Card"]));
}

public class NewPartTests
{
    [Fact]
    public void A_new_part_comes_to_its_place_in_old_settings()
    {
        Settings s = Settings.FromJson("""{"Order":["weather","gpu","cpu","mem","net","disk","more"],"GpuNumber":2,"CpuSensor":"TCPUDIO"}""");
        Assert.Equal(["weather", "gpu", "cpu", "mem", "battery", "power", "net", "disk", "more"], s.Order);
        Assert.Equal((2, "TCPUDIO", "", true, false), (s.GpuNumber, s.CpuSensor, s.GraphicsCard, s.UseAida, s.KnownAida));
    }
}
