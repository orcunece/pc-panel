namespace PcPanel.Core;

/// <summary>What a click on a card opens. Saved as one word, or as "file:", "folder:" or "web:" with what the person chose.</summary>
public static class ClickTargets
{
    public const string Nothing = "nothing", File = "file:", Folder = "folder:", Web = "web:";

    /// <summary>Tools for each card, the usual one first.</summary>
    private static readonly Dictionary<string, string[]> Tools = new()
    {
        ["cpu"] = ["taskmgr", "resmon"], ["mem"] = ["taskmgr", "resmon"], ["gpu"] = ["maker", "taskmgr", "display"], ["power"] = ["taskmgr", "powersettings"], ["battery"] = ["powersettings", "taskmgr"],
        ["net"] = ["netcenter", "netsettings", "taskmgr", "resmon"], ["disk"] = ["explorer", "storage", "taskmgr"], ["weather"] = ["forecast"],
    };

    public static IReadOnlyList<string> For(string section) => Tools.GetValueOrDefault(section) ?? [];

    public static string Of(Settings s, string section) => s.Opens.TryGetValue(section, out string? own) && Valid(section, own) ? own : For(section)[0];

    public static bool Valid(string section, string? value) => value is not null && Tools.TryGetValue(section, out string[]? tools)
        && (value == Nothing || tools.Contains(value) || (PathOf(value) is string path && IsPath(path)) || (value.StartsWith(Web, StringComparison.Ordinal) && Address(value[Web.Length..]) == value[Web.Length..]));

    /// <summary>The program or folder of the person; null for everything else.</summary>
    public static string? PathOf(string value) => value.StartsWith(File, StringComparison.Ordinal) ? value[File.Length..] : value.StartsWith(Folder, StringComparison.Ordinal) ? value[Folder.Length..] : null;

    /// <summary>A whole path, such as C:\Tools or \\nas\share: nothing that Windows would search for.</summary>
    private static bool IsPath(string p) => p.IndexOfAny(['"', '\r', '\n', '\0']) < 0 && ((p.Length > 2 && char.IsAsciiLetter(p[0]) && p[1] == ':' && p[2] == '\\') || (p.Length > 2 && p.StartsWith(@"\\", StringComparison.Ordinal) && p[2] is not ('?' or '.' or '\\')));

    /// <summary>A web page as the person typed it, with https when nothing is said. Null: not an address, or not of the web.</summary>
    public static string? Address(string typed)
    {
        string t = typed.Trim();
        if (t.Length == 0) return null;
        if (!t.Contains("://", StringComparison.Ordinal)) t = "https://" + t;
        return Uri.TryCreate(t, UriKind.Absolute, out Uri? u) && u.Scheme is "http" or "https" && u!.Host.Length > 0 && u.UserInfo.Length == 0 && (u.Host.Contains('.') || u.HostNameType != UriHostNameType.Dns || u.Host == "localhost" || typed.Contains("://", StringComparison.Ordinal)) ? u.AbsoluteUri : null;
    }

    /// <summary>A short name for the menu: the program or folder, or the host of the page.</summary>
    public static string NameOf(string value)
    {
        if (value.StartsWith(Web, StringComparison.Ordinal)) return Uri.TryCreate(value[Web.Length..], UriKind.Absolute, out Uri? u) ? u.Host : "";
        if (PathOf(value)?.TrimEnd('\\') is not string path) return "";
        string last = path[(path.LastIndexOf('\\') + 1)..];
        if (value.StartsWith(Folder, StringComparison.Ordinal)) return last;
        foreach (string end in (string[])[".exe", ".lnk", ".bat", ".cmd", ".msc"]) if (last.EndsWith(end, StringComparison.OrdinalIgnoreCase)) return last[..^4];
        return last;
    }
}
