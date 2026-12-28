using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using PcPanel.Core;
using PcPanel.Desktop;

namespace PcPanel;

/// <summary>Collects the diagnostics from what the panel knows already: nothing is read for it, and it runs only on the click.</summary>
internal static class DiagnosticsText
{
    public static bool Copy(PanelWindow panel)
    {
        try { Clipboard.SetText(Make(panel)); return true; }
        catch (Exception e) when (e is COMException or ExternalException) { Store.Log("diagnostics not copied: " + e.Message); return false; }
    }

    public static string Make(PanelWindow panel)
    {
        (Collector c, Settings s, Snapshot now) = (panel.Collector, panel.Settings, panel.Latest);
        string Number(double? v, string unit, string format = "0") => v is double d ? d.ToString(format, CultureInfo.InvariantCulture) + unit : "no value";
        string From(string key, string chosen) => chosen.Length > 0 ? "chosen by hand" : c.SourceOf(key);
        (bool installed, bool live, string? driver) = c.Service;
        List<Finding> program =
        [
            new("Windows", Environment.OSVersion.Version.ToString(3), CultureInfo.CurrentUICulture.TwoLetterISOLanguageName),
            new("Display", panel.Display.Replace("×", "x"), $"font {panel.Size().FontSize:0}, width {panel.Size().Width:0}"),
            new("Supply", SystemInfo.Battery() switch { (_, true) => "battery", (true, _) => "mains, there is a battery", _ => "mains" }),
            .. now.Battery is BatteryInfo b ? new Finding[] { new("Battery", $"{b.State.ToString().ToLowerInvariant()}, {Number(b.Percent, " %")}, {Number(b.Watts, " W", "0.0")}", $"{Number(b.Full, "", "0.0")} of {Number(b.New, "", "0.0")} Wh, {Number(b.Cycles, "")} cycles") } : [],
            new("Sensor service", !installed ? "not installed" : live ? "runs" : "gives no values", driver is null ? "without PawnIO" : "PawnIO " + driver),
            new("AIDA64", s.UseAida ? c.Feed.ToString().ToLowerInvariant() : "turned off"),
        ];
        List<Finding> processor =
        [
            new("Model", c.Facts.Processor.Trim(), $"{c.Facts.Cores} cores, {Environment.ProcessorCount} threads"),
            new("Temperature", Number(now.CpuTemperature, " C"), From("cpu temperature", s.CpuSensor)), new("Fan", Number(now.CpuFan, ""), From("cpu fan", s.FanSensor)),
            new("Clock", Number(now.CpuClock, " MHz"), c.SourceOf("cpu clock")), new("Power", Number(now.CpuPower, " W", "0.0"), c.SourceOf("chip power")),
        ];
        List<Finding> graphics =
        [
            .. c.WindowsCards.Select(g => new Finding("Seen by Windows", g.Name, g.Kind switch { GpuKind.Integrated => "inside the processor", GpuKind.Separate => "separate", _ => "unknown kind" })),
            .. c.GraphicsCards.Select(n => new Finding("Card", n, PcFacts.Driver(n) is { } d ? "driver " + d.Version : "")),
            new("Shown", c.FoundCard ?? "none", s.GraphicsCard.Length > 0 ? "chosen by hand" : c.AtWork.Follows ? "automatic, the one that works" : "automatic"),
            .. c.AtWork.Follows ? new Finding[] { new("Separate card", Number(c.AtWork.Load, " % load", "0.0"), "counted by Windows") } : [],
            new("Temperature", Number(now.GpuTemperature, " C"), c.SourceOf("gpu temperature")),
            new("Load", Number(now.GpuLoad, " %"), c.SourceOf("gpu load")), new("Clock", Number(now.GpuClock, " MHz"), c.SourceOf("gpu clock")), new("Power", Number(now.GpuPower, " W", "0.0"), c.SourceOf("gpu power")),
        ];
        List<Finding> memory = [new("Modules", c.Facts.Memory?.Sizes ?? "unknown", c.Facts.Memory is { } m ? $"{m.Type ?? "unknown type"}, {m.Speed} MT/s" : "")];
        List<Finding> drives = [.. c.Volumes.Select(v =>
        {
            DriveInfoLine? line = now.Drives.FirstOrDefault(d => d.Letter == v.Letter);
            string health = line is null or { Health: DriveHealth.Unknown } ? "health unknown" : line.Health.ToString().ToLowerInvariant() + (line.Life is double life ? $", {life:0} % life left" : "");
            return new Finding($"{v.Letter} {v.Kind.ToString().ToUpperInvariant()}", $"{(v.Model.Length > 0 ? v.Model : "no model")}, {Number(line?.Temperature, " C")}, {health}", c.SourceOf("disk " + v.Letter));
        })];
        // The names of networks can say where a person is or which VPN they use: only the kind is told.
        List<Finding> networks = [.. now.Adapters.Where(a => a.Exists).Select(a => new Finding(a.Id switch { "eth" => "Main network", "vpn" => "VPN", "ts" => "Tailscale", "wsl" => "WSL", "wwan" => "Mobile broadband", _ => "Wi-Fi" }, a.Connected ? "connected" : "not connected", a.LinkSpeed is > 0 and long bits ? bits / 1_000_000 + " Mbps" : ""))];
        List<Finding> sensors = [.. c.AllMeasured.Select(v => new Finding(v.Kind == "health" ? v.Id[..v.Id.LastIndexOf('/')] : v.Id, v.Value.ToString("0.###", CultureInfo.InvariantCulture), v.Kind + ", " + v.Name))];
        // Running programs are never written, so their names are not looked for: "Code" is a word too.
        string?[] secrets =
        [
            Environment.MachineName, Environment.UserName, Environment.UserDomainName, now.Machine, .. s.Cities.SelectMany(t => (string?[])[t.Name, t.Short]), .. c.AdapterChoices, .. now.Adapters.Select(a => a.Name), .. now.Adapters.Select(a => a.Address),
            s.MainAdapter, s.VpnAdapter, s.KnownVpn, .. c.Volumes.Select(v => v.Label),
        ];
        // Words of the text itself must stay, also when a network or a drive has such a name.
        string[] own = ["Wi-Fi", "Mobile broadband", "VPN", "WSL", "Tailscale", "Ethernet", "PcPanel", "System", "Windows", "Data"];
        return Diagnostics.Write($"PC Panel {Program.Version}", [("Program", program), ("Processor", processor), ("Graphics", graphics), ("Memory", memory), ("Drives", drives), ("Networks", networks), ("All values of the sensor service", sensors)],
            Store.LastLines(25), secrets.Where(x => !own.Contains(x?.Trim(), StringComparer.OrdinalIgnoreCase)));
    }
}
