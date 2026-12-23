namespace PcPanel.Core;

/// <summary>Dialed: a connection of Windows itself, its own VPN or an internet connection with a password (PPPoE).</summary>
public enum NicKind { Wired, Wireless, Mobile, Dialed, Other }

/// <summary>What Windows says about a network adapter.</summary>
public sealed record NicInfo(string Name, string Description, NicKind Kind, bool Up)
{
    /// <summary>It has a way out of the local network.</summary>
    public bool Route { get; init; }
    /// <summary>Windows sends new connections to the internet here.</summary>
    public bool Best { get; init; }
    public long Speed { get; init; }
}

/// <summary>Decides which adapter each line of the panel shows.</summary>
public static class AdapterPicker
{
    private static readonly string[] Virtual = ["hyper-v", "virtual", "vmware", "virtualbox", "loopback", "bluetooth", "npcap", "tap-", "tunnel", "wintun", "wan miniport", "debug"];
    private static readonly string[] Vpn = ["vpn", "wireguard", "nordlynx", "mullvad", "tap-windows", "surfshark", "cyberghost", "private internet access", "anyconnect", "cisco secure client", "fortinet", "globalprotect", "pangp", "windscribe", "wintun",
        "cloudflarewarp", "cloudflare warp", "check point virtual", "juniper networks virtual", "pulse secure", "ivanti", "zscaler", "sonicwall", "netextender", "f5 networks", "sangfor", "softether", "hotspot shield", "tunnelbear", "amneziawg"];

    private static bool Has(NicInfo n, string[] words) => words.Any(w => n.Name.Contains(w, StringComparison.OrdinalIgnoreCase) || n.Description.Contains(w, StringComparison.OrdinalIgnoreCase));

    private static bool IsTailscale(NicInfo n) => n.Name.StartsWith("Tailscale", StringComparison.OrdinalIgnoreCase) || n.Description.Contains("Tailscale", StringComparison.OrdinalIgnoreCase);

    /// <summary>A real connection of this PC: cable, Wi-Fi or mobile broadband.</summary>
    private static bool IsOwn(NicInfo n) => n.Kind is NicKind.Wired or NicKind.Wireless or NicKind.Mobile && !n.Name.Contains('*') && !Has(n, Virtual) && !Has(n, Vpn) && !IsTailscale(n);

    /// <summary>Lines that can carry the traffic of the PC; all others run through one of them.</summary>
    public static bool IsOwn(string id) => id is "eth" or "wifi" or "wwan";

    /// <summary>The line the internet comes through. A cable to a single device has no way out and is not it.</summary>
    public static AdapterInfo? Carrier(IEnumerable<AdapterInfo> lines)
    {
        AdapterInfo[] up = [.. lines.Where(a => IsOwn(a.Id) && a.Connected)];
        return up.FirstOrDefault(a => a.Best) ?? up.FirstOrDefault(a => a.Route) ?? up.FirstOrDefault();
    }

    /// <summary>Adapters a person can choose from: no helper entries of Windows.</summary>
    public static IReadOnlyList<string> Choices(IEnumerable<NicInfo> all) =>
        [.. all.Where(n => !n.Name.Contains('*') && !n.Name.Contains("Loopback", StringComparison.OrdinalIgnoreCase)).Select(n => n.Name).Distinct().Order(StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>
    /// Whether the VPN has a line. The adapters of a VPN program are there from its installation on, also when nobody uses it:
    /// without a choice the line comes with the first connection and then stays, or when the person wants to be warned.
    /// </summary>
    public static bool ShowsVpn(Settings s, IEnumerable<AdapterInfo> lines) =>
        s.VpnAdapter.Length > 0 || s.VpnUsed || s.WarnVpn || lines.Any(a => a is { Id: "vpn", Connected: true });

    /// <param name="main">Chosen main adapter, empty for automatic.</param>
    /// <param name="vpn">Chosen VPN adapter, empty for automatic.</param>
    /// <param name="known">The VPN that was connected last: while none is, it comes before the others.</param>
    /// <returns>Line id to adapter. An adapter is never on two lines.</returns>
    public static IReadOnlyDictionary<string, NicInfo> Pick(IReadOnlyList<NicInfo> all, string main, string vpn, string known = "")
    {
        var result = new Dictionary<string, NicInfo>();
        void Take(string id, NicInfo? n) { if (n is not null && !result.Values.Any(r => r.Name == n.Name)) result[id] = n; }
        NicInfo? Named(string name) => all.FirstOrDefault(n => string.Equals(n.Name, name, StringComparison.OrdinalIgnoreCase));
        // The one that works, then the one with the way out, then the faster one, as Windows does it.
        static IOrderedEnumerable<NicInfo> Best(IEnumerable<NicInfo> some) =>
            some.OrderByDescending(n => n.Up).ThenByDescending(n => n.Up && n.Route).ThenByDescending(n => n.Best).ThenByDescending(n => n.Up && n.Route ? n.Speed : 0).ThenByDescending(n => n.Name == "Ethernet").ThenBy(n => n.Name, StringComparer.Ordinal);

        // A choice counts even when the adapter is missing now: no quiet switch to another one.
        if (main.Length > 0) Take("eth", Named(main));
        if (vpn.Length > 0) Take("vpn", Named(vpn));
        NicInfo[] own = [.. all.Where(n => IsOwn(n) && n.Name != vpn)];
        bool Dialed(NicInfo n) => n.Kind == NicKind.Dialed && n.Up;
        // A VPN of Windows runs over a connection with a way out. One that dials the internet itself (PPPoE, a stick) has none
        // under it: the cable below may work, but the way out and the address belong to the dialed one.
        bool over = all.Any(n => n.Up && n.Route && n.Kind != NicKind.Dialed && !Has(n, Vpn) && !IsTailscale(n));
        if (main.Length == 0)
        {
            NicInfo? wired = Best(own.Where(n => n.Kind == NicKind.Wired)).FirstOrDefault();
            Take("eth", (over ? null : all.FirstOrDefault(n => Dialed(n) && n.Name != vpn)) ?? wired);
        }
        if (vpn.Length == 0)
            Take("vpn", all.Where(n => (Has(n, Vpn) || (over && Dialed(n))) && !IsTailscale(n) && n.Name != main && !n.Name.Contains('*')).OrderByDescending(n => n.Up).ThenByDescending(n => n.Name == known).ThenBy(n => n.Name, StringComparer.Ordinal).FirstOrDefault());
        Take("ts", all.FirstOrDefault(IsTailscale));
        Take("wsl", all.FirstOrDefault(n => n.Name.StartsWith("vEthernet (WSL", StringComparison.Ordinal)));
        foreach ((string id, NicKind kind) in new[] { ("wifi", NicKind.Wireless), ("wwan", NicKind.Mobile) })
            Take(id, Best(all.Where(n => n.Kind == kind && !n.Name.Contains('*') && !result.Values.Any(r => r.Name == n.Name))).FirstOrDefault());
        return result;
    }
}
