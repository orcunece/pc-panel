using System.Text.RegularExpressions;

namespace PcPanel.Core;

/// <summary>Names of processors and cards without the words that say nothing: "Core i7-13700K", "Radeon 780M".</summary>
public static partial class HardwareName
{
    [GeneratedRegex(@"\((R|TM|C)\)|[®™©]", RegexOptions.IgnoreCase)] private static partial Regex Marks();
    [GeneratedRegex(@"\s(w/|with)\s.*$|\s@.*$|\s\d+-Core\b.*$|\s(Processor|CPU|Graphics)\s*$|^\d+th Gen\s", RegexOptions.IgnoreCase)] private static partial Regex Extra();
    [GeneratedRegex(@"^(AMD|Intel|NVIDIA|Qualcomm)\s+(?=\S)", RegexOptions.IgnoreCase)] private static partial Regex Maker();
    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();

    /// <summary>The first word of the maker, for a place without room for the whole name; empty when it is not known.</summary>
    public static string MakerOf(string? name) => new[] { "Intel", "AMD", "NVIDIA", "Qualcomm" }.FirstOrDefault(m => name?.Contains(m, StringComparison.OrdinalIgnoreCase) == true)
        ?? (name?.Contains("Radeon", StringComparison.OrdinalIgnoreCase) == true ? "AMD" : "");

    public static string Short(string? name)
    {
        string s = Spaces().Replace(Marks().Replace(name ?? "", " "), " ").Trim(), whole = s;
        for (string before = ""; before != s;) (before, s) = (s, Extra().Replace(s, "").Trim());
        s = Maker().Replace(s, "");
        // "Intel Graphics" would lose everything.
        return s.Length > 2 && s.Any(char.IsLetterOrDigit) ? s : whole;
    }
}
