using PcPanel.Core;
using Xunit;

public class SensorMessageTests
{
    static readonly SensorValue Cpu = new("/amdcpu/0/temperature/2", "cpu", "temperature", "Core (Tctl/Tdie)", 64.1, "Example CPU"), Disk = new("/nvme/1/temperature/0", "disk", "temperature", "Composite Temperature", 36, "Example NVMe 2TB", 1);

    [Fact]
    public void Survives_the_way_through_the_pipe()
    {
        string line = new SensorMessage("0.5.0", "2.2.0", [Cpu, Disk]).ToJson();
        Assert.DoesNotContain('\n', line);
        SensorMessage m = SensorMessage.FromJson(line)!;
        Assert.Equal(("0.5.0", "2.2.0"), (m.Service, m.Driver));
        Assert.Equal([Cpu, Disk], m.Sensors);
        Assert.Null(SensorMessage.FromJson(new SensorMessage("0.5.0", null, []).ToJson())!.Driver);
    }

    [Fact]
    public void A_name_filled_with_zeros_is_found()
    {
        // As a real SSD tells it: 14 letters, then zeros up to 40.
        SensorValue filled = Disk with { Hardware = "Example SSD 1T".PadRight(40, '\0') };
        SensorMessage m = SensorMessage.FromJson(new SensorMessage("1", null, [filled]).ToJson())!;
        Assert.Equal(36, ServicePicker.Disk(m.Sensors, "Example SSD 1T"));
        Assert.Equal(["Example SSD 1T"], ServicePicker.DiskNames(m.Sensors));
        Assert.Equal("Example HDD", SensorMessage.Clean("Example HDD     \0\0"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{"v":2,"service":"9","sensors":[]}""")]
    [InlineData("""{"v":1,"service":"1"}""")]
    [InlineData("""{"v":1,"service":"1","sensors":[{"id":5}]}""")]
    public void Anything_else_is_no_message(string line) => Assert.Null(SensorMessage.FromJson(line));

    [Fact]
    public void Bad_values_are_left_out()
    {
        SensorMessage m = SensorMessage.FromJson("""{"v":1,"service":"1","sensors":[null,{"id":"","part":"cpu","kind":"fan","name":"x","value":1},{"id":"/a","part":"cpu","kind":"fan","name":"x","value":7}]}""")!;
        Assert.Equal(7, Assert.Single(m.Sensors).Value);
        Assert.Single(SensorMessage.FromJson(new SensorMessage("1", null, [Cpu, Cpu with { Value = double.NaN }]).ToJson())!.Sensors);
    }
}

public class ServicePickerTests
{
    static SensorValue T(string id, string part, string name, double value, string hardware = "", int? disk = null) => new(id, part, "temperature", name, value, hardware, disk);
    static SensorValue F(string id, string name, double rpm) => new(id, "board", "fan", name, rpm, "ITE IT0000");

    static readonly SensorValue[] Amd =
    [
        T("/cpu/t2", "cpu", "Core (Tctl/Tdie)", 64), T("/lpc/t0", "board", "Temperature #1", 63), T("/lpc/t1", "board", "Temperature #2", 39),
        F("/lpc/f1", "Fan #2", 1811), F("/lpc/f2", "Fan #3", 0),
        new("/lpc/v0", "board", "voltage", "Voltage #1", 1.41, "ITE IT0000"), new("/lpc/v1", "board", "voltage", "Voltage #2", 1.21, "ITE IT0000"),
        T("/nvme/1/0", "disk", "Composite Temperature", 36, "Example SSD 1TB", 1), T("/nvme/1/2", "disk", "Temperature #2", 51, "Example SSD 1TB", 1), T("/nvme/1/10", "disk", "Warning Temperature", 74, "Example SSD 1TB", 1),
        T("/hdd/2/0", "disk", "Temperature", 47, "Example HDD 8TB", 2),
    ];

    [Fact]
    public void Finds_everything_on_an_AMD_PC()
    {
        Assert.Equal(64, ServicePicker.Cpu(Amd, "")!.Value);
        Assert.Equal("/lpc/f1", ServicePicker.Fan(Amd, "", null)!.Id);
        Assert.Equal(1.41, ServicePicker.CoreVoltage(Amd));
        Assert.Null(ServicePicker.Board(Amd));
        Assert.Equal((36.0, 47.0, null, null), (ServicePicker.Disk(Amd, 1), ServicePicker.Disk(Amd, 2), ServicePicker.Disk(Amd, 0), ServicePicker.Disk(Amd, (int?)null)));
        Assert.Equal(("Example SSD 1TB", 51.0), ServicePicker.SecondDisk(Amd));
        Assert.Equal(["Example SSD 1TB", "Example HDD 8TB"], ServicePicker.DiskNames(Amd));
        Assert.Equal((74, null, null), (ServicePicker.DiskWarns(Amd, 1), ServicePicker.DiskWarns(Amd, 2), ServicePicker.DiskWarns(Amd, null)));
        Assert.Equal((1, null), (ServicePicker.Numbered(Amd, " example ssd 1tb"), ServicePicker.Numbered(Amd, "Example")));
    }

    [Theory]
    [InlineData(-273)]
    [InlineData(0)]
    [InlineData(65262)]
    public void A_drive_can_name_a_warning_that_is_none(double value) => Assert.Null(ServicePicker.DiskWarns([T("/nvme/1/10", "disk", "Warning Temperature", value, "Example SSD 1TB", 1)], 1));

    [Fact]
    public void Finds_the_package_on_an_Intel_PC()
    {
        SensorValue[] intel = [T("/c0", "cpu", "CPU Core #1", 50), T("/d0", "cpu", "CPU Core #1 Distance to TjMax", 50), T("/p", "cpu", "CPU Package", 58), T("/m", "cpu", "Core Max", 57), F("/f0", "Pump", 2900), F("/f1", "CPU Fan", 900), T("/b", "board", "Motherboard", 34), new("/v", "board", "voltage", "Vcore", 1.1)];
        Assert.Equal("/p", ServicePicker.Cpu(intel, "")!.Id);
        Assert.Equal("/f1", ServicePicker.Fan(intel, "", null)!.Id);
        Assert.Equal((34.0, 1.1), (ServicePicker.Board(intel), ServicePicker.CoreVoltage(intel)));
        Assert.DoesNotContain(ServicePicker.CpuChoices(intel), s => s.Id == "/d0");
    }

    [Fact]
    public void Power_of_the_processor_is_the_whole_chip()
    {
        SensorValue P(string name, double watts, string part = "cpu") => new("/" + name + watts, part, "power", name, watts);
        Assert.Equal(65, ServicePicker.CpuPower([P("CPU Cores", 40), P("CPU Package", 65)]));
        Assert.Equal(88, ServicePicker.CpuPower([P("Package", 88), P("Core #1 (SMU)", 9)]));
        // Two processors add up; the first reading is always 0.
        Assert.Equal(150, ServicePicker.CpuPower([P("CPU Package", 70), P("CPU Package", 80)]));
        Assert.Null(ServicePicker.CpuPower([P("CPU Package", 0), P("Package", 50, "board")]));
    }

    [Fact]
    public void A_fan_that_stops_stays_the_same_fan()
    {
        SensorValue[] quiet = [F("/f0", "Fan #1", 700), F("/f1", "Fan #2", 0)];
        Assert.Equal(0, ServicePicker.Fan(quiet, "", "/f1")!.Value);
        Assert.Null(ServicePicker.Fan([F("/f1", "Fan #2", 0)], "", null));
        // The fan of the processor starts later than the one of the case, and stays from then on.
        Assert.Equal("/case", ServicePicker.Fan([F("/cpu", "CPU Fan", 0), F("/case", "Fan #2", 600)], "", null)!.Id);
        Assert.Equal("/cpu", ServicePicker.Fan([F("/cpu", "CPU Fan", 500), F("/case", "Fan #2", 600)], "", "/case")!.Id);
        Assert.Equal("/cpu", ServicePicker.Fan([F("/cpu", "CPU Fan", 0), F("/case", "Fan #2", 600), F("/cpu2", "CPU Fan 2", 400)], "", "/cpu")!.Id);
    }

    [Fact]
    public void Own_choice_is_not_replaced()
    {
        Assert.Equal(39, ServicePicker.Cpu(Amd, "/lpc/t1")!.Value);
        Assert.Null(ServicePicker.Cpu(Amd, "/gone"));
        Assert.Null(ServicePicker.Fan(Amd, "/gone", "/lpc/f1"));
    }

    [Fact]
    public void Sensors_that_are_not_connected_do_not_count()
    {
        Assert.Null(ServicePicker.Cpu([T("/a", "cpu", "CPU Package", 0), T("/b", "cpu", "Core Max", 255)], ""));
        Assert.Null(ServicePicker.CoreVoltage([new("/v", "board", "voltage", "Vcore", 0.01), new("/w", "board", "voltage", "Voltage #1", 1.2, "Nuvoton NCT0000")]));
    }

    [Fact]
    public void A_disk_by_name_only_when_it_is_clear()
    {
        Assert.Equal(47, ServicePicker.Disk(Amd, "example hdd 8tb "));
        Assert.Null(ServicePicker.Disk([.. Amd, T("/hdd/3/0", "disk", "Temperature", 40, "Example HDD 8TB", 3)], "Example HDD 8TB"));
        // The twin sleeps: it is there, but has no temperature.
        Assert.Null(ServicePicker.Disk([.. Amd, new("/hdd/3", "disk", "present", "Disk", 1, "Example HDD 8TB", 3)], "Example HDD 8TB"));
    }

    [Fact]
    public void The_missing_program_is_named()
    {
        Settings s = Settings.FromJson(null);
        Assert.Equal("service", new Assessor().Assess(new Snapshot { Sensors = FeedState.Missing, ServiceMissing = true }, s, default).Issues.Single(i => i.Kind == IssueKind.NoSensors).Subject);
        Assert.Equal("sensors", new Assessor().Assess(new Snapshot { Sensors = FeedState.Missing }, s, default).Issues.Single(i => i.Kind == IssueKind.NoSensors).Subject);
    }
}

public class ReadingTests
{
    [Theory] [InlineData("temperature", 41, 41.0)] [InlineData("temperature", 0, null)] [InlineData("temperature", 200, null)] [InlineData("fan", 0, 0.0)] [InlineData("fan", 700, 700.0)] [InlineData("fan", -1, null)]
    public void A_list_shows_only_what_the_panel_would_show(string kind, double value, double? shown)
    {
        SensorValue[] all = [new("/board/1", "board", kind, "Example #1", value)];
        Assert.Equal(shown, ServicePicker.Reading(all, "/board/1"));
        Assert.Null(ServicePicker.Reading(all, "/board/2"));
    }
}

public class DiskSearchTests
{
    const long Second = 1000, Minute = 60 * Second;

    [Fact]
    public void A_missing_disk_is_looked_for_soon_and_then_less_often()
    {
        var s = new DiskSearch();
        Assert.False(s.Due(0));
        Assert.False(s.Due(9 * Second));
        long now = 10 * Second;
        foreach (long wait in (long[])[Minute, 5 * Minute, 30 * Minute, 60 * Minute, 60 * Minute])
        {
            Assert.True(s.Due(now));
            Assert.Equal([0], s.Compare(now, [0, 1, 2], [1, 2]).Missing);
            Assert.False(s.Due(now + wait - 1));
            now += wait;
        }
    }

    [Fact]
    public void Each_change_is_told_once()
    {
        var s = new DiskSearch();
        Assert.Equal([0], s.Compare(0, [0, 1], [1]).New);
        Assert.Empty(s.Compare(1, [0, 1], [1]).New);
        var found = s.Compare(2, [0, 1], [1, 0]);
        Assert.Equal((0, 0, 1), (found.Missing.Count, found.New.Count, found.Back.Count));
        Assert.Empty(s.Compare(3, [0, 1], [1, 0]).Back);
        // Unplugged while it was missing: gone, not found.
        s.Compare(4, [1, 3], [1]);
        Assert.Empty(s.Compare(5, [1], [1]).Back);
    }

    [Fact]
    public void Nothing_missing_is_looked_at_once_an_hour()
    {
        var s = new DiskSearch();
        // A disk only the library has, such as one in a USB case, is not our question.
        Assert.Empty(s.Compare(0, [1], [1, 4]).Missing);
        Assert.False(s.Due(59 * Minute));
        Assert.True(s.Due(60 * Minute));
        // Missing now for the first time: the short times again.
        s.Compare(60 * Minute, [0, 1], [1]);
        Assert.True(s.Due(61 * Minute));
    }
}
