using System.Net.NetworkInformation;
using System.Net.Sockets;
using PcPanel.Core;

namespace PcPanel.Desktop;

/// <summary>Traffic per network adapter. The adapter list is read only when Windows reports a change.</summary>
public sealed class Adapters : IDisposable
{
    private sealed class Line
    {
        public NetworkInterface? Nic;
        public bool Up;
        public string? Address;
        public string Name = "", Bound = "";
        public long? Speed;
        public RateMeter Down = new(), Sent = new();
        public History DownHistory = new(), UpHistory = new();
    }

    private readonly Dictionary<string, Line> lines = Settings.AdapterIds.ToDictionary(id => id, _ => new Line());
    private volatile bool changed = true;
    private TimeSpan listedAt;
    private string main = "", vpn = "", knownVpn = "";

    public Adapters()
    {
        NetworkChange.NetworkAddressChanged += OnChange;
        NetworkChange.NetworkAvailabilityChanged += OnChange;
    }

    private void OnChange(object? sender, EventArgs e) => changed = true;

    /// <summary>Names of all adapters a person can choose from.</summary>
    public IReadOnlyList<string> Choices { get; private set; } = [];

    public IReadOnlyList<AdapterInfo> Read(TimeSpan now, int seconds, Settings settings)
    {
        if (settings.MainAdapter != main || settings.VpnAdapter != vpn) changed = true;
        (main, vpn, knownVpn) = (settings.MainAdapter, settings.VpnAdapter, settings.KnownVpn);
        if (changed || now - listedAt > TimeSpan.FromSeconds(30)) { changed = false; listedAt = now; List(); }
        var result = new List<AdapterInfo>();
        foreach ((string id, Line l) in lines)
        {
            long? received = null, sent = null;
            if (l.Up && l.Nic is not null)
            {
                try
                {
                    IPInterfaceStatistics s = l.Nic.GetIPStatistics();
                    (received, sent) = (s.BytesReceived, s.BytesSent);
                }
                catch (NetworkInformationException) { l.Up = false; changed = true; }
            }
            double? down = l.Down.Update(received, now), up = l.Sent.Update(sent, now);
            l.DownHistory.Add(down, seconds);
            l.UpHistory.Add(up, seconds);
            result.Add(new AdapterInfo(id, l.Name, l.Nic is not null, l.Up, l.Address, down, up, l.Speed, l.DownHistory, l.UpHistory));
        }
        return result;
    }

    private void List()
    {
        NetworkInterface[] all;
        try { all = NetworkInterface.GetAllNetworkInterfaces(); }
        catch (NetworkInformationException) { changed = true; return; }
        var infos = all.Select(n => new NicInfo(n.Name, n.Description, n.NetworkInterfaceType switch
        {
            NetworkInterfaceType.Wireless80211 => NicKind.Wireless,
            NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.FastEthernetT or NetworkInterfaceType.FastEthernetFx => NicKind.Wired,
            _ => NicKind.Other,
        }, n.OperationalStatus == OperationalStatus.Up)).ToList();
        Choices = AdapterPicker.Choices(infos);
        IReadOnlyDictionary<string, NicInfo> picked = AdapterPicker.Pick(infos, main, vpn);
        foreach ((string id, Line l) in lines)
        {
            NicInfo? info = picked.GetValueOrDefault(id);
            l.Nic = info is null ? null : all.First(n => n.Name == info.Name);
            l.Name = id switch
            {
                "eth" => info?.Name ?? (main.Length > 0 ? main : "Ethernet"),
                "vpn" => info?.Name ?? (vpn.Length > 0 ? vpn : knownVpn.Length > 0 ? knownVpn : "VPN"),
                "ts" => "Tailscale", "wsl" => "WSL", _ => "Wi-Fi",
            };
            // Another adapter on this line: its counters and its minute start anew.
            if (info is not null && l.Bound != info.Name)
            {
                if (l.Bound.Length > 0) (l.Down, l.Sent, l.DownHistory, l.UpHistory) = (new(), new(), new(), new());
                l.Bound = info.Name;
            }
            l.Up = l.Nic?.OperationalStatus == OperationalStatus.Up;
            l.Address = null;
            l.Speed = null;
            if (!l.Up || l.Nic is null) continue;
            try
            {
                l.Address = l.Nic.GetIPProperties().UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString();
                l.Speed = l.Nic.Speed;
            }
            catch (NetworkInformationException) { changed = true; }
        }
    }

    public void Dispose()
    {
        NetworkChange.NetworkAddressChanged -= OnChange;
        NetworkChange.NetworkAvailabilityChanged -= OnChange;
    }
}
