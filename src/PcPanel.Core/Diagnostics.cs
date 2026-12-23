using System.Text;
using System.Text.RegularExpressions;

namespace PcPanel.Core;

/// <summary>One line of a part: what it is, its value, and where it comes from.</summary>
public sealed record Finding(string Name, string Value, string Source = "");

/// <summary>
/// The text "Copy diagnostics" puts on the clipboard, for a person who helps with a problem. Always English.
/// Everything goes through <see cref="Clean"/> at the end, whatever part it came from.
/// </summary>
public static partial class Diagnostics
{
    [GeneratedRegex(@"(?i)\b([a-z]:\\(?:users|documents and settings)\\)[^\\\r\n]+")] private static partial Regex UserFolder();
    [GeneratedRegex(@"\\\\[^\\\s]+\\[^\\\s]+")] private static partial Regex Share();
    [GeneratedRegex(@"\b(?:\d{1,3}\.){3}\d{1,3}\b")] private static partial Regex Address4();
    [GeneratedRegex(@"(?i)(?<![\w:])(?:[0-9a-f]{0,4}:){3,7}[0-9a-f]{0,4}(?![\w:])")] private static partial Regex Address6();
    [GeneratedRegex(@"(?i)\b(?:[0-9a-f]{2}[:-]){5}[0-9a-f]{2}\b")] private static partial Regex Hardware();
    [GeneratedRegex(@"(?i)\b[\w.+-]+@[\w-]+\.[\w.]+\b")] private static partial Regex Mail();

    /// <summary>The address of a forecast has the coordinates of the city in it.</summary>
    [GeneratedRegex(@"(?i)\b(https?://[^/\s'\""]+)/[^\s'\""]+")] private static partial Regex Page();
    [GeneratedRegex(@"\bwindow \S.*? was(?= )")] private static partial Regex OtherWindow();

    public static string Write(string head, IEnumerable<(string Title, IReadOnlyList<Finding> Lines)> parts, IReadOnlyList<string> log, IEnumerable<string?> secrets)
    {
        var text = new StringBuilder(head).AppendLine();
        // A name with a line break in it must not look like a line of its own.
        foreach ((string title, IReadOnlyList<Finding> lines) in parts.Select(p => (p.Title, (IReadOnlyList<Finding>)[.. p.Lines.Select(l => new Finding(SensorMessage.Clean(l.Name), SensorMessage.Clean(l.Value), SensorMessage.Clean(l.Source)))])))
        {
            if (lines.Count == 0) continue;
            text.AppendLine().AppendLine(title);
            int name = lines.Max(l => l.Name.Length) + 2, value = lines.Max(l => l.Value.Length) + 2;
            foreach (Finding l in lines) text.AppendLine($"  {l.Name.PadRight(name)}{l.Value.PadRight(value)}{l.Source}".TrimEnd());
        }
        if (log.Count > 0) text.AppendLine().AppendLine("Last lines of the log");
        foreach (string line in log) text.Append("  ").AppendLine(line);
        return Clean(text.ToString(), secrets);
    }

    /// <summary>Takes out addresses, folders of a person and the given names. Better a word too much than one too little.</summary>
    /// <param name="secrets">Names of the PC, the person, cities, networks, drives and programs.</param>
    public static string Clean(string text, IEnumerable<string?> secrets)
    {
        // The log names windows by their class, which often has the name of the program in it.
        text = OtherWindow().Replace(text, "window ... was");
        text = UserFolder().Replace(text, "$1...");
        text = Share().Replace(text, "...");
        text = Page().Replace(text, "$1/...");
        text = Mail().Replace(text, "...");
        text = Hardware().Replace(text, "...");
        // The version of a driver has four numbers too, but larger ones.
        text = Address4().Replace(text, m => m.Value.Split('.').All(n => int.Parse(n) <= 255) ? "..." : m.Value);
        text = Address6().Replace(text, m => m.Value.Contains("::") || m.Value.Count(c => c == ':') == 7 ? "..." : m.Value);
        // The longest first: "New York" before "York".
        foreach (string name in secrets.OfType<string>().Select(s => s.Trim()).Where(s => s.Length > 1).Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(s => s.Length))
            text = Regex.Replace(text, $@"(?<!\w){Regex.Escape(name)}(?!\w)", "...", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return text;
    }
}
