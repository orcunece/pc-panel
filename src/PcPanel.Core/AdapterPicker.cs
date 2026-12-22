namespace PcPanel.Core;

public enum NicKind { Wired, Wireless, Other }

/// <summary>What Windows says about a network adapter.</summary>
public sealed record NicInfo(string Name, string Description, NicKind Kind, bool Up);

/// <summary>Decides which adapter each line of the panel shows.</summary>
public static class AdapterPicker
{
    private static readonly string[] Virtual = ["hyper-v", "virtual", "vmware", "virtualbox", "loopback", "bluetooth", "npcap", "tap-", "tunnel", "wintun", "wan miniport", "debug"];
    private static readonly string[] Vpn = ["protonvpn", "proton vpn", "wireguard", "nordlynx", "nordvpn", "mullvad", "openvpn", "tap-windows", "surfshark", "expressvpn", "cyberghost", "private internet access", "anyconnect", "cisco secure client", "fortinet", "globalprotect", "pangp", "windscribe", "wintun"];

    private static bool Has(NicInfo n, string[] words) => words.Any(w => n.Name.Contains(w, StringComparison.OrdinalIgnoreCase) || n.Description.Contains(w, StringComparison.OrdinalIgnoreCase));

    private static bool IsTailscale(NicInfo n) => n.Name.StartsWith("Tailscale", StringComparison.OrdinalIgnoreCase) || n.Description.Contains("Tailscale", StringComparison.OrdinalIgnoreCase);

    /// <summary>Adapters a person can choose from: no helper entries of Windows.</summary>
    public static IReadOnlyList<string> Choices(IEnumerable<NicInfo> all) =>
        [.. all.Where(n => !n.Name.Contains('*') && !n.Name.Contains("Loopback", StringComparison.OrdinalIgnoreCase)).Select(n => n.Name).Distinct().Order(StringComparer.CurrentCultureIgnoreCase)];

    /// <param name="main">Chosen main adapter, empty for automatic.</param>
    /// <param name="vpn">Chosen VPN adapter, empty for automatic.</param>
    /// <returns>Line id to adapter. An adapter is never on two lines.</returns>
    public static IReadOnlyDictionary<string, NicInfo> Pick(IReadOnlyList<NicInfo> all, string main, string vpn)
    {
        var result = new Dictionary<string, NicInfo>();
        void Take(string id, NicInfo? n) { if (n is not null && !result.Values.Any(r => r.Name == n.Name)) result[id] = n; }
        NicInfo? Named(string name) => all.FirstOrDefault(n => string.Equals(n.Name, name, StringComparison.OrdinalIgnoreCase));

        // A choice counts even when the adapter is missing now: no quiet switch to another one.
        if (main.Length > 0) Take("eth", Named(main));
        if (vpn.Length > 0) Take("vpn", Named(vpn));
        if (main.Length == 0)
            Take("eth", all.Where(n => n.Kind == NicKind.Wired && !Has(n, Virtual) && !Has(n, Vpn) && !IsTailscale(n) && n.Name != vpn)
                .OrderByDescending(n => n.Up).ThenByDescending(n => n.Name == "Ethernet").ThenBy(n => n.Name, StringComparer.Ordinal).FirstOrDefault());
        if (vpn.Length == 0)
            Take("vpn", all.Where(n => Has(n, Vpn) && !IsTailscale(n) && n.Name != main && !n.Name.Contains('*')).OrderByDescending(n => n.Up).ThenBy(n => n.Name, StringComparer.Ordinal).FirstOrDefault());
        Take("ts", all.FirstOrDefault(IsTailscale));
        Take("wsl", all.FirstOrDefault(n => n.Name.StartsWith("vEthernet (WSL", StringComparison.Ordinal)));
        Take("wifi", all.Where(n => n.Kind == NicKind.Wireless && !n.Name.Contains('*') && !result.Values.Any(r => r.Name == n.Name)).OrderByDescending(n => n.Up).FirstOrDefault());
        return result;
    }
}
