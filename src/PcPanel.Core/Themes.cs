namespace PcPanel.Core;

public sealed record Theme(string Name, string Panel, string Text, string Dim, string Body, string BodyDark, string Face, IReadOnlyDictionary<string, string> Colors);

public static class Themes
{
    public static readonly string[] ColorKeys = ["cpu", "gpu", "mem", "disk", "eth", "vpn", "ts", "wsl", "wifi", "down", "up"];

    private static readonly Theme[] All =
    [
        Make("Dusk", "#221d33", "#f4f0fa", "#b9b0cc", "#f3b562", "#d18b3c", "#38220f", "#c5b0ff #8fdcae #8fc3ff #c3cbe0 #79d8da #e3a1ea #b3bdff #c9c2d8 #8ecbff #5cc8ff #d2e86b"),
        Make("Graphite", "#1f2124", "#f2f3f4", "#b0b4ba", "#d9dde2", "#a5abb4", "#24272b", "#9fc2f5 #a5d6a0 #c9b8e8 #bcc6d6 #9ad3d6 #dba6df #b4bdf0 #c4c8ce #a3cdf0 #74c4f0 #d0de7c"),
        Make("Pine", "#12302c", "#eef7f3", "#a6c5bc", "#f0a08a", "#cf7561", "#3b1710", "#d6c6ff #9be3a9 #a9d0ff #c2d0de #8be0dc #eaa8ee #b9c4ff #c5d5cf #9fd5ff #6fcfff #dcec74"),
        Make("Daylight", "#f3f5f8", "#1d2430", "#566072", "#f0a63f", "#cc7f1e", "#38220f", "#5a3fc0 #1b7440 #1c5fae #4a5a78 #0b6f75 #8a2f96 #4450a8 #59606c #1766a0 #0a63b5 #5a6b00"),
    ];

    public static IEnumerable<string> Names => All.Select(t => t.Name);

    public static Theme Get(string name) => All.FirstOrDefault(t => t.Name == name) ?? All[0];

    private static Theme Make(string name, string panel, string text, string dim, string body, string bodyDark, string face, string colors) =>
        new(name, panel, text, dim, body, bodyDark, face, ColorKeys.Zip(colors.Split(' ')).ToDictionary(p => p.First, p => p.Second));
}
