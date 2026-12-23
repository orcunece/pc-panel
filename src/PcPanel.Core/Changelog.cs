using System.Globalization;

namespace PcPanel.Core;

/// <summary>What changed in one version.</summary>
public sealed record Release(string Version, DateOnly Date, IReadOnlyList<string> Points);

/// <summary>Reads CHANGES.md and CHANGES.tr.md: "## 0.8.0 (2027-01-05)" and a list with "- " below. Everything else is left out.</summary>
public static class Changelog
{
    public static IReadOnlyList<Release> Read(string text)
    {
        var all = new List<Release>();
        List<string> points = [];
        foreach (string line in text.Split('\n').Select(l => l.Trim()))
        {
            if (line.StartsWith("## ") && line[3..].Split(['(', ')']) is [string version, string day, ..] && DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
                all.Add(new Release(version.Trim(), date, points = []));
            else if (line.StartsWith("- ") && all.Count > 0) points.Add(line[2..].Trim());
        }
        return all;
    }
}
